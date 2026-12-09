using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
#if STS2_V113_1
using MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby;
#endif
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace STS2_Things.Platform;

/// <summary>
/// Centralized, strongly-typed non-public engine accessors using once-cached compiled delegates
/// and Harmony field refs (zero-RVA-free for third-party IL inspectors and Mono/CoreCLR compatibility).
/// Eliminates scattered ad-hoc reflection across gameplay and UI hooks.
/// </summary>
public static class EngineAccess
{
#if STS2_V111_1
    private static readonly Func<AncientEventModel, RelicModel, string, string?, EventOption> CallAncientRelicOptionCore =
        (AccessTools.DeclaredMethod(
             typeof(AncientEventModel),
             "RelicOption",
             [typeof(RelicModel), typeof(string), typeof(string)])
         ?? throw new MissingMethodException(typeof(AncientEventModel).FullName, "RelicOption(RelicModel, string, string)"))
        .CreateDelegate<Func<AncientEventModel, RelicModel, string, string?, EventOption>>();
#else
    private static readonly Func<AncientEventModel, RelicModel, string, EventOption> CallAncientRelicOptionCore =
        (AccessTools.DeclaredMethod(
             typeof(AncientEventModel),
             "RelicOption",
             [typeof(RelicModel), typeof(string)])
         ?? throw new MissingMethodException(typeof(AncientEventModel).FullName, "RelicOption(RelicModel, string)"))
        .CreateDelegate<Func<AncientEventModel, RelicModel, string, EventOption>>();
#endif

    private static readonly AccessTools.FieldRef<NCard, TextureRect?> GetCardPortraitRef =
        AccessTools.FieldRefAccess<NCard, TextureRect?>("_portrait");

    private static readonly AccessTools.FieldRef<NCard, TextureRect?> GetCardAncientPortraitRef =
        AccessTools.FieldRefAccess<NCard, TextureRect?>("_ancientPortrait");

    private static readonly AccessTools.FieldRef<NCard, MegaCrit.Sts2.addons.mega_text.MegaRichTextLabel?> GetCardDescriptionLabelRef =
        AccessTools.FieldRefAccess<NCard, MegaCrit.Sts2.addons.mega_text.MegaRichTextLabel?>("_descriptionLabel");

    private static readonly AccessTools.FieldRef<NCard, TextureRect?> GetCardEnchantmentIconRef =
        AccessTools.FieldRefAccess<NCard, TextureRect?>("_enchantmentIcon");

    private static readonly AccessTools.FieldRef<NHoverTipSet, VFlowContainer?> GetTextHoverTipContainerRef =
        AccessTools.FieldRefAccess<NHoverTipSet, VFlowContainer?>("_textHoverTipContainer");

    private static readonly AccessTools.FieldRef<NHoverTipSet, NHoverTipCardContainer?> GetCardHoverTipContainerRef =
        AccessTools.FieldRefAccess<NHoverTipSet, NHoverTipCardContainer?>("_cardHoverTipContainer");

    private static readonly Action<PowerModel> CallPowerFlash =
        (AccessTools.DeclaredMethod(typeof(PowerModel), "Flash", Type.EmptyTypes)
         ?? throw new MissingMethodException(typeof(PowerModel).FullName, "Flash"))
        .CreateDelegate<Action<PowerModel>>();

    private static readonly Action<CardModel, int> SetBaseStarCostDelegate = BuildBaseStarCostSetter();

    private static readonly FieldInfo? ActiveHoverTipsField =
        AccessTools.Field(typeof(NHoverTipSet), "_activeHoverTips");

#if STS2_V113_1
    private static readonly MethodInfo? HandleLobbyGameModeChangedMethod =
        AccessTools.Method(typeof(StartRunLobby), "HandleGameModeChangedMessage",
            [typeof(LobbyGameModeChangedMessage), typeof(ulong)]);
#endif

    private static readonly FieldInfo? EventCombatSyncField =
        AccessTools.Field(typeof(EventModel), "_combatSynchronizer");

    public static EventOption CreateAncientRelicOption(
        AncientEventModel ancient,
        RelicModel relic,
        string pageName = "INITIAL")
    {
#if STS2_V111_1
        return CallAncientRelicOptionCore(ancient, relic, pageName, null);
#else
        return CallAncientRelicOptionCore(ancient, relic, pageName);
#endif
    }

    public static void SetCardBaseStarCost(CardModel card, int cost)
    {
        SetBaseStarCostDelegate(card, cost);
    }

    public static CombatState GetEventCombatLayoutState(EventModel eventModel)
    {
        var sync = EventCombatSyncField?.GetValue(eventModel) as EventCombatSynchronizer
            ?? throw new InvalidOperationException($"{eventModel.Id} combat synchronizer is not initialized.");
        return sync.CombatStateForLayout
            ?? throw new InvalidOperationException($"{eventModel.Id} combat layout state is not initialized.");
    }

    public static void ClearPooledCardExtraTextures(NCard card)
    {
        if (GetCardAncientPortraitRef(card) is { } ancientPortrait)
            ancientPortrait.Texture = null;
        if (GetCardEnchantmentIconRef(card) is { } enchantmentIcon)
            enchantmentIcon.Texture = null;
    }

    public static void ResetPooledCardVisualModulates(NCard card)
    {
        if (GetCardPortraitRef(card) is { } portrait && GodotObject.IsInstanceValid(portrait))
            portrait.Modulate = Colors.White;
        if (GetCardAncientPortraitRef(card) is { } ancientPortrait && GodotObject.IsInstanceValid(ancientPortrait))
            ancientPortrait.Modulate = Colors.White;
        if (GetCardDescriptionLabelRef(card) is { } descLabel && GodotObject.IsInstanceValid(descLabel))
            descLabel.Modulate = Colors.White;
    }

    public static (TextureRect? Portrait, TextureRect? AncientPortrait, MegaCrit.Sts2.addons.mega_text.MegaRichTextLabel? DescriptionLabel)
        GetCardVisualParts(NCard card) =>
        (GetCardPortraitRef(card), GetCardAncientPortraitRef(card), GetCardDescriptionLabelRef(card));

    public static Dictionary<Control, NHoverTipSet>? GetActiveHoverTipsDictionary()
    {
        return ActiveHoverTipsField?.GetValue(null) as Dictionary<Control, NHoverTipSet>;
    }

    public static (VFlowContainer? TextContainer, NHoverTipCardContainer? CardContainer) GetHoverTipContainers(NHoverTipSet tipSet)
    {
        return (GetTextHoverTipContainerRef(tipSet), GetCardHoverTipContainerRef(tipSet));
    }

    public static void FlashPower(PowerModel power)
    {
        CallPowerFlash(power);
    }

    public static void UnregisterLeakedLobbyGameModeHandler(StartRunLobby lobby)
    {
#if STS2_V113_1
        if (HandleLobbyGameModeChangedMethod == null || lobby.NetService == null)
            return;
        try
        {
            var handler = Delegate.CreateDelegate(
                typeof(MessageHandlerDelegate<LobbyGameModeChangedMessage>),
                lobby,
                HandleLobbyGameModeChangedMethod,
                throwOnBindFailure: false) as MessageHandlerDelegate<LobbyGameModeChangedMessage>;
            if (handler != null)
                lobby.NetService.UnregisterMessageHandler<LobbyGameModeChangedMessage>(handler);
        }
        catch (Exception ex)
        {
            Log.Debug($"[STS2_Things] StartRunLobby handler cleanup skipped: {ex.Message}");
        }
#else
        _ = lobby;
#endif
    }

    private static Action<CardModel, int> BuildBaseStarCostSetter()
    {
        MethodInfo setter = AccessTools.PropertySetter(typeof(CardModel), nameof(CardModel.BaseStarCost))
            ?? throw new MissingMethodException(typeof(CardModel).FullName, $"set_{nameof(CardModel.BaseStarCost)}");
        return setter.CreateDelegate<Action<CardModel, int>>();
    }
}
