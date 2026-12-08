using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;

namespace STS2_Things.Map;

[GlobalClass]
public partial class NCrossroadButton : NButton
{
    private static readonly Vector2 RegionalIconSize = new(66, 66);
    private static readonly Vector2 RegionalIconOffset = new(0f, -9f);
    private static readonly Vector2 FallbackIconSize = new(38, 42);
    private static readonly Color HoverOutlineColor = new(1f, 1f, 1f, 0.88f);
    private static readonly Color ProposalActiveOutlineColor = new(0.976f, 0.835f, 0.467f, 0.94f);
    private static readonly Color DistantIconTint = new(1f, 1f, 1f, 0.62f);

    public Func<Task>? Activate { get; set; }
    public bool IsOpenRoad { get; set; }
    public bool IsProposalActive { get; set; }
    public string RegionKey { get; set; } = CrossroadLockTheme.Overgrowth;
    public Color MapBgColor { get; set; } = new("A78A67");

    private TextureRect? _outline;
    private TextureRect? _icon;
    private bool _usesRegionalStamp;
    private bool _focused;

    public override void _Ready()
    {
        _ignoreDragThreshold = 18f;
        ConnectSignals();

        _usesRegionalStamp = CrossroadLockTheme.TryLoadRegionalLock(
            RegionKey,
            IsOpenRoad,
            out Texture2D? iconTexture,
            out Texture2D? outlineTexture);

        Vector2 iconSize = _usesRegionalStamp ? RegionalIconSize : FallbackIconSize;
        if (_usesRegionalStamp && outlineTexture != null)
        {
            _outline = new TextureRect
            {
                Texture = outlineTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Position = (Size - iconSize) / 2,
                Size = iconSize,
                PivotOffset = iconSize / 2,
                Modulate = MapBgColor,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(_outline);
        }

        _icon = new TextureRect
        {
            Texture = iconTexture,
            Material = _usesRegionalStamp ? CrossroadLockTheme.CreateMapPointMaterial(MapBgColor) : null,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = (Size - iconSize) / 2,
            Size = iconSize,
            PivotOffset = iconSize / 2,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_icon);
        CenterIcon();
        RefreshVisualState();
    }

    public void CenterIcon()
    {
        Vector2 offset = _usesRegionalStamp ? RegionalIconOffset : Vector2.Zero;
        if (_outline != null) _outline.Position = (Size - _outline.Size) / 2 + offset;
        if (_icon != null) _icon.Position = (Size - _icon.Size) / 2 + offset;
    }

    public void RefreshVisualState()
    {
        if (_usesRegionalStamp)
        {
            Vector2 scale = _focused ? new Vector2(1.18f, 1.18f) : Vector2.One;
            if (_outline != null)
            {
                _outline.Modulate = _focused
                    ? HoverOutlineColor
                    : (IsProposalActive ? ProposalActiveOutlineColor : MapBgColor);
                _outline.Scale = scale;
            }
            if (_icon != null)
            {
                bool vivid = _focused || IsEnabled || IsOpenRoad || IsProposalActive;
                _icon.SelfModulate = vivid ? Colors.White : DistantIconTint;
                _icon.Scale = scale;
            }
        }
        else if (_icon != null)
        {
            _icon.Modulate = _focused ? new Color(1.2f, 1.2f, 1.1f) : Colors.White;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        // Regional dry-brush map stamps use their native MapBgColor `_outline` knockout mask
        // (matching NNormalMapPoint) instead of a dark circular medallion behind the icon.
        if (_usesRegionalStamp) return;
        DrawCircle(Size / 2, 23, new Color(0.12f, 0.10f, 0.08f, 0.32f), true, -1, true);
        if (_focused || IsProposalActive) DrawArc(Size / 2, 26, 0, Mathf.Tau, 40, new Color("e8c878"), 2f, true);
    }

    protected override void OnRelease()
    {
        if (IsEnabled && Activate != null) TaskHelper.RunSafely(Activate());
    }

    protected override void OnFocus()
    {
        base.OnFocus();
        _focused = true;
        RefreshVisualState();
    }

    protected override void OnUnfocus()
    {
        _focused = false;
        RefreshVisualState();
    }
}
