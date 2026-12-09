using System;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using STS2_Things.Visuals;

namespace STS2_Things.Config;

/// <summary>
/// Unified client-local performance profile for Act 3 ("Journey" / 征程) heavy visual pipelines.
/// <para>
/// Combines the user's local-only <see cref="ThingsModConfig.FeatureLowPerfModeEnabled"/> toggle
/// with automatic mobile/tile-GPU detection (Android/iOS, including STS2Mobile hosts whose .NET runtime
/// reports Linux, plus Adreno/Mali/PowerVR/Xclipse/Immortalis adapters). Desktop <c>gl_compatibility</c>
/// previews stay on standard fidelity unless explicitly overridden via <see cref="ForceLowPerfForProbe"/>
/// or <see cref="NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe"/>.
/// </para>
/// <para>
/// Strictly visual/client-local: never synced in multiplayer and never alters RNG, combat state, or checksums.
/// </para>
/// </summary>
public static class ThingsPerfProfile
{
    private static readonly StringName MetaBaseParticleAmount = "things_base_particle_amount";
    private static readonly StringName MetaBaseShaderPath = "things_base_shader_path";

    private static bool? _detectedMobileHardware;
    private static bool? _detectedMobileOs;
    private static bool _isHeadlessOs;
    private static bool _adapterChecked;
    private static bool _lastNotifiedLowPerf;
    private static bool _hookedConfig;
    private static bool? _forceLowPerfForProbe;

    /// <summary>
    /// Fires on local toggle or probe override changes whenever <see cref="IsLowPerfEnabled"/> flips,
    /// allowing active Act 3 backgrounds, rest sites, and card overlays to switch live mid-run.
    /// </summary>
    public static event Action? Changed;

    /// <summary>
    /// Probe-only override allowing desktop regressions &amp; side-by-side render comparisons to force
    /// low-performance (<see langword="true"/>) or standard (<see langword="false"/>) fidelity cleanly.
    /// </summary>
    public static bool? ForceLowPerfForProbe
    {
        get => _forceLowPerfForProbe;
        set
        {
            if (_forceLowPerfForProbe == value)
                return;
            _forceLowPerfForProbe = value;
            NotifyIfEffectiveStateChanged();
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> on real mobile platforms (Android/iOS) or known mobile tile-based
    /// GPU adapters (Adreno/Mali/PowerVR/Xclipse/Immortalis). Never triggers on desktop NVIDIA/AMD/Intel
    /// GPUs even under <c>--rendering-method gl_compatibility</c>.
    /// </summary>
    public static bool IsMobileHardware()
    {
        if (_detectedMobileHardware.HasValue)
            return _detectedMobileHardware.Value;
        if (_adapterChecked)
            return false;

        if (!_detectedMobileOs.HasValue)
        {
            bool isMobileOs = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
            bool isHeadless = false;
            try
            {
                if (OS.HasFeature("android") || OS.HasFeature("ios") || OS.HasFeature("mobile"))
                    isMobileOs = true;
                if (OS.HasFeature("headless"))
                    isHeadless = true;
                string osName = OS.GetName() ?? string.Empty;
                if (string.Equals(osName, "Android", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(osName, "iOS", StringComparison.OrdinalIgnoreCase))
                {
                    isMobileOs = true;
                }
                string displayName = DisplayServer.GetName() ?? string.Empty;
                if (string.Equals(displayName, "headless", StringComparison.OrdinalIgnoreCase))
                    isHeadless = true;

                _detectedMobileOs = isMobileOs;
                _isHeadlessOs = isHeadless;
            }
            catch (Exception ex)
            {
                Log.Debug($"[ThingsPerfProfile] OS singleton unavailable during mobile detection: {ex.Message}");
            }

            if (isMobileOs)
            {
                _detectedMobileHardware = true;
                _adapterChecked = true;
                return true;
            }
        }
        else if (_detectedMobileOs.Value)
        {
            _detectedMobileHardware = true;
            _adapterChecked = true;
            return true;
        }

        string adapter = TryGetVideoAdapterName(out bool adapterQuerySucceeded);
        if (adapter.Length > 0)
        {
            bool isMobileGpu =
                adapter.Contains("Adreno", StringComparison.OrdinalIgnoreCase) ||
                adapter.Contains("Mali", StringComparison.OrdinalIgnoreCase) ||
                adapter.Contains("PowerVR", StringComparison.OrdinalIgnoreCase) ||
                adapter.Contains("Xclipse", StringComparison.OrdinalIgnoreCase) ||
                adapter.Contains("Immortalis", StringComparison.OrdinalIgnoreCase);
            _detectedMobileHardware = isMobileGpu;
            _adapterChecked = true;
            return isMobileGpu;
        }

        if (_isHeadlessOs || (adapterQuerySucceeded && Engine.GetProcessFrames() > 0))
        {
            _detectedMobileHardware = false;
            _adapterChecked = true;
        }

        return false;
    }

    public static string TryGetVideoAdapterName() => TryGetVideoAdapterName(out _);

    private static string TryGetVideoAdapterName(out bool querySucceeded)
    {
        try
        {
            string adapter = RenderingServer.GetVideoAdapterName() ?? string.Empty;
            querySucceeded = true;
            return adapter;
        }
        catch (Exception ex)
        {
            Log.Debug($"[ThingsPerfProfile] RenderingServer adapter query skipped: {ex.Message}");
            querySucceeded = false;
            return string.Empty;
        }
    }

    /// <summary>
    /// Effective low-performance state for Act 3 shaders, render-target resolution, lazy mounting/preloading,
    /// and ambient particle density.
    /// </summary>
    public static bool IsLowPerfEnabled
    {
        get
        {
            EnsureConfigHooked();
            if (_forceLowPerfForProbe.HasValue)
                return _forceLowPerfForProbe.Value;
            if (NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe)
                return true;
            return ThingsModConfig.IsLowPerfModeEnabled || IsMobileHardware();
        }
    }

    /// <summary>Computes a scaled particle count for the active performance tier without going below <paramref name="minAmount"/>.</summary>
    public static int ScaleParticleAmount(int baseAmount, float lowPerfRatio = 0.45f, int minAmount = 4)
    {
        if (baseAmount <= 0)
            return 1;
        if (!IsLowPerfEnabled)
            return baseAmount;
        int scaled = (int)MathF.Round(baseAmount * Math.Clamp(lowPerfRatio, 0.10f, 1.0f));
        return Math.Clamp(scaled, Math.Min(minAmount, baseAmount), baseAmount);
    }

    /// <summary>
    /// Idempotently scales a <see cref="CpuParticles2D"/> emitter's <c>Amount</c> while caching its
    /// original authored amount in metadata so toggling low-perf mode on/off mid-run restores exact fidelity.
    /// </summary>
    public static void ApplyParticleScale(CpuParticles2D? emitter, float lowPerfRatio = 0.45f, int minAmount = 4)
    {
        if (emitter == null || !GodotObject.IsInstanceValid(emitter) || emitter.IsQueuedForDeletion())
            return;

        int baseAmount;
        if (emitter.HasMeta(MetaBaseParticleAmount))
        {
            baseAmount = emitter.GetMeta(MetaBaseParticleAmount).AsInt32();
        }
        else
        {
            baseAmount = Math.Max(1, emitter.Amount);
            emitter.SetMeta(MetaBaseParticleAmount, baseAmount);
        }

        int target = ScaleParticleAmount(baseAmount, lowPerfRatio, minAmount);
        if (emitter.Amount != target)
            emitter.Amount = target;
    }

    /// <summary>
    /// Idempotently scales a <see cref="GpuParticles2D"/> emitter's <c>Amount</c> while caching its
    /// original authored amount in metadata so toggling low-perf mode on/off mid-run restores exact fidelity.
    /// </summary>
    public static void ApplyParticleScale(GpuParticles2D? emitter, float lowPerfRatio = 0.40f, int minAmount = 4)
    {
        if (emitter == null || !GodotObject.IsInstanceValid(emitter) || emitter.IsQueuedForDeletion())
            return;

        int baseAmount;
        if (emitter.HasMeta(MetaBaseParticleAmount))
        {
            baseAmount = emitter.GetMeta(MetaBaseParticleAmount).AsInt32();
        }
        else
        {
            baseAmount = Math.Max(1, emitter.Amount);
            emitter.SetMeta(MetaBaseParticleAmount, baseAmount);
        }

        int target = ScaleParticleAmount(baseAmount, lowPerfRatio, minAmount);
        if (emitter.Amount != target)
            emitter.Amount = target;
    }

    /// <summary>Recursively applies <see cref="ApplyParticleScale(CpuParticles2D?, float, int)"/> under <paramref name="root"/>.</summary>
    public static void ApplyParticleScaleRecursive(Node? root, float lowPerfRatio = 0.45f, int minAmount = 4)
    {
        if (root == null || !GodotObject.IsInstanceValid(root) || root.IsQueuedForDeletion())
            return;

        if (root is CpuParticles2D cpu)
            ApplyParticleScale(cpu, lowPerfRatio, minAmount);
        else if (root is GpuParticles2D gpu)
            ApplyParticleScale(gpu, lowPerfRatio, minAmount);

        int count = root.GetChildCount();
        for (int i = 0; i < count; i++)
            ApplyParticleScaleRecursive(root.GetChild(i), lowPerfRatio, minAmount);
    }

    /// <summary>
    /// Swaps a <see cref="ShaderMaterial"/> between <paramref name="standardShaderPath"/> and
    /// <paramref name="lowPerfShaderPath"/> based on <see cref="IsLowPerfEnabled"/>, returning
    /// <see langword="true"/> only when the shader reference actually changed.
    /// </summary>
    public static bool SyncMaterialShaderVariant(
        ShaderMaterial? mat,
        string standardShaderPath,
        string lowPerfShaderPath)
    {
        if (mat == null || !GodotObject.IsInstanceValid(mat))
            return false;

        Shader? current = mat.Shader;
        string? currentPath = current != null && GodotObject.IsInstanceValid(current) ? current.ResourcePath : null;
        if (string.IsNullOrEmpty(currentPath))
            return false;

        if (!string.Equals(currentPath, standardShaderPath, StringComparison.Ordinal) &&
            !string.Equals(currentPath, lowPerfShaderPath, StringComparison.Ordinal))
        {
            return false;
        }

        if (!mat.HasMeta(MetaBaseShaderPath))
            mat.SetMeta(MetaBaseShaderPath, standardShaderPath);

        string desiredPath = IsLowPerfEnabled ? lowPerfShaderPath : standardShaderPath;
        if (string.Equals(currentPath, desiredPath, StringComparison.Ordinal))
            return false;

        if (!ResourceLoader.Exists(desiredPath))
            return false;

        Shader? next = ResourceLoader.Load<Shader>(desiredPath);
        if (next == null || !GodotObject.IsInstanceValid(next))
            return false;

        mat.Shader = next;
        return true;
    }

    internal static void NotifyIfEffectiveStateChanged()
    {
        bool current = _forceLowPerfForProbe
            ?? (NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe
                || ThingsModConfig.IsLowPerfModeEnabled
                || IsMobileHardware());
        if (current == _lastNotifiedLowPerf && _hookedConfig)
            return;
        _lastNotifiedLowPerf = current;
        Changed?.Invoke();
    }

    private static void EnsureConfigHooked()
    {
        if (_hookedConfig)
            return;
        _hookedConfig = true;
        _lastNotifiedLowPerf = _forceLowPerfForProbe
            ?? (NJourneyCorridorBackground.ForceLightweightImaginationShadersForProbe
                || ThingsModConfig.IsLowPerfModeEnabled
                || IsMobileHardware());
        ThingsModConfig.Changed += NotifyIfEffectiveStateChanged;
    }
}
