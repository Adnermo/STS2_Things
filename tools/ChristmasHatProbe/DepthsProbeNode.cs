using System.Reflection;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Combat;

public partial class DepthsProbeNode
{
    internal static void InitModelDbBridge() => InitializeModelDb();

    internal static void EnsureDepBridge(string assemblyName) => EnsureRuntimeDependency(assemblyName);

    internal static Assembly? ResolveDepBridge(AssemblyLoadContext context, AssemblyName assemblyName) =>
        ResolveRuntimeDependency(context, assemblyName);

    internal static void ActivateCombatBridge(CombatState state) => ActivateSyntheticCombat(state);

    internal static void DeactivateCombatBridge() => DeactivateSyntheticCombat();
}
