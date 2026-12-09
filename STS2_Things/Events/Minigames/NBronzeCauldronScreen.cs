using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using STS2_Things.Audio;
using STS2_Things.Config;
using STS2_Things.Platform;

namespace STS2_Things.Events.Minigames;

/// <summary>
/// Depths multiplayer-exclusive Bronze Tripod Scramble overlay screen modeled after vanilla
/// CrystalSphere + Treasure Room multiplayer hands:
/// colossal overhead hand-painted bronze cauldron filled with spinning Mega Crit treasures (no floating
/// word-tag spam!), full-screen vanilla Treasure Room character arms anchored off-screen, dramatic 3-2-1
/// countdown, narrow right standings plaque (no dividers/logs), and bottom-right native ProceedButton.
/// </summary>
public partial class NBronzeCauldronScreen : Control, IOverlayScreen
{
    private const string BackdropPath = "res://images/events/minigames/things_bronze_cauldron_bg.png";

    private sealed partial class CauldronArenaCanvas : Control
    {
        public BronzeCauldronMinigame? Minigame { get; set; }
        public Texture2D? RareRelicIcon { get; set; }
        public Texture2D? CommonRelicIcon { get; set; }
        public Texture2D? GoldSingleIcon { get; set; }
        public Texture2D? GoldStackIcon { get; set; }
        public Texture2D? PotionEmeraldIcon { get; set; }
        public Texture2D? PotionAmberIcon { get; set; }
        public Texture2D? CardIcon { get; set; }
        public Texture2D? UpgradeIcon { get; set; }
        public Texture2D? MaxHpIcon { get; set; }
        public Font? NumberFont { get; set; }
        public bool SuppressLocalCoverHighlight { get; set; }

        public override void _Draw()
        {
            if (Minigame == null)
                return;

            // 0. Subtle rotating clockwise golden swirl cues inside the bronze basin
            Vector2 center = new(BronzeCauldronMinigame.Center, BronzeCauldronMinigame.Center);
            float spin = Minigame.OrbitAngle;
            float[] swirlRadii = [118f, 206f, 286f];
            for (int rIdx = 0; rIdx < swirlRadii.Length; rIdx++)
            {
                float r = swirlRadii[rIdx];
                for (int k = 0; k < 3; k++)
                {
                    float startA = spin + rIdx * 0.72f + k * (MathF.Tau / 3f);
                    float spanA = 0.78f;
                    DrawArc(center, r, startA, startA + spanA, 16, new Color(1.0f, 0.82f, 0.34f, 0.13f), 2.5f, true);
                    float tipA = startA + spanA;
                    Vector2 tip = center + new Vector2(MathF.Cos(tipA), MathF.Sin(tipA)) * r;
                    Vector2 tangent = new(-MathF.Sin(tipA), MathF.Cos(tipA));
                    Vector2 radial = new(MathF.Cos(tipA), MathF.Sin(tipA));
                    Vector2[] arrow =
                    [
                        tip + tangent * 6f,
                        tip - tangent * 5f + radial * 5f,
                        tip - tangent * 5f - radial * 5f,
                    ];
                    DrawColoredPolygon(arrow, new Color(1.0f, 0.86f, 0.42f, 0.22f));
                }
            }

            CauldronHandState? localHand = Minigame.LocalHand;
            HashSet<int> coveredByLocal = [];
            if (!SuppressLocalCoverHighlight && localHand != null && Minigame.Phase == CauldronPhase.Scramble && localHand.GrabsRemaining > 0)
            {
                foreach (CauldronTreasureItem cov in Minigame.GetItemsCoveredByPalm(localHand.X, localHand.Y))
                    coveredByLocal.Add(cov.Index);
            }

            // 1. Gold coins first, then featured treasures & Cardboard Relic Boxes cleanly on top
            foreach (CauldronTreasureItem item in Minigame.Items)
            {
                if (item.Kind != CauldronTreasureKind.Gold)
                    continue;
                if (item.IsClaimed && item.ClaimAnimTimer <= 0.01f)
                    continue;
                DrawTreasureItem(item, coveredByLocal.Contains(item.Index));
            }
            foreach (CauldronTreasureItem item in Minigame.Items)
            {
                if (item.Kind == CauldronTreasureKind.Gold)
                    continue;
                if (item.IsClaimed && item.ClaimAnimTimer <= 0.01f)
                    continue;
                DrawTreasureItem(item, coveredByLocal.Contains(item.Index));
            }

            // 2. Grab burst ripples
            foreach (CauldronHandState hand in Minigame.Hands)
            {
                if (hand.LastBurstTimer <= 0.01f)
                    continue;
                float t = 1f - Math.Clamp(hand.LastBurstTimer / 0.55f, 0f, 1f);
                float r = BronzeCauldronMinigame.PalmCaptureRadius * (0.72f + t * 0.65f);
                Color ringCol = hand.LastBurstHit
                    ? new Color(1.0f, 0.85f, 0.30f, (1f - t) * 0.85f)
                    : new Color(1.0f, 0.38f, 0.35f, (1f - t) * 0.80f);
                DrawArc(new Vector2(hand.LastBurstX, hand.LastBurstY), r, 0f, MathF.Tau, 36, ringCol, 5.0f * (1f - t * 0.5f), true);
            }
        }

        private Texture2D? ResolveItemTexture(CauldronTreasureItem item) => item.Kind switch
        {
            CauldronTreasureKind.RareRelic => ThingsMinigameUiTheme.FirstValidTexture(RareRelicIcon, CommonRelicIcon),
            CauldronTreasureKind.UncommonRelic or CauldronTreasureKind.CommonRelic => ThingsMinigameUiTheme.FirstValidTexture(CommonRelicIcon),
            CauldronTreasureKind.UpgradeCard => ThingsMinigameUiTheme.FirstValidTexture(UpgradeIcon),
            CauldronTreasureKind.MaxHp => ThingsMinigameUiTheme.FirstValidTexture(MaxHpIcon),
            CauldronTreasureKind.Potion => ThingsMinigameUiTheme.FirstValidTexture(
                item.VisualVariant == 0 ? PotionEmeraldIcon : PotionAmberIcon,
                PotionEmeraldIcon),
            CauldronTreasureKind.Card => ThingsMinigameUiTheme.FirstValidTexture(CardIcon),
            _ => ThingsMinigameUiTheme.FirstValidTexture(
                item.VisualVariant == 0 ? GoldSingleIcon : GoldStackIcon,
                GoldSingleIcon),
        };

        private void DrawTreasureItem(CauldronTreasureItem item, bool hoveredByLocal)
        {
            Vector2 pos = new(item.X, item.Y);
            float scale = item.IsClaimed ? (1.0f + (1.0f - item.ClaimAnimTimer) * 0.48f) : (hoveredByLocal ? 1.12f : 1.0f);
            float alpha = item.IsClaimed ? item.ClaimAnimTimer : 1.0f;

            float baseDim = item.Kind switch
            {
                CauldronTreasureKind.RareRelic => 76f,
                CauldronTreasureKind.CommonRelic or CauldronTreasureKind.UncommonRelic => 68f,
                CauldronTreasureKind.UpgradeCard => 58f,
                CauldronTreasureKind.MaxHp => 52f,
                CauldronTreasureKind.Potion => 54f,
                CauldronTreasureKind.Card => 56f,
                CauldronTreasureKind.Gold => item.VisualVariant == 1 ? 45f : 38f,
                _ => 46f,
            };
            float densityScale = Minigame == null || Minigame.Hands.Count <= 8
                ? 1.0f
                : (Minigame.Hands.Count >= 17 ? 0.80f : 0.88f);
            float dim = baseDim * densityScale * scale;

            if (!item.IsClaimed)
            {
                DrawSetTransform(pos + new Vector2(1.5f, dim * 0.30f), 0f, new Vector2(1.0f, 0.42f));
                DrawCircle(Vector2.Zero, dim * 0.40f, new Color(0.03f, 0.02f, 0.01f, 0.46f));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }

            // Subtle warm halo ONLY on Rare Cardboard Box or items under your open palm
            if (hoveredByLocal || item.Kind == CauldronTreasureKind.RareRelic)
            {
                Color halo = item.Kind == CauldronTreasureKind.RareRelic
                    ? new Color(1.0f, 0.84f, 0.22f, (hoveredByLocal ? 0.46f : 0.28f) * alpha)
                    : new Color(1.0f, 0.88f, 0.38f, 0.28f * alpha);
                float hr = dim * 0.52f;
                DrawCircle(pos, hr, halo);
                Color rim = item.Kind == CauldronTreasureKind.RareRelic ? new Color("#ffe45e") : new Color("#fff3ba");
                DrawArc(pos, hr + 1.5f, 0f, MathF.Tau, 24, new Color(rim.R, rim.G, rim.B, 0.72f * alpha), hoveredByLocal ? 2.4f : 1.8f, true);
            }

            Texture2D? icon = ResolveItemTexture(item);
            if (icon != null)
            {
                Vector2 texSz = icon.GetSize();
                float aspect = texSz.Y > 0f ? texSz.X / texSz.Y : 1f;
                float drawW = aspect >= 1f ? dim : dim * aspect;
                float drawH = aspect >= 1f ? dim / aspect : dim;
                DrawSetTransform(pos, item.TiltAngle, Vector2.One);
                if (item.Kind == CauldronTreasureKind.MaxHp)
                    DrawCircle(Vector2.Zero, dim * 0.44f, new Color(0.05f, 0.03f, 0.04f, 0.56f * alpha));
                DrawTextureRect(icon, new Rect2(-drawW * 0.5f, -drawH * 0.5f, drawW, drawH), false, new Color(1f, 1f, 1f, alpha));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }

            // Keep ONLY tiny numeric "+3" badge on MaxHP Heart so icons stay crisp and uncluttered!
            if (item.Kind == CauldronTreasureKind.MaxHp && NumberFont != null && !item.IsClaimed)
            {
                float ly = pos.Y + dim * 0.44f + 8f;
                string tag = $"+{item.Value}";
                DrawStringOutline(NumberFont, new Vector2(pos.X - 24f, ly), tag, HorizontalAlignment.Center, 48f, 15, 5, new Color("#030a0f"));
                DrawString(NumberFont, new Vector2(pos.X - 24f, ly), tag, HorizontalAlignment.Center, 48f, 15, new Color("#ff9eb0"));
            }
        }
    }

    private sealed partial class CauldronHandsCanvas : Control
    {
        private const float VanillaArmWidth = 366f;
        private const float VanillaArmHeight = 1024f;
        private const float PalmAnchorX = 0.457f;
        private const float PalmAnchorY = 0.207f;

        public BronzeCauldronMinigame? Minigame { get; set; }
        public Dictionary<ulong, (Texture2D? Paper, Texture2D? Rock)> HandTextures { get; } = [];
        public Font? TitleFont { get; set; }
        public Font? BodyFont { get; set; }
        public bool MobileAimingActive { get; set; }
        public bool MobileAimCancelZone { get; set; }

        public override void _Draw()
        {
            if (Minigame == null)
                return;

            CauldronHandState? localHand = Minigame.LocalHand;

            foreach (CauldronHandState hand in Minigame.Hands)
            {
                if (hand.Player.NetId != Minigame.LocalPlayerNetId)
                    DrawOffscreenPlayerArm(hand, isLocal: false);
            }
            if (localHand != null)
                DrawOffscreenPlayerArm(localHand, isLocal: true);

            if (Minigame.Phase == CauldronPhase.Countdown && TitleFont != null)
            {
                Vector2 center = new(
                    BronzeCauldronMinigame.StageOriginX + BronzeCauldronMinigame.Center,
                    BronzeCauldronMinigame.StageOriginY + BronzeCauldronMinigame.Center);
                int sec = Math.Clamp((int)MathF.Ceiling(Minigame.CountdownRemaining), 1, 3);
                float frac = Minigame.CountdownRemaining - MathF.Floor(Minigame.CountdownRemaining);
                int fontSize = (int)(134 + frac * 38);
                string numText = sec.ToString();

                DrawCircle(center, 108f, new Color(0.02f, 0.05f, 0.09f, 0.72f));
                DrawArc(center, 108f, 0f, MathF.Tau, 44, new Color("#ffd458"), 6f, true);
                DrawStringOutline(TitleFont, center + new Vector2(-120f, fontSize * 0.34f), numText, HorizontalAlignment.Center, 240f, fontSize, 18, new Color("#050d12"));
                DrawString(TitleFont, center + new Vector2(-120f, fontSize * 0.34f), numText, HorizontalAlignment.Center, 240f, fontSize, new Color("#ffe37d"));
            }
        }

        private void DrawOffscreenPlayerArm(CauldronHandState hand, bool isLocal)
        {
            Vector2 screenPos = new(
                BronzeCauldronMinigame.StageOriginX + hand.X,
                BronzeCauldronMinigame.StageOriginY + hand.Y);
            Vector2 cauldronCenter = new(
                BronzeCauldronMinigame.StageOriginX + BronzeCauldronMinigame.Center,
                BronzeCauldronMinigame.StageOriginY + BronzeCauldronMinigame.Center);

            int totalPlayers = Minigame?.Hands.Count ?? 1;
            bool extendedParty = MultiplayerCompat.IsExtendedParty(totalPlayers);
            Color seatCol = MultiplayerCompat.GetSeatColor(hand.SlotIndex);
            bool isLive = Minigame?.Phase == CauldronPhase.Scramble;

            bool mobileAimingLocal = isLocal && ThingsModConfig.IsMobileModeEnabled && MobileAimingActive;
            bool mobileCancelLocal = mobileAimingLocal && MobileAimCancelZone;

            if (!extendedParty)
            {
                // Preserve 100% identical 1–4 player arm visuals, angles, and badges.
                int slot = hand.SlotIndex % 4;
                if (mobileCancelLocal)
                {
                    DrawMobileCancelRing(screenPos);
                }
                else
                {
                    Color ringCol = mobileAimingLocal
                        ? new Color(1.0f, 0.88f, 0.34f, 0.94f)
                        : new Color(seatCol.R, seatCol.G, seatCol.B, isLocal ? (isLive ? 0.80f : 0.38f) : 0.42f);
                    Color fillCol = mobileAimingLocal
                        ? new Color(1.0f, 0.86f, 0.32f, 0.16f)
                        : new Color(seatCol.R, seatCol.G, seatCol.B, isLocal ? (isLive ? 0.12f : 0.04f) : 0.06f);
                    DrawCircle(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, fillCol);
                    DrawArc(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, 0f, MathF.Tau, 40, ringCol, mobileAimingLocal ? 4.0f : (isLocal ? 3.0f : 2.0f), true);
                }

                HandTextures.TryGetValue(hand.Player.NetId, out var texPair);
                Texture2D? tex = hand.IsClenched
                    ? ThingsMinigameUiTheme.FirstValidTexture(texPair.Rock, texPair.Paper)
                    : ThingsMinigameUiTheme.FirstValidTexture(texPair.Paper, texPair.Rock);
                if (tex != null)
                {
                    float baseRot = slot switch
                    {
                        0 => 0f,
                        1 => MathF.PI,
                        2 => MathF.PI * 0.5f,
                        _ => -MathF.PI * 0.5f,
                    };

                    float shoulderTilt = slot switch
                    {
                        0 => Math.Clamp((screenPos.X - cauldronCenter.X) / 1800f, -0.30f, 0.30f),
                        1 => Math.Clamp(-(screenPos.X - cauldronCenter.X) / 1800f, -0.30f, 0.30f),
                        2 => Math.Clamp((screenPos.Y - cauldronCenter.Y) / 1100f, -0.30f, 0.30f),
                        _ => Math.Clamp(-(screenPos.Y - cauldronCenter.Y) / 1100f, -0.30f, 0.30f),
                    };

                    float slamScale = hand.IsClenched ? 0.94f : 1.0f;
                    float armW = VanillaArmWidth * slamScale;
                    float armH = VanillaArmHeight * slamScale;
                    Color mod = isLocal
                        ? new Color(1f, 1f, 1f, mobileCancelLocal ? 0.42f : (hand.IsClenched ? 0.96f : 0.84f))
                        : new Color(0.86f, 0.88f, 0.92f, hand.IsClenched ? 0.82f : 0.62f);

                    DrawSetTransform(screenPos, baseRot + shoulderTilt, Vector2.One);
                    DrawTextureRect(
                        tex,
                        new Rect2(-armW * PalmAnchorX, -armH * PalmAnchorY, armW, armH),
                        false,
                        mod);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }

                if (BodyFont != null)
                {
                    string badge = $"P{hand.SlotIndex + 1} · {hand.Player.Character.Title.GetFormattedText()} ({hand.GrabsRemaining})";
                    float labelY = slot == 1
                        ? Math.Clamp(screenPos.Y + BronzeCauldronMinigame.PalmCaptureRadius + 22f, 28f, 1054f)
                        : Math.Clamp(screenPos.Y - BronzeCauldronMinigame.PalmCaptureRadius - 10f, 28f, 1054f);
                    float labelX = Math.Clamp(screenPos.X - 96f, 16f, 1180f);
                    DrawStringOutline(BodyFont, new Vector2(labelX, labelY), badge, HorizontalAlignment.Center, 192f, 15, 6, new Color("#030a0f"));
                    DrawString(BodyFont, new Vector2(labelX, labelY), badge, HorizontalAlignment.Center, 192f, 15, seatCol);
                }
                return;
            }

            // 5–32+ players: radial perimeter entry angles + tiered remote de-occlusion so the cauldron stays legible.
            float startAngle = MathF.PI * 0.5f + hand.SlotIndex * (MathF.Tau / Math.Max(1, totalPlayers));
            Vector2 startDir = new(MathF.Cos(startAngle), MathF.Sin(startAngle));
            Vector2 tangent = new(startDir.Y, -startDir.X);
            float radialRot = startAngle - MathF.PI * 0.5f;
            float radialTilt = Math.Clamp((screenPos - cauldronCenter).Dot(tangent) / 1600f, -0.28f, 0.28f);

            bool drawRemoteArm = isLocal || totalPlayers <= 16;
            float ringAlpha = isLocal
                ? (isLive ? 0.84f : 0.40f)
                : (totalPlayers >= 17
                    ? (hand.IsClenched ? 0.84f : 0.44f)
                    : (totalPlayers >= 9
                        ? (hand.IsClenched ? 0.72f : 0.36f)
                        : 0.40f));
            float fillAlpha = isLocal
                ? (isLive ? 0.13f : 0.04f)
                : (hand.IsClenched ? 0.14f : 0.04f);
            float ringWidth = isLocal
                ? 3.2f
                : (totalPlayers >= 17 && hand.IsClenched ? 3.0f : 1.8f);

            if (mobileCancelLocal)
            {
                DrawMobileCancelRing(screenPos);
            }
            else if (mobileAimingLocal)
            {
                DrawCircle(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, new Color(1.0f, 0.86f, 0.32f, 0.16f));
                DrawArc(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, 0f, MathF.Tau, 36, new Color(1.0f, 0.88f, 0.34f, 0.94f), 4.0f, true);
            }
            else
            {
                DrawCircle(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, new Color(seatCol.R, seatCol.G, seatCol.B, fillAlpha));
                DrawArc(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, 0f, MathF.Tau, 36, new Color(seatCol.R, seatCol.G, seatCol.B, ringAlpha), ringWidth, true);
            }

            if (!isLocal && !drawRemoteArm)
            {
                // 17–32+ players: crisp directional perimeter tick + grab-clench flash ring instead of overlapping giant arms.
                Vector2 tickInner = screenPos + startDir * (BronzeCauldronMinigame.PalmCaptureRadius - 4f);
                Vector2 tickOuter = screenPos + startDir * (BronzeCauldronMinigame.PalmCaptureRadius + 10f);
                DrawLine(tickInner, tickOuter, new Color(seatCol.R, seatCol.G, seatCol.B, hand.IsClenched ? 0.90f : 0.55f), 2.5f, true);
                if (hand.IsClenched)
                {
                    DrawArc(
                        screenPos,
                        BronzeCauldronMinigame.PalmCaptureRadius * 0.78f,
                        0f,
                        MathF.Tau,
                        28,
                        new Color(seatCol.R, seatCol.G, seatCol.B, 0.85f),
                        3.0f,
                        true);
                }
            }
            else
            {
                HandTextures.TryGetValue(hand.Player.NetId, out var texPair);
                Texture2D? tex = hand.IsClenched
                    ? ThingsMinigameUiTheme.FirstValidTexture(texPair.Rock, texPair.Paper)
                    : ThingsMinigameUiTheme.FirstValidTexture(texPair.Paper, texPair.Rock);
                if (tex != null)
                {
                    float tierScale = isLocal ? 1.0f : (totalPlayers <= 8 ? 0.72f : 0.48f);
                    float slamScale = (hand.IsClenched ? 0.94f : 1.0f) * tierScale;
                    float armW = VanillaArmWidth * slamScale;
                    float armH = VanillaArmHeight * slamScale;
                    float armAlpha = isLocal
                        ? (mobileCancelLocal ? 0.42f : (hand.IsClenched ? 0.96f : 0.84f))
                        : (totalPlayers <= 8
                            ? (hand.IsClenched ? 0.60f : 0.38f)
                            : (hand.IsClenched ? 0.46f : 0.24f));
                    Color mod = isLocal
                        ? new Color(1f, 1f, 1f, armAlpha)
                        : new Color(0.86f, 0.88f, 0.92f, armAlpha);

                    DrawSetTransform(screenPos, radialRot + radialTilt, Vector2.One);
                    DrawTextureRect(
                        tex,
                        new Rect2(-armW * PalmAnchorX, -armH * PalmAnchorY, armW, armH),
                        false,
                        mod);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }
            }

            if (BodyFont != null)
            {
                string badge;
                int badgeFontSize;
                float badgeWidth;
                if (isLocal || totalPlayers <= 8)
                {
                    badge = $"P{hand.SlotIndex + 1} · {hand.Player.Character.Title.GetFormattedText()} ({hand.GrabsRemaining})";
                    badgeFontSize = isLocal ? 15 : 14;
                    badgeWidth = 192f;
                }
                else if (totalPlayers <= 16)
                {
                    badge = $"P{hand.SlotIndex + 1} ({hand.GrabsRemaining})";
                    badgeFontSize = 13;
                    badgeWidth = 112f;
                }
                else
                {
                    badge = $"P{hand.SlotIndex + 1}";
                    badgeFontSize = 12;
                    badgeWidth = 72f;
                }

                bool isUpperHalf = MathF.Sin(startAngle) < -0.25f;
                float labelY = isUpperHalf
                    ? Math.Clamp(screenPos.Y + BronzeCauldronMinigame.PalmCaptureRadius + 20f, 28f, 1054f)
                    : Math.Clamp(screenPos.Y - BronzeCauldronMinigame.PalmCaptureRadius - 10f, 28f, 1054f);
                float labelX = Math.Clamp(screenPos.X - badgeWidth * 0.5f, 16f, 1340f - badgeWidth);
                DrawStringOutline(BodyFont, new Vector2(labelX, labelY), badge, HorizontalAlignment.Center, badgeWidth, badgeFontSize, 5, new Color("#030a0f"));
                DrawString(BodyFont, new Vector2(labelX, labelY), badge, HorizontalAlignment.Center, badgeWidth, badgeFontSize, seatCol);
            }
        }

        private void DrawMobileCancelRing(Vector2 screenPos)
        {
            const int dashCount = 12;
            float step = MathF.Tau / dashCount;
            DrawCircle(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, new Color(1.0f, 0.36f, 0.34f, 0.08f));
            Color dashCol = new(1.0f, 0.42f, 0.38f, 0.82f);
            for (int i = 0; i < dashCount; i++)
            {
                float a0 = i * step + 0.06f;
                float a1 = a0 + step * 0.54f;
                DrawArc(screenPos, BronzeCauldronMinigame.PalmCaptureRadius, a0, a1, 5, dashCol, 3.0f, true);
            }
        }
    }

    private BronzeCauldronMinigame _minigame = null!;
    private CauldronArenaCanvas _arenaCanvas = null!;
    private CauldronHandsCanvas _handsCanvas = null!;
    private ThingsMinigameUiTheme.FloatingPopLayer _popLayer = null!;

    private RichTextLabel _bottomStatusRtl = null!;
    private RichTextLabel _standingsRtl = null!;
    private RichTextLabel _mobilePhaseHintRtl = null!;
    private RichTextLabel _rulesRtl = null!;
    private ThingsMinigameUiTheme.NativeProceedButton _finishButton = null!;

    private const long RemoteGrabSfxCooldownMs = 150;
    private const float ControllerAimSpeedPxPerSec = 540f;
    private const float ControllerAimMaxRadius =
        BronzeCauldronMinigame.CauldronInnerRadius + BronzeCauldronMinigame.PalmCaptureRadius * 0.35f;
    private const float MobileEffectiveBasinRadius =
        BronzeCauldronMinigame.CauldronInnerRadius + BronzeCauldronMinigame.PalmCaptureRadius + 24f;
    private const float MobileCancelDragRadius =
        BronzeCauldronMinigame.CauldronInnerRadius + BronzeCauldronMinigame.PalmCaptureRadius + 96f;

    private Font? _titleFont;
    private Font? _bodyFont;
    private Font? _numberFont;
    private float _handSyncTimer;
    private float _handHeartbeatTimer;
    private float _lastSentHandX = float.NaN;
    private float _lastSentHandY = float.NaN;
    private bool _lastSentClenched;
    private bool _hasOpened;
    private bool _configSubscribed;
    private bool _configDirtyWhileHidden;
    private bool _mobileAiming;
    private bool _mobileCountdownDragging;
    private bool _mobileDragOutOfBounds;
    private bool _usedDirectionalNav;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _acceptDeduper;
    private ThingsMinigameUiTheme.CrossKindInputDeduper _cancelDeduper;
    private string _lastFeedbackKey = string.Empty;
    private string _lastFeedbackActor = string.Empty;
    private int _lastFeedbackValue;
    private long _lastRemoteGrabSfxMs = -RemoteGrabSfxCooldownMs;

    public NetScreenType ScreenType => NetScreenType.None;
    public bool UseSharedBackstop => true;
    public Control? DefaultFocusedControl => _finishButton;
    internal bool WasClosedByOverlayStack { get; private set; }

    public static NBronzeCauldronScreen Create(BronzeCauldronMinigame minigame)
    {
        var screen = new NBronzeCauldronScreen
        {
            Name = "STS2ThingsBronzeCauldronScreen",
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None,
        };
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        screen._minigame = minigame;
        screen.BuildUi();
        return screen;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!_configSubscribed)
        {
            _configSubscribed = true;
            ThingsModConfig.Changed += OnConfigChanged;
        }
        ApplyMobileModeUi();
    }

    private float GetHandSyncInterval()
    {
        int playerCount = _minigame.Hands.Count;
        if (playerCount <= MultiplayerCompat.VanillaMaxPlayers)
            return 0.05f; // 20 Hz (unchanged for 1–4 players)
        if (playerCount <= 8)
            return 0.10f; // 10 Hz
        if (playerCount <= 16)
            return 0.18f; // ~5.5 Hz
        return 0.30f;     // ~3.3 Hz for 17+ players
    }

    private static Vector2 ReadControllerAimVector()
    {
        Vector2 stick = ThingsMinigameUiTheme.ReadLeftStick(0.20f);
        bool left = Input.IsKeyPressed(Key.Left)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiLeftAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadLeft);
        bool right = Input.IsKeyPressed(Key.Right)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiRightAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadRight);
        bool up = Input.IsKeyPressed(Key.Up)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiUpAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadUp);
        bool down = Input.IsKeyPressed(Key.Down)
            || ThingsMinigameUiTheme.IsInputActionPressedSafe(ThingsMinigameUiTheme.UiDownAction)
            || ThingsMinigameUiTheme.IsAnyJoyButtonPressed(JoyButton.DpadDown);

        float digitalX = (right ? 1f : 0f) - (left ? 1f : 0f);
        float digitalY = (down ? 1f : 0f) - (up ? 1f : 0f);
        Vector2 aim = new(
            digitalX != 0f ? digitalX : stick.X,
            digitalY != 0f ? digitalY : stick.Y);
        float len = aim.Length();
        if (len > 1f)
            aim /= len;
        return aim;
    }

    public override void _Process(double delta)
    {
        if (_minigame == null)
            return;

        // Keep countdown, treasure orbit, and (on host) timeout finalization running even while
        // peeking at Map/Deck/Pause so neither host nor non-host clients stall or phase-shift.
        bool advanceWhileHidden = !Visible && !_minigame.IsComplete;
        if (!Visible && !advanceWhileHidden)
            return;

        float dt = (float)delta;
        _minigame.Advance(dt);

        if (!Visible)
            return;

        if (!_minigame.IsComplete && _minigame.LocalHand is { } aimHand)
        {
            Vector2 aim = ReadControllerAimVector();
            if (aim.LengthSquared() > 0.0004f)
            {
                _usedDirectionalNav = true;
                float nx = aimHand.X + aim.X * ControllerAimSpeedPxPerSec * dt;
                float ny = aimHand.Y + aim.Y * ControllerAimSpeedPxPerSec * dt;
                float dx = nx - BronzeCauldronMinigame.Center;
                float dy = ny - BronzeCauldronMinigame.Center;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist > ControllerAimMaxRadius && dist > 0.001f)
                {
                    float scale = ControllerAimMaxRadius / dist;
                    nx = BronzeCauldronMinigame.Center + dx * scale;
                    ny = BronzeCauldronMinigame.Center + dy * scale;
                }
                _minigame.UpdateLocalHandPosition(nx, ny);
            }
        }

        _handSyncTimer += dt;
        _handHeartbeatTimer += dt;
        if (_handSyncTimer >= GetHandSyncInterval() && !_minigame.IsComplete)
        {
            _handSyncTimer = 0f;
            CauldronHandState? local = _minigame.LocalHand;
            if (local != null)
            {
                bool shouldSend = true;
                if (MultiplayerCompat.IsExtendedParty(_minigame.Hands.Count) && !float.IsNaN(_lastSentHandX))
                {
                    float dx = local.X - _lastSentHandX;
                    float dy = local.Y - _lastSentHandY;
                    bool moved = dx * dx + dy * dy >= 36f; // >= 6px displacement
                    bool clenchChanged = local.IsClenched != _lastSentClenched;
                    bool heartbeatDue = _handHeartbeatTimer >= 0.8f;
                    shouldSend = moved || clenchChanged || heartbeatDue;
                }

                if (shouldSend)
                {
                    _lastSentHandX = local.X;
                    _lastSentHandY = local.Y;
                    _lastSentClenched = local.IsClenched;
                    _handHeartbeatTimer = 0f;
                    ThingsEventMinigameSync.SendCauldronHandUpdate(local.X, local.Y, local.IsClenched);
                }
            }
        }

        _arenaCanvas.QueueRedraw();
        _handsCanvas.QueueRedraw();
    }

    public override void _UnhandledInput(InputEvent ev)
    {
        if (!Visible || _minigame == null)
            return;
        if (ThingsMinigameUiTheme.IsPauseOrEscapeEvent(ev))
            return;

        if (ev is InputEventJoypadButton { Pressed: true } ||
            ev is InputEventJoypadMotion { AxisValue: > 0.25f or < -0.25f })
        {
            _usedDirectionalNav = true;
        }

        if (ThingsMinigameUiTheme.IsAcceptPressed(ev) || ThingsMinigameUiTheme.IsKeyboardConfirmKey(ev))
        {
            if (_acceptDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_minigame.IsComplete)
            {
                _minigame.ConfirmUiExit();
            }
            else if (_minigame.Phase == CauldronPhase.Scramble)
            {
                TriggerLocalGrab();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_minigame.IsComplete &&
            (ThingsMinigameUiTheme.IsCancelPressed(ev) || ThingsMinigameUiTheme.IsStartPressed(ev)))
        {
            if (_cancelDeduper.IsDuplicate(ev))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            _minigame.ConfirmUiExit();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (!_minigame.IsComplete &&
            (ThingsMinigameUiTheme.TryGetDirectionalStep(ev, out _, out _) ||
             (ev is InputEventKey dirKey && dirKey.Pressed &&
              dirKey.Keycode is Key.Left or Key.Right or Key.Up or Key.Down)))
        {
            _usedDirectionalNav = true;
            GetViewport().SetInputAsHandled();
        }
    }

    public void AfterOverlayOpened()
    {
        if (_minigame != null)
        {
            _lastFeedbackKey = _minigame.LastFeedbackKey;
            _lastFeedbackActor = _minigame.LastFeedbackActor;
            _lastFeedbackValue = _minigame.LastFeedbackValue;
            _minigame.StateChanged += RefreshStatus;
            _minigame.CountdownTicked += OnCountdownTicked;
            _minigame.PhaseChanged += OnPhaseChanged;
            _minigame.GrabApplied += OnGrabApplied;
            if (_minigame.Phase == CauldronPhase.Countdown)
                ThingsSfx.PlayUi(ThingsSfx.CauldronCountdown, 4.5f);
        }
        _hasOpened = true;
        RefreshStatus();
    }

    public void AfterOverlayClosed()
    {
        WasClosedByOverlayStack = true;
        UnsubscribeMinigameEvents();
        _minigame?.ForceEnd();
        this.QueueFreeSafely();
    }

    public void AfterOverlayShown()
    {
        Visible = true;
        MouseFilter = MouseFilterEnum.Stop;
        if (_configDirtyWhileHidden)
        {
            _configDirtyWhileHidden = false;
            ApplyConfigChangeRefresh();
        }
        _arenaCanvas?.QueueRedraw();
        _handsCanvas?.QueueRedraw();
    }

    public void AfterOverlayHidden()
    {
        ResetInteractionState();
        Visible = false;
    }

    public override void _ExitTree()
    {
        UnsubscribeMinigameEvents();
        _minigame?.ForceEnd();
    }

    private void ResetInteractionState()
    {
        ClearMobileAimState();
        _acceptDeduper.Reset();
        _cancelDeduper.Reset();
        if (_finishButton != null && GodotObject.IsInstanceValid(_finishButton))
            _finishButton.ResetInteractionState();
    }

    private void UnsubscribeMinigameEvents()
    {
        _configDirtyWhileHidden = false;
        ResetInteractionState();
        if (_configSubscribed)
        {
            _configSubscribed = false;
            ThingsModConfig.Changed -= OnConfigChanged;
        }
        if (_minigame == null)
            return;
        _minigame.StateChanged -= RefreshStatus;
        _minigame.CountdownTicked -= OnCountdownTicked;
        _minigame.PhaseChanged -= OnPhaseChanged;
        _minigame.GrabApplied -= OnGrabApplied;
    }

    private void OnConfigChanged()
    {
        if (!ThingsEventMinigameSync.IsRunActive)
            return;
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || !IsInsideTree() || _minigame == null)
            return;
        if (!Visible)
        {
            _configDirtyWhileHidden = true;
            return;
        }
        ApplyConfigChangeRefresh();
    }

    private void ApplyConfigChangeRefresh()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion() || !IsInsideTree() || _minigame == null)
            return;
        ClearMobileAimState();
        ApplyMobileModeUi();
        RefreshStatus();
    }

    private static Vector2 StageToArena(Vector2 stagePos) =>
        new(stagePos.X - BronzeCauldronMinigame.StageOriginX, stagePos.Y - BronzeCauldronMinigame.StageOriginY);

    private static float DistanceFromCauldronCenter(Vector2 arenaPos)
    {
        float dx = arenaPos.X - BronzeCauldronMinigame.Center;
        float dy = arenaPos.Y - BronzeCauldronMinigame.Center;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private void ClearMobileAimState()
    {
        _mobileAiming = false;
        _mobileCountdownDragging = false;
        _mobileDragOutOfBounds = false;
        SyncMobileAimCanvasState();
    }

    private void SyncMobileAimCanvasState()
    {
        if (_arenaCanvas != null)
            _arenaCanvas.SuppressLocalCoverHighlight = ThingsModConfig.IsMobileModeEnabled && _mobileDragOutOfBounds;
        if (_handsCanvas != null)
        {
            _handsCanvas.MobileAimingActive = ThingsModConfig.IsMobileModeEnabled && _mobileAiming;
            _handsCanvas.MobileAimCancelZone = ThingsModConfig.IsMobileModeEnabled && _mobileAiming && _mobileDragOutOfBounds;
        }
    }

    private void OnCountdownTicked(int _)
    {
        ThingsSfx.PlayUi(ThingsSfx.CauldronCountdown, 4.5f);
    }

    private void OnPhaseChanged(CauldronPhase phase)
    {
        if (ThingsModConfig.IsMobileModeEnabled)
        {
            if (phase == CauldronPhase.Scramble && _mobileCountdownDragging)
            {
                _mobileCountdownDragging = false;
                CauldronHandState? local = _minigame.LocalHand;
                if (local != null && local.GrabsRemaining > 0)
                {
                    _mobileAiming = true;
                    _mobileDragOutOfBounds =
                        DistanceFromCauldronCenter(new Vector2(local.X, local.Y)) > MobileEffectiveBasinRadius;
                }
            }
            else if (phase == CauldronPhase.Complete)
            {
                ClearMobileAimState();
            }
            SyncMobileAimCanvasState();
        }
        if (phase is CauldronPhase.Scramble or CauldronPhase.Complete)
            ThingsSfx.PlayUi(ThingsSfx.CauldronGong, 5.5f);
    }

    private void OnGrabApplied(ulong playerNetId, int newlyClaimed, bool claimedRelic)
    {
        if (playerNetId == _minigame.LocalPlayerNetId)
        {
            if (claimedRelic)
                SfxCmd.Play("event:/sfx/ui/enchant_shimmer");
            else if (newlyClaimed > 0)
                ThingsSfx.PlayUi(ThingsSfx.CauldronGrab, 4.5f);
            else
                ThingsSfx.PlayUi(ThingsSfx.CauldronMiss, 4.5f);
            return;
        }

        // Throttle remote player grabs in multiplayer lobbies so 32-player lobbies never clip.
        long now = System.Environment.TickCount64;
        if (now - _lastRemoteGrabSfxMs < RemoteGrabSfxCooldownMs)
            return;
        _lastRemoteGrabSfxMs = now;

        if (claimedRelic)
        {
            SfxCmd.Play("event:/sfx/ui/enchant_shimmer", 0.6f);
        }
        else
        {
            ThingsSfx.PlayUi(newlyClaimed > 0 ? ThingsSfx.CauldronGrab : ThingsSfx.CauldronMiss, 1.5f);
        }
    }

    private void BuildUi()
    {
        _titleFont = ThingsMinigameUiTheme.GetTitleFont();
        _bodyFont = ThingsMinigameUiTheme.GetBodyFont();
        _numberFont = ThingsMinigameUiTheme.GetNumberFont();

        var outerFill = new ColorRect
        {
            Color = new Color("#050912"),
            MouseFilter = MouseFilterEnum.Stop,
        };
        AddChild(outerFill);
        outerFill.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var stage = new Control
        {
            Name = "CauldronStage",
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = true,
        };
        AddChild(stage);
        stage.AnchorLeft = 0.5f;
        stage.AnchorTop = 0.5f;
        stage.AnchorRight = 0.5f;
        stage.AnchorBottom = 0.5f;
        stage.OffsetLeft = -960f;
        stage.OffsetTop = -540f;
        stage.OffsetRight = 960f;
        stage.OffsetBottom = 540f;

        var bg = new TextureRect
        {
            Name = "CauldronBackdrop",
            Texture = ThingsMinigameUiTheme.TryLoadTexture(BackdropPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var stageInput = new Control
        {
            Name = "CauldronStageInput",
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Cross,
        };
        stage.AddChild(stageInput);
        stageInput.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        stageInput.GuiInput += ev =>
        {
            if (ev is InputEventMouseMotion or InputEventMouseButton)
                _usedDirectionalNav = false;

            if (ThingsModConfig.IsMobileModeEnabled)
            {
                if (_minigame.IsComplete)
                {
                    if (_mobileAiming || _mobileCountdownDragging)
                        ClearMobileAimState();
                    return;
                }

                if (ev is InputEventMouseButton mbMobile && mbMobile.ButtonIndex == MouseButton.Left)
                {
                    Vector2 arenaPos = StageToArena(mbMobile.Position);
                    float dist = DistanceFromCauldronCenter(arenaPos);

                    if (mbMobile.Pressed)
                    {
                        if (dist > MobileEffectiveBasinRadius)
                        {
                            AcceptEvent();
                            return;
                        }

                        _minigame.UpdateLocalHandPosition(arenaPos.X, arenaPos.Y);
                        _mobileDragOutOfBounds = false;
                        if (_minigame.Phase == CauldronPhase.Scramble)
                        {
                            if ((_minigame.LocalHand?.GrabsRemaining ?? 0) > 0)
                                _mobileAiming = true;
                        }
                        else if (_minigame.Phase == CauldronPhase.Countdown)
                        {
                            _mobileCountdownDragging = true;
                        }
                        SyncMobileAimCanvasState();
                        AcceptEvent();
                    }
                    else if (_mobileAiming)
                    {
                        ClearMobileAimState();
                        if (_minigame.Phase == CauldronPhase.Scramble && dist <= MobileEffectiveBasinRadius)
                        {
                            _minigame.UpdateLocalHandPosition(arenaPos.X, arenaPos.Y);
                            TriggerLocalGrab();
                        }
                        AcceptEvent();
                    }
                    else if (_mobileCountdownDragging)
                    {
                        ClearMobileAimState();
                        AcceptEvent();
                    }
                }
                else if (ev is InputEventMouseMotion mmMobile && (_mobileAiming || _mobileCountdownDragging))
                {
                    Vector2 arenaPos = StageToArena(mmMobile.Position);
                    float dist = DistanceFromCauldronCenter(arenaPos);
                    _mobileDragOutOfBounds = _mobileAiming && dist > MobileEffectiveBasinRadius;

                    if (dist > MobileCancelDragRadius && dist > 0.001f)
                    {
                        float scale = MobileCancelDragRadius / dist;
                        arenaPos = new Vector2(
                            BronzeCauldronMinigame.Center + (arenaPos.X - BronzeCauldronMinigame.Center) * scale,
                            BronzeCauldronMinigame.Center + (arenaPos.Y - BronzeCauldronMinigame.Center) * scale);
                    }
                    _minigame.UpdateLocalHandPosition(arenaPos.X, arenaPos.Y);
                    SyncMobileAimCanvasState();
                }
                return;
            }

            if (ev is InputEventMouseMotion mm && !_minigame.IsComplete)
            {
                _minigame.UpdateLocalHandPosition(
                    mm.Position.X - BronzeCauldronMinigame.StageOriginX,
                    mm.Position.Y - BronzeCauldronMinigame.StageOriginY);
            }
            else if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && !_minigame.IsComplete)
            {
                _minigame.UpdateLocalHandPosition(
                    mb.Position.X - BronzeCauldronMinigame.StageOriginX,
                    mb.Position.Y - BronzeCauldronMinigame.StageOriginY);
                if (_minigame.Phase == CauldronPhase.Scramble)
                    TriggerLocalGrab();
                AcceptEvent();
            }
        };

        // Colossal 720x720 Bronze Tripod mouth cavity aligned at (400, 180)
        var playfield = new Control
        {
            Name = "CauldronPlayfield",
            Position = new Vector2(BronzeCauldronMinigame.StageOriginX, BronzeCauldronMinigame.StageOriginY),
            Size = new Vector2(BronzeCauldronMinigame.BoardSize, BronzeCauldronMinigame.BoardSize),
            ClipContents = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stage.AddChild(playfield);

        _arenaCanvas = new CauldronArenaCanvas
        {
            Name = "CauldronArenaCanvas",
            Minigame = _minigame,
            RareRelicIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/minigames/things_loot_relic_rare_box.png")
                ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_relic.png"),
            CommonRelicIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_relic.png"),
            GoldSingleIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_gold.png"),
            GoldStackIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_big_gold.png")
                ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_gold.png"),
            PotionEmeraldIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_rare_potion.png"),
            PotionAmberIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_rare_potion.png"),
            CardIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_uncommon_card_reward.png")
                ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/events/crystal_sphere/crystal_sphere_common_card_reward.png"),
            UpgradeIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/powers/hammer_time_power.png"),
            MaxHpIcon = ThingsMinigameUiTheme.TryLoadTexture("res://images/atlases/ui_atlas.sprites/top_bar/top_bar_heart.tres")
                ?? ThingsMinigameUiTheme.TryLoadTexture("res://images/ui/emote/heart.png"),
            NumberFont = _numberFont,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        playfield.AddChild(_arenaCanvas);
        _arenaCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _handsCanvas = new CauldronHandsCanvas
        {
            Name = "HandsLayer",
            Minigame = _minigame,
            TitleFont = _titleFont,
            BodyFont = _bodyFont,
            MouseFilter = MouseFilterEnum.Ignore,
        };

        Texture2D? fallbackPaper = ThingsMinigameUiTheme.TryLoadTexture("res://images/ui/hands/multiplayer_hand_ironclad_paper.png");
        Texture2D? fallbackRock = ThingsMinigameUiTheme.TryLoadTexture("res://images/ui/hands/multiplayer_hand_ironclad_rock.png");
        foreach (CauldronHandState hand in _minigame.Hands)
        {
            string slug = hand.Player.Character.Id.Entry.ToLowerInvariant();
            Texture2D? paper = ThingsMinigameUiTheme.TryLoadTexture($"res://images/ui/hands/multiplayer_hand_{slug}_paper.png") ?? fallbackPaper;
            Texture2D? rock = ThingsMinigameUiTheme.TryLoadTexture($"res://images/ui/hands/multiplayer_hand_{slug}_rock.png") ?? fallbackRock;
            _handsCanvas.HandTextures[hand.Player.NetId] = (paper, rock);
        }

        stage.AddChild(_handsCanvas);
        _handsCanvas.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _popLayer = ThingsMinigameUiTheme.FloatingPopLayer.Create(_titleFont);
        _popLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _popLayer.Position = new Vector2(BronzeCauldronMinigame.StageOriginX, BronzeCauldronMinigame.StageOriginY);
        _popLayer.Size = new Vector2(BronzeCauldronMinigame.BoardSize, BronzeCauldronMinigame.BoardSize);
        _popLayer.ClipContents = false;
        stage.AddChild(_popLayer);

        // Minimal vanilla CrystalSphere-style HUD Layer (no top-left title, no bottom helper bar)
        var hud = new Control
        {
            Name = "HudRoot",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Bottom-Left: Clean vanilla counter + phase timer
        _bottomStatusRtl = ThingsMinigameUiTheme.MakeOutlinedRichText(
            string.Empty,
            28,
            ThingsMinigameUiTheme.VanillaCream,
            new Color("#050a12"),
            _titleFont,
            outlineSize: 10,
            shadowX: 4,
            shadowY: 3,
            align: HorizontalAlignment.Left,
            wrap: true);
        hud.AddChild(_bottomStatusRtl);
        _bottomStatusRtl.AnchorLeft = 0f;
        _bottomStatusRtl.AnchorRight = 0f;
        _bottomStatusRtl.AnchorTop = 1f;
        _bottomStatusRtl.AnchorBottom = 1f;
        _bottomStatusRtl.OffsetLeft = 56f;
        _bottomStatusRtl.OffsetRight = 400f;
        _bottomStatusRtl.OffsetTop = -114f;
        _bottomStatusRtl.OffsetBottom = -34f;

        // Right Column: Narrow vanilla CrystalSphere 372px width (x = 1496..1868, safely >= 1340!)
        var rightAnchor = new Control
        {
            Name = "RightUi",
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hud.AddChild(rightAnchor);
        rightAnchor.AnchorLeft = 1f;
        rightAnchor.AnchorRight = 1f;
        rightAnchor.AnchorTop = 0f;
        rightAnchor.AnchorBottom = 1f;
        rightAnchor.OffsetLeft = -424f;
        rightAnchor.OffsetRight = -52f;
        rightAnchor.OffsetTop = 64f;
        rightAnchor.OffsetBottom = -196f;

        var rightCenter = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rightCenter.AddThemeConstantOverride("separation", 18);
        rightAnchor.AddChild(rightCenter);
        rightCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        // Single clean narrow cauldron plaque (ZERO dividers, ZERO console log!)
        PanelContainer plaque = ThingsMinigameUiTheme.CreateCrystalPlaquePanel(
            new Color(0.03f, 0.08f, 0.14f, 0.86f),
            padH: 24,
            padV: 22);
        rightCenter.AddChild(plaque);

        var plaqueBox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        plaqueBox.AddThemeConstantOverride("separation", 14);
        plaque.AddChild(plaqueBox);

        plaqueBox.AddChild(ThingsMinigameUiTheme.MakeVanillaPlaqueHeader(
            ThingsMinigameUiTheme.Tr("THINGS_BRONZE_CAULDRON.ui.standingsTitle"),
            _titleFont,
            fontSize: 22,
            align: HorizontalAlignment.Left));

        bool extendedStandings = MultiplayerCompat.IsExtendedParty(_minigame.Hands.Count);
        var standingsScroll = new ScrollContainer
        {
            Name = "StandingsScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = extendedStandings
                ? ScrollContainer.ScrollMode.Auto
                : ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = extendedStandings
                ? new Vector2(320f, MathF.Min(460f, 28f * _minigame.Hands.Count + 12f))
                : Vector2.Zero,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
            MouseFilter = extendedStandings ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore,
        };
        plaqueBox.AddChild(standingsScroll);

        _standingsRtl = ThingsMinigameUiTheme.MakeVanillaPlaqueBody(string.Empty, _bodyFont, fontSize: extendedStandings ? 15 : 17);
        _standingsRtl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        standingsScroll.AddChild(_standingsRtl);

        _mobilePhaseHintRtl = ThingsMinigameUiTheme.MakeVanillaPlaqueBody(string.Empty, _bodyFont, fontSize: 17);
        _mobilePhaseHintRtl.Visible = ThingsModConfig.IsMobileModeEnabled;
        plaqueBox.AddChild(_mobilePhaseHintRtl);

        _rulesRtl = ThingsMinigameUiTheme.MakeVanillaPlaqueBody(string.Empty, _bodyFont, fontSize: 17);
        plaqueBox.AddChild(_rulesRtl);

        // Authentic bottom-right vanilla STS2 ProceedButton
        _finishButton = ThingsMinigameUiTheme.NativeProceedButton.Create(
            ThingsMinigameUiTheme.Tr("THINGS_BRONZE_CAULDRON.ui.btnClaim"),
            _titleFont,
            fontSize: 28);
        _finishButton.AnchorBottomRight(rightInset: 54f, bottomInset: 48f);
        _finishButton.Pressed += () => _minigame.ConfirmUiExit();
        hud.AddChild(_finishButton);

        ApplyMobileModeUi();
    }

    private void ApplyMobileModeUi()
    {
        if (_rulesRtl == null || _mobilePhaseHintRtl == null)
            return;

        bool isMobile = ThingsModConfig.IsMobileModeEnabled;
        if (!isMobile)
        {
            _mobilePhaseHintRtl.Visible = false;
            _rulesRtl.Text = $"[color=#c8d6e4]{ThingsMinigameUiTheme.Tr("THINGS_BRONZE_CAULDRON.ui.rules", ("Grabs", BronzeCauldronMinigame.GrabsPerPlayer))}[/color]";
            return;
        }

        _rulesRtl.Text = $"[color=#c8d6e4]{ThingsMinigameUiTheme.TrOrFallback("THINGS_BRONZE_CAULDRON.ui.controlsHintMobile", "开抢后在铜鼎内按住手指移动瞄准，松手瞬间抓取（鼎外点击不扣次数）", "Hold inside the cauldron to aim the capture ring, release to grab (taps outside never waste grabs)")}[/color]";

        int myGrabs = _minigame.LocalHand?.GrabsRemaining ?? 0;
        if (_minigame.Phase == CauldronPhase.Countdown)
        {
            _mobilePhaseHintRtl.Visible = true;
            _mobilePhaseHintRtl.Text = $"[color=#ffe37d]{ThingsMinigameUiTheme.TrOrFallback("THINGS_BRONZE_CAULDRON.ui.statusReadyMobile", "倒计时结束后，在铜鼎内按住瞄准掌心圈、松手即可抓取宝物！", "When the countdown ends, hold inside the cauldron to aim the capture ring and release to snatch!")}[/color]";
        }
        else if (_minigame.Phase == CauldronPhase.Scramble)
        {
            _mobilePhaseHintRtl.Visible = true;
            _mobilePhaseHintRtl.Text = $"[color=#96e6a8]{ThingsMinigameUiTheme.TrFormatOrFallback("THINGS_BRONZE_CAULDRON.ui.statusScrambleMobile", "铜鼎内按住瞄准、松手抓取（剩 {0} 次）", "Hold inside cauldron to aim, release to grab! Grabs left: {0}", myGrabs)}[/color]";
        }
        else
        {
            _mobilePhaseHintRtl.Visible = false;
        }
    }

    private void TriggerLocalGrab()
    {
        if (_minigame.TryLocalGrab(out float gx, out float gy, out bool sendToHost) && sendToHost)
        {
            ThingsEventMinigameSync.SendCauldronGrabRequest(gx, gy);
        }
    }

    private void RefreshStatus()
    {
        CauldronHandState? local = _minigame.LocalHand;
        int myGrabs = local?.GrabsRemaining ?? 0;
        string grabsLine = ThingsMinigameUiTheme.Tr(
            "THINGS_BRONZE_CAULDRON.ui.grabsLabel",
            ("Remaining", $"[color=#ffd100]{myGrabs}[/color]"),
            ("Max", BronzeCauldronMinigame.GrabsPerPlayer));

        string timerLine = _minigame.Phase switch
        {
            CauldronPhase.Countdown => ThingsMinigameUiTheme.Tr(
                "THINGS_BRONZE_CAULDRON.ui.timerCountdown",
                ("Seconds", $"[color=#ff9e78]{Math.Max(1, (int)MathF.Ceiling(_minigame.CountdownRemaining))}[/color]")),
            CauldronPhase.Scramble => ThingsMinigameUiTheme.Tr(
                "THINGS_BRONZE_CAULDRON.ui.timerScramble",
                ("Seconds", $"[color=#96e6a8]{Math.Max(0, (int)MathF.Ceiling(_minigame.ScrambleRemaining))}[/color]")),
            _ => ThingsMinigameUiTheme.Tr("THINGS_BRONZE_CAULDRON.ui.timerDone"),
        };
        _bottomStatusRtl.Text = $"{grabsLine}\n[font_size=20]{timerLine}[/font_size]";

        bool extendedStandings = MultiplayerCompat.IsExtendedParty(_minigame.Hands.Count);
        bool pinLocalFirst = _minigame.Hands.Count > 6;
        var orderedHands = new List<CauldronHandState>(_minigame.Hands.Count);
        if (pinLocalFirst && local != null)
            orderedHands.Add(local);
        foreach (CauldronHandState hand in _minigame.Hands)
        {
            if (pinLocalFirst && local != null && hand.Player.NetId == local.Player.NetId)
                continue;
            orderedHands.Add(hand);
        }

        var standingLines = new List<string>(orderedHands.Count);
        foreach (CauldronHandState hand in orderedHands)
        {
            ThingsBronzeCauldronPlayerOutcome po = _minigame.BuildPlayerOutcome(hand.Player.NetId);
            Color sc = MultiplayerCompat.GetSeatColor(hand.SlotIndex);
            string hex = "#" + sc.ToHtml(false);
            int totalRelics = po.RareRelicCount + po.UncommonRelicCount + po.CommonRelicCount;
            string row = ThingsMinigameUiTheme.Tr(
                "THINGS_BRONZE_CAULDRON.ui.standingRow",
                ("Color", hex),
                ("Slot", hand.SlotIndex + 1),
                ("Name", hand.Player.Character.Title.GetFormattedText()),
                ("Items", po.ItemsGrabbed),
                ("Relics", totalRelics),
                ("Gold", po.GoldAmount),
                ("Left", hand.GrabsRemaining));
            if (extendedStandings && hand.Player.NetId == _minigame.LocalPlayerNetId)
                row = $"[color=#ffd15c]▶[/color] [b]{row}[/b]";
            standingLines.Add(row);
        }
        _standingsRtl.Text = string.Join("\n", standingLines);

        if (_hasOpened &&
            (_minigame.LastFeedbackKey != _lastFeedbackKey ||
             _minigame.LastFeedbackActor != _lastFeedbackActor ||
             _minigame.LastFeedbackValue != _lastFeedbackValue))
        {
            _lastFeedbackKey = _minigame.LastFeedbackKey;
            _lastFeedbackActor = _minigame.LastFeedbackActor;
            _lastFeedbackValue = _minigame.LastFeedbackValue;
            if (Visible)
                PopCauldronFeedback(_lastFeedbackKey, _lastFeedbackActor, _lastFeedbackValue);
        }

        _finishButton.Disabled = !_minigame.IsComplete;
        _finishButton.Active = _minigame.IsComplete;
        if (_minigame.IsComplete && Visible && IsInsideTree() &&
            (_usedDirectionalNav || ThingsMinigameUiTheme.IsDirectionalNavigationActive()) &&
            !_finishButton.HasFocus())
        {
            _finishButton.GrabFocus();
        }
        if (ThingsModConfig.IsMobileModeEnabled)
            ApplyMobileModeUi();
        if (Visible)
        {
            _arenaCanvas.QueueRedraw();
            _handsCanvas.QueueRedraw();
        }
    }

    private void PopCauldronFeedback(string key, string actor, int val)
    {
        if (string.IsNullOrEmpty(key) || key.EndsWith("Countdown") || key.EndsWith("Go") || key.EndsWith("Complete"))
            return;

        // Pop right over the active grabbing hand (or basin center as fallback)
        Vector2 pos = new(BronzeCauldronMinigame.Center, BronzeCauldronMinigame.Center);
        foreach (CauldronHandState hand in _minigame.Hands)
        {
            if (hand.LastBurstTimer > 0.35f)
            {
                pos = new Vector2(
                    Math.Clamp(hand.LastBurstX, 120f, 600f),
                    Math.Clamp(hand.LastBurstY - 26f, 100f, 600f));
                break;
            }
        }
        Color col = key.Contains("Miss") || key.Contains("FalseStart")
            ? new Color("#ff9b94")
            : (key.Contains("Rare") ? new Color("#ffe668") : new Color("#f6e4a8"));
        string text = ThingsMinigameUiTheme.Tr(key, ("Actor", actor), ("Value", val));
        _popLayer.Pop(pos, text, col, 21);
    }
}
