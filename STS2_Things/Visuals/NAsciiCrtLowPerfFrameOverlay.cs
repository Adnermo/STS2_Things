using System;
using System.Collections.Generic;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using STS2_Things.Hooks;

namespace STS2_Things.Visuals;

/// <summary>
/// Zero-backbuffer-copy CRT monitor frame overlay for 想象之兽's Ascii Form (纯字符形态) in Low-Perf Mode.
/// <para>
/// Plain <see cref="Control"/> hosting a full-rect alpha-blended <see cref="ColorRect"/> backed by
/// <see cref="ShaderPath"/> — never inherits <see cref="BackBufferCopy"/>, never uses <c>CanvasLayer</c>,
/// and never reads <c>hint_screen_texture</c>. Preserves the obsidian rounded bezel, cyan/gold chamfer rim,
/// top-left glass reflection arc, soft peripheral vignette, subtle horizontal scanlines, gentle rolling
/// refresh band, and reactive radial cyan/magenta degauss shockwave ring while keeping the battlefield
/// center crisp and readable.
/// </para>
/// <para>
/// Because <c>TopLevel = true</c> attaches the node directly to the root viewport canvas in Godot's
/// <c>RenderingServer</c>, keeping <c>ZAsRelative = true</c> with <c>ZIndex = -2</c> in live/layered combat
/// places it strictly above <c>SceneContainer</c> (<c>-10</c>) and <c>CombatVfxContainer</c> (<c>-9</c>) and
/// strictly below <c>NCombatUi</c> (<c>0</c>), matching <see cref="NAsciiCrtScreenOverlay"/> layer ownership.
/// </para>
/// </summary>
public sealed partial class NAsciiCrtLowPerfFrameOverlay : Control
{
    public const string NodeName = "AsciiCrtLowPerfFrameOverlay";
    public const string ShaderPath = "res://shaders/vfx/ascii_crt_frame_lowperf.gdshader";

    private static readonly StringName ParamCrtIntensity = "crt_intensity";
    private static readonly StringName ParamTimeSec = "time_sec";
    private static readonly StringName ParamDegaussProgress = "degauss_progress";
    private static readonly StringName ParamDegaussStrength = "degauss_strength";

    private static readonly List<NAsciiCrtLowPerfFrameOverlay> ActiveInstances = new();
    private static Shader? _cachedShader;

    private ColorRect? _rect;
    private ShaderMaterial? _material;
    private Viewport? _connectedViewport;
    private Vector2 _lastViewportSize = Vector2.Zero;
    private ulong _lastLayoutSyncFrame = ulong.MaxValue;
    private float? _deterministicTimeSec;
    private bool _degaussActive;
    private float _degaussElapsed;
    private float _degaussDurationSec = 0.42f;
    private float _degaussProgress;
    private float _degaussStrength;
    private bool _initialized;
    private bool _wasVisible;
    private float _lastAppliedIntensity = -1f;
    private float _lastAppliedTime = float.NaN;
    private float _lastAppliedDegaussProgress = -1f;
    private float _lastAppliedDegaussStrength = -1f;

    public float Intensity { get; private set; }

    public NAsciiCrtLowPerfFrameOverlay()
    {
        Name = NodeName;
        TopLevel = true;
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Inherit;
        ZAsRelative = true;
        ZIndex = -2;
        Visible = false;
        SetProcess(false);
    }

    public static void TriggerActiveDegauss(float strength = 1.0f, float durationSec = 0.42f)
    {
        for (int i = ActiveInstances.Count - 1; i >= 0; i--)
        {
            NAsciiCrtLowPerfFrameOverlay instance = ActiveInstances[i];
            if (instance == null || !GodotObject.IsInstanceValid(instance) || instance.IsQueuedForDeletion())
            {
                ActiveInstances.RemoveAt(i);
                continue;
            }

            if (instance.Visible && instance.Intensity > 0.05f)
            {
                instance.TriggerDegauss(strength, durationSec);
            }
        }
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        if (!ActiveInstances.Contains(this))
        {
            ActiveInstances.Add(this);
        }
        Viewport? vp = GetViewport();
        if (vp != _connectedViewport)
        {
            if (_connectedViewport != null && GodotObject.IsInstanceValid(_connectedViewport))
                _connectedViewport.SizeChanged -= OnViewportSizeChanged;
            _connectedViewport = vp;
            if (_connectedViewport != null && GodotObject.IsInstanceValid(_connectedViewport))
                _connectedViewport.SizeChanged += OnViewportSizeChanged;
        }
    }

    public override void _Ready()
    {
        EnsureInitialized();
        if (Visible || _wasVisible || Intensity > 0.001f)
        {
            SyncViewportLayout(force: true);
        }
        ApplyUniforms();
        SyncProcessState();
    }

    public override void _ExitTree()
    {
        ActiveInstances.Remove(this);
        if (_connectedViewport != null && GodotObject.IsInstanceValid(_connectedViewport))
            _connectedViewport.SizeChanged -= OnViewportSizeChanged;
        _connectedViewport = null;
        Intensity = 0f;
        _degaussActive = false;
        _degaussElapsed = 0f;
        _degaussProgress = 0f;
        _degaussStrength = 0f;
        _wasVisible = false;
        _lastViewportSize = Vector2.Zero;
        _lastLayoutSyncFrame = ulong.MaxValue;
        _lastAppliedIntensity = -1f;
        _lastAppliedTime = float.NaN;
        _lastAppliedDegaussProgress = -1f;
        _lastAppliedDegaussStrength = -1f;
        if (Visible)
            Visible = false;
        if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible)
            _rect.Visible = false;
        if (_material != null && GodotObject.IsInstanceValid(_material))
        {
            _material.SetShaderParameter(ParamCrtIntensity, 0f);
            _material.SetShaderParameter(ParamDegaussProgress, 0f);
            _material.SetShaderParameter(ParamDegaussStrength, 0f);
        }
        SetProcess(false);
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _deterministicTimeSec.HasValue || !_degaussActive)
        {
            SyncProcessState();
            return;
        }

        SyncViewportLayout(force: false);

        float dt = (float)delta;
        _degaussElapsed += dt;
        float p = _degaussDurationSec > 0.001f
            ? Math.Clamp(_degaussElapsed / _degaussDurationSec, 0f, 1f)
            : 1f;
        if (p >= 1f)
        {
            _degaussActive = false;
            _degaussElapsed = 0f;
            _degaussProgress = 0f;
            _degaussStrength = 0f;
        }
        else
        {
            _degaussProgress = p;
        }

        ApplyDegaussUniforms();

        if (!_degaussActive)
        {
            SyncProcessState();
        }
    }

    public void SetIntensity(float intensity)
    {
        float clamped = Math.Clamp(intensity, 0f, 1f);
        if (!_wasVisible && !Visible && clamped <= 0.001f && !_degaussActive)
        {
            Intensity = 0f;
            return;
        }

        if (_initialized &&
            _wasVisible &&
            Visible &&
            clamped > 0.001f &&
            MathF.Abs(clamped - Intensity) <= 1e-4f &&
            _lastViewportSize != Vector2.Zero)
        {
            ulong frame = Engine.GetProcessFrames();
            if (frame >= _lastLayoutSyncFrame && (frame - _lastLayoutSyncFrame) < 30UL)
                return;
        }

        EnsureInitialized();

        Intensity = clamped;
        bool hasShader = _cachedShader != null && GodotObject.IsInstanceValid(_cachedShader);
        bool active = hasShader && Intensity > 0.001f;
        bool wasVisible = _wasVisible;
        _wasVisible = active;

        if (active)
        {
            SyncViewportLayout(force: !wasVisible);
        }
        else if (_degaussActive)
        {
            _degaussActive = false;
            _degaussElapsed = 0f;
            _degaussProgress = 0f;
            _degaussStrength = 0f;
        }
        if (Visible != active)
            Visible = active;
        if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible != active)
            _rect.Visible = active;

        SyncProcessState();

        if (!active && !wasVisible)
            return;

        ApplyUniforms();
    }

    public void SetDeterministicTime(float? seconds)
    {
        if (_deterministicTimeSec == seconds)
            return;

        _deterministicTimeSec = seconds;
        SyncProcessState();
        if (!Visible && !_wasVisible)
            return;

        float targetTime = _deterministicTimeSec ?? -1.0f;
        if (_material != null && GodotObject.IsInstanceValid(_material) &&
            (float.IsNaN(_lastAppliedTime) || MathF.Abs(_lastAppliedTime - targetTime) > 1e-4f))
        {
            _lastAppliedTime = targetTime;
            _material.SetShaderParameter(ParamTimeSec, targetTime);
        }
    }

    public void TriggerDegauss(float strength = 1.0f, float durationSec = 0.42f)
    {
        float clampedStrength = Math.Clamp(strength, 0f, 1f);
        if (clampedStrength <= 0.001f)
            return;

        EnsureInitialized();
        _degaussStrength = _degaussActive ? MathF.Max(_degaussStrength, clampedStrength) : clampedStrength;
        _degaussDurationSec = Math.Clamp(durationSec, 0.05f, 3.0f);
        _degaussElapsed = 0f;
        _degaussProgress = 0f;
        _degaussActive = true;
        ApplyDegaussUniforms();
        SyncProcessState();
    }

    private void SyncProcessState()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        bool shouldProcess = Visible && !_deterministicTimeSec.HasValue && _degaussActive;
        if (IsProcessing() != shouldProcess)
            SetProcess(shouldProcess);
    }

    private void OnViewportSizeChanged()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        if (Visible || _wasVisible || Intensity > 0.001f)
            SyncViewportLayout(force: true);
    }

    private void SyncViewportLayout(bool force = false)
    {
        if (!IsInsideTree())
            return;

        ulong frame = Engine.GetProcessFrames();
        if (!force &&
            _lastViewportSize != Vector2.Zero &&
            frame >= _lastLayoutSyncFrame &&
            (frame - _lastLayoutSyncFrame) < 30UL)
        {
            return;
        }
        _lastLayoutSyncFrame = frame;

        NCombatRoom? room = NCombatRoom.Instance;
        bool hasLiveUi = room != null && GodotObject.IsInstanceValid(room) &&
            room.Ui != null && GodotObject.IsInstanceValid(room.Ui);
        bool inLayeredCombat =
            hasLiveUi ||
            (NGame.Instance != null && GodotObject.IsInstanceValid(NGame.Instance)) ||
            (GetParent() is CanvasItem parentCanvas && BossStateDisplayLayerPatch.ComputeEffectiveZIndex(parentCanvas) <= -5);
        int desiredZ = inLayeredCombat ? -2 : 20;
        if (ZIndex != desiredZ)
            ZIndex = desiredZ;

        Vector2 vpSize = GetViewportRect().Size;
        if (vpSize.X < 64f || vpSize.Y < 64f)
            return;

        if (_lastViewportSize != vpSize || force)
        {
            if (Position != Vector2.Zero)
                Position = Vector2.Zero;
            if (Scale != Vector2.One)
                Scale = Vector2.One;
            if (Rotation != 0f)
                Rotation = 0f;

            if (_lastViewportSize != vpSize)
            {
                _lastViewportSize = vpSize;
                Size = vpSize;
                if (_rect != null && GodotObject.IsInstanceValid(_rect))
                {
                    _rect.Position = Vector2.Zero;
                    _rect.Size = vpSize;
                }
            }
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized &&
            _rect != null && GodotObject.IsInstanceValid(_rect) &&
            _material != null && GodotObject.IsInstanceValid(_material))
        {
            return;
        }

        if (_cachedShader == null || !GodotObject.IsInstanceValid(_cachedShader))
        {
            _cachedShader = ResourceLoader.Exists(ShaderPath) ? GD.Load<Shader>(ShaderPath) : null;
        }

        // Guard against null-shader whiteout: never expose an unshaded opaque white ColorRect.
        if (_cachedShader == null || !GodotObject.IsInstanceValid(_cachedShader))
        {
            if (Visible)
                Visible = false;
            if (_rect != null && GodotObject.IsInstanceValid(_rect) && _rect.Visible)
                _rect.Visible = false;
            SetProcess(false);
            return;
        }

        _material = new ShaderMaterial
        {
            Shader = _cachedShader,
            ResourceLocalToScene = true,
        };

        _rect = GetNodeOrNull<ColorRect>("AsciiCrtLowPerfFrameRect");
        if (_rect == null || !GodotObject.IsInstanceValid(_rect))
        {
            _rect = new ColorRect
            {
                Name = "AsciiCrtLowPerfFrameRect",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                ProcessMode = ProcessModeEnum.Inherit,
                Visible = false,
            };
            _rect.SetAnchorsPreset(LayoutPreset.TopLeft);
            AddChild(_rect);
        }

        _rect.Material = _material;
        _rect.MouseFilter = MouseFilterEnum.Ignore;
        _rect.ProcessMode = ProcessModeEnum.Inherit;
        _lastViewportSize = Vector2.Zero;
        _lastLayoutSyncFrame = ulong.MaxValue;
        _lastAppliedIntensity = -1f;
        _lastAppliedTime = float.NaN;
        _lastAppliedDegaussProgress = -1f;
        _lastAppliedDegaussStrength = -1f;
        _initialized = true;
    }

    private void ApplyUniforms()
    {
        if (_material == null || !GodotObject.IsInstanceValid(_material))
            return;

        if (MathF.Abs(_lastAppliedIntensity - Intensity) > 1e-4f)
        {
            _lastAppliedIntensity = Intensity;
            _material.SetShaderParameter(ParamCrtIntensity, Intensity);
        }

        float timeVal = _deterministicTimeSec ?? -1.0f;
        if (float.IsNaN(_lastAppliedTime) || MathF.Abs(_lastAppliedTime - timeVal) > 1e-4f)
        {
            _lastAppliedTime = timeVal;
            _material.SetShaderParameter(ParamTimeSec, timeVal);
        }

        ApplyDegaussUniforms();
    }

    private void ApplyDegaussUniforms()
    {
        if (_material == null || !GodotObject.IsInstanceValid(_material))
            return;

        if (MathF.Abs(_lastAppliedDegaussProgress - _degaussProgress) > 1e-4f)
        {
            _lastAppliedDegaussProgress = _degaussProgress;
            _material.SetShaderParameter(ParamDegaussProgress, _degaussProgress);
        }

        if (MathF.Abs(_lastAppliedDegaussStrength - _degaussStrength) > 1e-4f)
        {
            _lastAppliedDegaussStrength = _degaussStrength;
            _material.SetShaderParameter(ParamDegaussStrength, _degaussStrength);
        }
    }
}
