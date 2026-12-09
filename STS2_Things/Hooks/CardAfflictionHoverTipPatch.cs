using System;
using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using STS2_Things.Afflictions;
using STS2_Things.Platform;

namespace STS2_Things.Hooks;

/// <summary>
/// Shifts vanilla card <see cref="NHoverTipSet"/> containers horizontally past wide decorative
/// affliction rims (<see cref="ThingsScribbled"/>, <see cref="ThingsAflame"/>,
/// <see cref="ThingsFrozen"/>, <see cref="ThingsAsciiEncoded"/>) so hovered hand cards never
/// visually cover adjacent keyword boxes. When clamped against a viewport edge and an active
/// tooltip still intersects the expanded rim of an elevated hovered card holder
/// (<c>holder.ZIndex &gt; 0</c>), temporarily matches <c>tipSet.ZIndex = holder.ZIndex</c>
/// (with no modal/transition open) so <c>HoverTipsContainer</c> draws strictly on top via
/// <see cref="NGame"/> tree order, dropping back to <c>0</c> immediately when unobstructed.
/// </summary>
internal static class CardAfflictionHoverTipPatch
{
    private const float CanonicalCardWidth = 300f;
    private const float CanonicalCardHeight = 422f;
    private const float TipGap = 10f;

    private static readonly StringName WideRimTipMetaKey = "things_wide_rim_tip";
    private static readonly ConditionalWeakTable<NHoverTipSet, HoverTipZCache> ZCaches = new();

    private sealed class HoverTipZCache
    {
        public NCardHolder? Holder;
        public int HolderZIndex = int.MinValue;
        public bool Blocked;
        public float ExtraPadLocal = float.NaN;
        public Vector2 HolderPos = new(float.NaN, float.NaN);
        public Vector2 HolderScale = new(float.NaN, float.NaN);
        public Vector2 HitboxPos = new(float.NaN, float.NaN);
        public Vector2 HitboxSize = new(float.NaN, float.NaN);
        public Vector2 CardPos = new(float.NaN, float.NaN);
        public Vector2 TipTextPos = new(float.NaN, float.NaN);
        public Vector2 TipTextSize = new(float.NaN, float.NaN);
        public Vector2 TipCardPos = new(float.NaN, float.NaN);
        public Vector2 TipCardSize = new(float.NaN, float.NaN);
        public int LastZIndex = int.MinValue;
        public bool HasCache;
    }

    private static readonly Action<NHoverTipSet> CallCorrectHorizontalOverflow =
        (AccessTools.DeclaredMethod(typeof(NHoverTipSet), "CorrectHorizontalOverflow", Type.EmptyTypes)
         ?? throw new MissingMethodException(typeof(NHoverTipSet).FullName, "CorrectHorizontalOverflow"))
        .CreateDelegate<Action<NHoverTipSet>>();

    private static readonly AccessTools.FieldRef<NHoverTipSet, Control?> GetOwnerRef =
        AccessTools.FieldRefAccess<NHoverTipSet, Control?>("_owner");

    private static float GetWideRimExtraPadLocal(AfflictionModel? affliction) => affliction switch
    {
        ThingsScribbled => 74f,     // clears scribble_rim ±221.6 + ~3.7px sway + OrbitingStars [-204.8..+187.5]
        ThingsAflame => 66f,        // clears aflame_rim ±213
        ThingsFrozen => 56f,        // clears frozen_rim [-204.5..+200]
        ThingsAsciiEncoded => 22f,  // clears corner glows ±169.5 & pill shadow +164
        _ => 0f,
    };

    private static (float ScaleX, float ScaleY) ResolveCardGlobalScale(NCardHolder holder, Control hitbox, Rect2 hitboxRect)
    {
        if (holder.CardNode is { } cardNode && GodotObject.IsInstanceValid(cardNode) && cardNode.IsInsideTree())
        {
            Vector2 cardScale = cardNode.GetGlobalTransform().Scale;
            float sx = MathF.Abs(cardScale.X);
            float sy = MathF.Abs(cardScale.Y);
            if (sx > 0.01f && sy > 0.01f)
                return (sx, sy);
        }

        float fallbackX = hitboxRect.Size.X > 1f
            ? hitboxRect.Size.X / CanonicalCardWidth
            : MathF.Abs(hitbox.Scale.X * holder.Scale.X);
        float fallbackY = hitboxRect.Size.Y > 1f
            ? hitboxRect.Size.Y / CanonicalCardHeight
            : MathF.Abs(hitbox.Scale.Y * holder.Scale.Y);

        return (fallbackX > 0.01f ? fallbackX : 1f, fallbackY > 0.01f ? fallbackY : 1f);
    }

    private static Rect2 ComputeExpandedRimRect(NCardHolder holder, Control hitbox, float extraPadLocal)
    {
        Rect2 hitboxRect = hitbox.GetGlobalRect();
        (float scaleX, float scaleY) = ResolveCardGlobalScale(holder, hitbox, hitboxRect);
        float padX = extraPadLocal * scaleX;
        float padY = extraPadLocal * scaleY;

        Rect2 coreRect = hitboxRect;
        if (holder.CardNode is { } cardNode && GodotObject.IsInstanceValid(cardNode) && cardNode.IsInsideTree())
        {
            Vector2 cardCenter = cardNode.GlobalPosition;
            float maxOffset = MathF.Max(hitboxRect.Size.Length(), CanonicalCardHeight * scaleY);
            if (hitboxRect.GetCenter().DistanceTo(cardCenter) <= maxOffset)
            {
                Vector2 halfCore = new(CanonicalCardWidth * 0.5f * scaleX, CanonicalCardHeight * 0.5f * scaleY);
                coreRect = coreRect.Merge(new Rect2(cardCenter - halfCore, halfCore * 2f));
            }
        }

        return coreRect.GrowIndividual(padX, padY, padX, padY);
    }

    private static bool HasVisibleTipContent(Control? container, out Rect2 globalRect)
    {
        if (container == null || !GodotObject.IsInstanceValid(container) || !container.Visible || container.GetChildCount() == 0)
        {
            globalRect = default;
            return false;
        }

        Vector2 size = container.Size;
        if (size.X <= 0.5f || size.Y <= 0.5f)
        {
            int count = container.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (container.GetChild(i) is not Control child || !GodotObject.IsInstanceValid(child) || child.IsQueuedForDeletion())
                    continue;
                Vector2 childSize = child.Size;
                if (childSize.X <= 0.5f || childSize.Y <= 0.5f)
                    childSize = child.GetCombinedMinimumSize();
                size = new Vector2(
                    MathF.Max(size.X, child.Position.X + childSize.X),
                    MathF.Max(size.Y, child.Position.Y + childSize.Y));
            }
        }

        if (size.X <= 0.5f || size.Y <= 0.5f)
        {
            globalRect = default;
            return false;
        }

        globalRect = new Rect2(container.GlobalPosition, size);
        return true;
    }

    private static void ShiftEmptyAnchor(Control container, float cardCenterX, float maxLeftEndX, float minRightX)
    {
        float posX = container.GlobalPosition.X;
        if (posX >= cardCenterX)
        {
            if (posX < minRightX)
                container.GlobalPosition = new Vector2(minRightX, container.GlobalPosition.Y);
        }
        else if (posX > maxLeftEndX)
        {
            container.GlobalPosition = new Vector2(maxLeftEndX, container.GlobalPosition.Y);
        }
    }

    private static void SyncWideRimZIndex(NHoverTipSet tipSet, NCardHolder holder, float extraPadLocal, bool force = false)
    {
        bool blockedByOverlay = NModalContainer.Instance?.OpenModal != null ||
                                (NGame.Instance?.Transition?.InTransition ?? false);
        HoverTipZCache cache = ZCaches.GetOrCreateValue(tipSet);
        int holderZ = holder.ZIndex;

        Control? hitbox = holder.Hitbox;
        bool hitboxReady = hitbox != null && GodotObject.IsInstanceValid(hitbox) && hitbox.IsInsideTree();
        (VFlowContainer? textContainer, NHoverTipCardContainer? cardContainer) =
            (!blockedByOverlay && holder is NHandCardHolder && holderZ > 0 && hitboxReady)
                ? EngineAccess.GetHoverTipContainers(tipSet)
                : (null, null);

        Vector2 cardPos = holder.CardNode is { } cardNode && GodotObject.IsInstanceValid(cardNode)
            ? cardNode.GlobalPosition
            : Vector2.Zero;
        Vector2 holderPos = holder.GlobalPosition;
        Vector2 holderScale = holder.Scale;
        Vector2 hitboxPos = hitboxReady ? hitbox!.GlobalPosition : Vector2.Zero;
        Vector2 hitboxSize = hitboxReady ? hitbox!.Size : Vector2.Zero;
        Vector2 tipTextPos = textContainer != null && GodotObject.IsInstanceValid(textContainer) ? textContainer.GlobalPosition : Vector2.Zero;
        Vector2 tipTextSize = textContainer != null && GodotObject.IsInstanceValid(textContainer) ? textContainer.Size : Vector2.Zero;
        Vector2 tipCardPos = cardContainer != null && GodotObject.IsInstanceValid(cardContainer) ? cardContainer.GlobalPosition : Vector2.Zero;
        Vector2 tipCardSize = cardContainer != null && GodotObject.IsInstanceValid(cardContainer) ? cardContainer.Size : Vector2.Zero;

        if (!force &&
            cache.HasCache &&
            ReferenceEquals(cache.Holder, holder) &&
            cache.HolderZIndex == holderZ &&
            cache.Blocked == blockedByOverlay &&
            cache.ExtraPadLocal == extraPadLocal &&
            cache.HolderPos == holderPos &&
            cache.HolderScale == holderScale &&
            cache.HitboxPos == hitboxPos &&
            cache.HitboxSize == hitboxSize &&
            cache.CardPos == cardPos &&
            cache.TipTextPos == tipTextPos &&
            cache.TipTextSize == tipTextSize &&
            cache.TipCardPos == tipCardPos &&
            cache.TipCardSize == tipCardSize &&
            tipSet.ZIndex == cache.LastZIndex)
        {
            return;
        }

        int desiredZ = 0;
        if (!blockedByOverlay &&
            holder is NHandCardHolder &&
            holderZ > 0 &&
            hitboxReady)
        {
            Rect2 expandedRim = ComputeExpandedRimRect(holder, hitbox!, extraPadLocal);
            bool overlapsText = HasVisibleTipContent(textContainer, out Rect2 textRect) && expandedRim.Intersects(textRect);
            bool overlapsCard = HasVisibleTipContent(cardContainer, out Rect2 cardRect) && expandedRim.Intersects(cardRect);
            if (overlapsText || overlapsCard)
                desiredZ = holderZ;
        }

        if (!tipSet.ZAsRelative)
            tipSet.ZAsRelative = true;
        if (tipSet.ZIndex != desiredZ)
            tipSet.ZIndex = desiredZ;

        cache.Holder = holder;
        cache.HolderZIndex = holderZ;
        cache.Blocked = blockedByOverlay;
        cache.ExtraPadLocal = extraPadLocal;
        cache.HolderPos = holderPos;
        cache.HolderScale = holderScale;
        cache.HitboxPos = hitboxPos;
        cache.HitboxSize = hitboxSize;
        cache.CardPos = cardPos;
        cache.TipTextPos = tipTextPos;
        cache.TipTextSize = tipTextSize;
        cache.TipCardPos = tipCardPos;
        cache.TipCardSize = tipCardSize;
        cache.LastZIndex = desiredZ;
        cache.HasCache = true;
    }

    [HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.SetAlignmentForCardHolder), typeof(NCardHolder))]
    private static class SetAlignmentForCardHolderPatch
    {
        private static void Postfix(NHoverTipSet __instance, NCardHolder holder)
        {
            if (!GodotObject.IsInstanceValid(__instance) || holder == null || !GodotObject.IsInstanceValid(holder))
                return;

            float extraPadLocal = GetWideRimExtraPadLocal(holder.CardModel?.Affliction);
            if (extraPadLocal <= 0f)
            {
                if (__instance.HasMeta(WideRimTipMetaKey))
                {
                    __instance.RemoveMeta(WideRimTipMetaKey);
                    __instance.ZIndex = 0;
                }
                ZCaches.Remove(__instance);
                return;
            }

            if (holder.Hitbox is not { } hitbox || !GodotObject.IsInstanceValid(hitbox))
                return;

            (VFlowContainer? textContainer, NHoverTipCardContainer? cardContainer) =
                EngineAccess.GetHoverTipContainers(__instance);
            if (textContainer == null || cardContainer == null ||
                !GodotObject.IsInstanceValid(textContainer) || !GodotObject.IsInstanceValid(cardContainer))
            {
                return;
            }

            Rect2 expandedRim = ComputeExpandedRimRect(holder, hitbox, extraPadLocal);
            float cardCenterX = expandedRim.GetCenter().X;
            float minRightX = expandedRim.End.X + TipGap;
            float maxLeftEndX = expandedRim.Position.X - TipGap;

            bool hasText = HasVisibleTipContent(textContainer, out Rect2 textRect);
            bool hasCard = HasVisibleTipContent(cardContainer, out Rect2 cardRect);

            bool textOnRight = hasText && textRect.GetCenter().X >= cardCenterX;
            bool cardOnRight = hasCard && cardRect.GetCenter().X >= cardCenterX;

            // Shift each side as a cohesive group so containers already stacked on the same side
            // by vanilla CorrectHorizontalOverflow() never collide with each other.
            if ((hasText && textOnRight) || (hasCard && cardOnRight))
            {
                float minPosX = float.PositiveInfinity;
                if (hasText && textOnRight)
                    minPosX = MathF.Min(minPosX, textRect.Position.X);
                if (hasCard && cardOnRight)
                    minPosX = MathF.Min(minPosX, cardRect.Position.X);

                float deltaRight = minRightX - minPosX;
                if (deltaRight > 0f)
                {
                    if (hasText && textOnRight)
                        textContainer.GlobalPosition += new Vector2(deltaRight, 0f);
                    if (hasCard && cardOnRight)
                        cardContainer.GlobalPosition += new Vector2(deltaRight, 0f);
                }
            }

            if ((hasText && !textOnRight) || (hasCard && !cardOnRight))
            {
                float maxEndX = float.NegativeInfinity;
                if (hasText && !textOnRight)
                    maxEndX = MathF.Max(maxEndX, textRect.End.X);
                if (hasCard && !cardOnRight)
                    maxEndX = MathF.Max(maxEndX, cardRect.End.X);

                float deltaLeft = maxLeftEndX - maxEndX;
                if (deltaLeft < 0f)
                {
                    if (hasText && !textOnRight)
                        textContainer.GlobalPosition += new Vector2(deltaLeft, 0f);
                    if (hasCard && !cardOnRight)
                        cardContainer.GlobalPosition += new Vector2(deltaLeft, 0f);
                }
            }

            // Keep empty anchor containers shifted past the rim so CorrectHorizontalOverflow()
            // flips the active container cleanly past the opposite side when near a screen edge.
            if (!hasText)
                ShiftEmptyAnchor(textContainer, cardCenterX, maxLeftEndX, minRightX);
            if (!hasCard)
                ShiftEmptyAnchor(cardContainer, cardCenterX, maxLeftEndX, minRightX);

            float prevTextY = textContainer.GlobalPosition.Y;
            if (NGame.Instance != null)
                CallCorrectHorizontalOverflow(__instance);
            if (!hasCard && hasText && textContainer.GlobalPosition.Y != prevTextY)
                textContainer.GlobalPosition = new Vector2(textContainer.GlobalPosition.X, prevTextY);

            __instance.SetFollowOwner();
            __instance.SetMeta(WideRimTipMetaKey, extraPadLocal);
            SyncWideRimZIndex(__instance, holder, extraPadLocal, force: true);
        }
    }

    [HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet._Process), typeof(double))]
    private static class ProcessPatch
    {
        private static void Postfix(NHoverTipSet __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance) || !__instance.HasMeta(WideRimTipMetaKey))
                return;

            float extraPadLocal = (float)__instance.GetMeta(WideRimTipMetaKey).AsDouble();
            Control? owner = GetOwnerRef(__instance);
            if (owner is NCardHolder holder && GodotObject.IsInstanceValid(holder))
            {
                SyncWideRimZIndex(__instance, holder, extraPadLocal, force: false);
            }
            else
            {
                ZCaches.Remove(__instance);
                if (__instance.ZIndex != 0)
                    __instance.ZIndex = 0;
            }
        }
    }
}
