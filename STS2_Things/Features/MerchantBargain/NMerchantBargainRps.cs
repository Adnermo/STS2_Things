using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.TreasureRelicPicking;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using STS2_Things.Audio;

namespace STS2_Things.Features.MerchantBargain;

internal partial class NMerchantBargainRps : Control
{
    private const float FightDuration = 1.5f;
    private const float EntranceDuration = 0.45f;
    private const float ExitDuration = 0.35f;

    private TextureRect _playerHand = null!;
    private TextureRect _merchantHand = null!;
    private Vector2 _playerRestPosition;
    private Vector2 _merchantRestPosition;
    private Vector2 _playerHiddenPosition;
    private Vector2 _merchantHiddenPosition;
    private Texture2D _playerRock = null!;
    private Texture2D _playerPaper = null!;
    private Texture2D _playerScissors = null!;
    private Texture2D _merchantRock = null!;
    private Texture2D _merchantPaper = null!;
    private Texture2D _merchantScissors = null!;

    public static NMerchantBargainRps Create(Player player, Vector2 viewportSize)
    {
        var overlay = new NMerchantBargainRps
        {
            Name = "STS2ThingsMerchantBargainRps",
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        overlay.LoadTextures(player);
        overlay.BuildVisuals(viewportSize);
        return overlay;
    }

    private bool IsAliveInTree() => GodotObject.IsInstanceValid(this) && IsInsideTree();

    private async Task<bool> AwaitTweenFinished(Tween tween)
    {
#if STS2_V113_1
        return await tween.AwaitFinished(this) == TweenOutcome.Finished && IsAliveInTree();
#else
        return await tween.AwaitFinished(this) && IsAliveInTree();
#endif
    }

    public async Task<bool> PlayEntrance()
    {
        if (!IsAliveInTree())
            return false;

        _playerHand.Modulate = Colors.White;
        _merchantHand.Modulate = Colors.White;
        Tween tween = CreateTween().SetParallel();
        tween.TweenProperty(
                _playerHand,
                "position",
                _playerRestPosition,
                EntranceDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(
                _merchantHand,
                "position",
                _merchantRestPosition,
                EntranceDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        return await AwaitTweenFinished(tween);
    }

    public async Task<bool> PlayRound(
        RelicPickingFightMove playerMove,
        RelicPickingFightMove merchantMove)
    {
        if (!IsAliveInTree())
            return false;

        _playerHand.Modulate = Colors.White;
        _merchantHand.Modulate = Colors.White;
        _playerHand.Texture = _playerRock;
        _merchantHand.Texture = _merchantRock;

        Tween playerTween = AnimateThrow(
            _playerHand,
            0f,
            -1f,
            GetPlayerTexture(playerMove),
            playAudio: true);
        Tween merchantTween = AnimateThrow(
            _merchantHand,
            Mathf.Pi,
            1f,
            GetMerchantTexture(merchantMove),
            playAudio: false);
        bool[] results = await Task.WhenAll(
            AwaitTweenFinished(playerTween),
            AwaitTweenFinished(merchantTween));
        return results[0] && results[1] && IsAliveInTree();
    }

    public async Task<bool> PlayTie()
    {
        if (!IsAliveInTree())
            return false;

        ThingsSfx.PlayUi(ThingsSfx.UiClick, 3.5f);
        Color dimmed = new Color(0.7f, 0.7f, 0.7f, 0.75f);
        Tween dimTween = CreateTween().SetParallel();
        dimTween.TweenProperty(_playerHand, "modulate", dimmed, 0.15f);
        dimTween.TweenProperty(_merchantHand, "modulate", dimmed, 0.15f);
        if (!await AwaitTweenFinished(dimTween))
            return false;

        Tween restoreTween = CreateTween().SetParallel();
        restoreTween.TweenProperty(_playerHand, "modulate", Colors.White, 0.2f);
        restoreTween.TweenProperty(_merchantHand, "modulate", Colors.White, 0.2f);
        return await AwaitTweenFinished(restoreTween);
    }

    public async Task<bool> PlayOutcome(bool playerWon)
    {
        if (!IsAliveInTree())
            return false;

        if (playerWon)
            SfxCmd.Play("event:/sfx/ui/enchant_shimmer");
        else
            ThingsSfx.PlayUi(ThingsSfx.MinigameLose, 5f);
        TextureRect loser = playerWon ? _merchantHand : _playerHand;
        Vector2 restingPosition = loser.Position;

        Tween fadeTween = CreateTween();
        fadeTween.TweenProperty(loser, "modulate", new Color(0.45f, 0.45f, 0.45f, 0.45f), 0.45f);

        Tween shakeTween = CreateTween();
        for (int i = 0; i < 6; i++)
        {
            float offset = i % 2 == 0 ? 12f : -12f;
            shakeTween.TweenProperty(loser, "position", restingPosition + Vector2.Right * offset, 0.055f);
        }
        shakeTween.TweenProperty(loser, "position", restingPosition, 0.055f);

        bool[] results = await Task.WhenAll(
            AwaitTweenFinished(fadeTween),
            AwaitTweenFinished(shakeTween));
        if (!results[0] || !results[1] || !IsAliveInTree() || GetTree() is not { } tree)
            return false;

        await tree.CreateTimer(0.3).AwaitSignal(SceneTreeTimer.SignalName.Timeout, this);
        return IsAliveInTree();
    }

    public async Task<bool> PlayExit()
    {
        if (!IsAliveInTree())
            return false;

        Tween tween = CreateTween().SetParallel();
        tween.TweenProperty(
                _playerHand,
                "position",
                _playerHiddenPosition,
                ExitDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.In);
        tween.TweenProperty(
                _merchantHand,
                "position",
                _merchantHiddenPosition,
                ExitDuration)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.In);
        tween.TweenProperty(_playerHand, "modulate:a", 0f, ExitDuration);
        tween.TweenProperty(_merchantHand, "modulate:a", 0f, ExitDuration);
        return await AwaitTweenFinished(tween);
    }

    private static readonly MethodInfo? ArmRockPathGetter =
        AccessTools.PropertyGetter(typeof(CharacterModel), "ArmRockTexturePath");
    private static readonly MethodInfo? ArmPaperPathGetter =
        AccessTools.PropertyGetter(typeof(CharacterModel), "ArmPaperTexturePath");
    private static readonly MethodInfo? ArmScissorsPathGetter =
        AccessTools.PropertyGetter(typeof(CharacterModel), "ArmScissorsTexturePath");

    private void LoadTextures(Player player)
    {
        (_playerRock, _playerPaper, _playerScissors) = ResolvePlayerHandTextures(player.Character);
        _merchantRock = LoadTexture(MerchantBargainAssets.MerchantRockPath);
        _merchantPaper = LoadTexture(MerchantBargainAssets.MerchantPaperPath);
        _merchantScissors = LoadTexture(MerchantBargainAssets.MerchantScissorsPath);
    }

    private static (Texture2D Rock, Texture2D Paper, Texture2D Scissors) ResolvePlayerHandTextures(CharacterModel character)
    {
        string entry = character.Id.Entry.ToLowerInvariant();
        string rockPath = (ArmRockPathGetter?.Invoke(character, null) as string)
            ?? $"res://images/ui/hands/multiplayer_hand_{entry}_rock.png";
        string paperPath = (ArmPaperPathGetter?.Invoke(character, null) as string)
            ?? $"res://images/ui/hands/multiplayer_hand_{entry}_paper.png";
        string scissorsPath = (ArmScissorsPathGetter?.Invoke(character, null) as string)
            ?? $"res://images/ui/hands/multiplayer_hand_{entry}_scissors.png";

        if (ResourceLoader.Exists(rockPath) &&
            ResourceLoader.Exists(paperPath) &&
            ResourceLoader.Exists(scissorsPath))
        {
            Texture2D? rock = LoadOrGetCachedHandTexture(rockPath, () => character.ArmRockTexture);
            Texture2D? paper = LoadOrGetCachedHandTexture(paperPath, () => character.ArmPaperTexture);
            Texture2D? scissors = LoadOrGetCachedHandTexture(scissorsPath, () => character.ArmScissorsTexture);
            if (rock is not null && paper is not null && scissors is not null)
            {
                return (rock, paper, scissors);
            }
        }

        CharacterModel fallback = ModelDb.Character<Ironclad>();
        const string fallbackRockPath = "res://images/ui/hands/multiplayer_hand_ironclad_rock.png";
        const string fallbackPaperPath = "res://images/ui/hands/multiplayer_hand_ironclad_paper.png";
        const string fallbackScissorsPath = "res://images/ui/hands/multiplayer_hand_ironclad_scissors.png";
        return (
            LoadOrGetCachedHandTexture(fallbackRockPath, () => fallback.ArmRockTexture) ?? LoadTexture(fallbackRockPath),
            LoadOrGetCachedHandTexture(fallbackPaperPath, () => fallback.ArmPaperTexture) ?? LoadTexture(fallbackPaperPath),
            LoadOrGetCachedHandTexture(fallbackScissorsPath, () => fallback.ArmScissorsTexture) ?? LoadTexture(fallbackScissorsPath));
    }

    private static Texture2D? LoadOrGetCachedHandTexture(string path, Func<Texture2D> cachedGetter)
    {
        if (PreloadManager.Cache.ContainsKey(path))
        {
            return cachedGetter();
        }
        return ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse);
    }

    private void BuildVisuals(Vector2 viewportSize)
    {
        MerchantBargainHandLayout layout = MerchantBargainAssets.CalculateLayout(viewportSize);
        _merchantRestPosition = layout.MerchantRestPosition;
        _playerRestPosition = layout.PlayerRestPosition;
        _merchantHiddenPosition = layout.MerchantHiddenPosition;
        _playerHiddenPosition = layout.PlayerHiddenPosition;

        _merchantHand = CreateHand(_merchantRock, layout.HandSize);
        _merchantHand.Name = "MerchantHand";
        _merchantHand.Position = _merchantHiddenPosition;
        _merchantHand.Rotation = Mathf.Pi;
        AddChild(_merchantHand);

        _playerHand = CreateHand(_playerRock, layout.HandSize);
        _playerHand.Name = "PlayerHand";
        _playerHand.Position = _playerHiddenPosition;
        AddChild(_playerHand);
    }

    private Tween AnimateThrow(
        TextureRect hand,
        float restingRotation,
        float direction,
        Texture2D finalTexture,
        bool playAudio)
    {
        hand.Rotation = restingRotation;
        float windUpDuration = 0.666f * FightDuration / 3f;
        float returnDuration = 0.333f * FightDuration / 3f;
        float throwAngle = Mathf.Pi / 10f;
        Tween tween = CreateTween();
        for (int i = 0; i < 3; i++)
        {
            tween.TweenProperty(
                    hand,
                    "rotation",
                    restingRotation + direction * throwAngle,
                    windUpDuration)
                .SetTrans(Tween.TransitionType.Linear)
                .SetEase(Tween.EaseType.In);
            if (playAudio)
            {
                tween.TweenCallback(Callable.From(() => ThingsSfx.PlayUi(ThingsSfx.RpsPump, 4.5f)));
            }
            tween.TweenProperty(hand, "rotation", restingRotation, returnDuration)
                .SetTrans(Tween.TransitionType.Expo)
                .SetEase(Tween.EaseType.In);
        }
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(hand))
                hand.Texture = finalTexture;
            if (playAudio)
                ThingsSfx.PlayUi(ThingsSfx.RpsReveal, 5.5f);
        }));
        return tween;
    }

    private Texture2D GetPlayerTexture(RelicPickingFightMove move)
    {
        return move switch
        {
            RelicPickingFightMove.Rock => _playerRock,
            RelicPickingFightMove.Paper => _playerPaper,
            RelicPickingFightMove.Scissors => _playerScissors,
            _ => throw new ArgumentOutOfRangeException(nameof(move), move, null)
        };
    }

    private Texture2D GetMerchantTexture(RelicPickingFightMove move)
    {
        return move switch
        {
            RelicPickingFightMove.Rock => _merchantRock,
            RelicPickingFightMove.Paper => _merchantPaper,
            RelicPickingFightMove.Scissors => _merchantScissors,
            _ => throw new ArgumentOutOfRangeException(nameof(move), move, null)
        };
    }

    private static TextureRect CreateHand(Texture2D texture, Vector2 size)
    {
        return new TextureRect
        {
            Texture = texture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None,
            Size = size,
            PivotOffset = size * 0.5f
        };
    }

    private static Texture2D LoadTexture(string path)
    {
        return ResourceLoader.Load<Texture2D>(path, null, ResourceLoader.CacheMode.Reuse)
            ?? throw new InvalidOperationException($"Merchant bargain texture was not found: {path}");
    }
}
