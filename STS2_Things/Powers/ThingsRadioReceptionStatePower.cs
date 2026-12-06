using MegaCrit.Sts2.Core.Entities.Powers;
using STS2_Things.Core.Models;

namespace STS2_Things.Powers;

/// <summary>Native checksum-visible state, following BowlbugSequencePower's pattern.</summary>
public sealed class ThingsRadioReceptionStatePower : ThingsPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override bool ShouldPlayVfx => false;
    protected override bool IsVisibleInternal => false;

    public void Synchronize(IEnumerable<uint> playerCodes, RadioTurnCounts counts)
    {
        // Roster order is already part of the native full state. Do not embed
        // platform IDs or localized labels: anonymous replays can remap IDs.
        uint stamp = 2166136261;
        unchecked
        {
            foreach (uint code in playerCodes)
                stamp = (stamp ^ code) * 16777619;
            foreach (int value in new[] { counts.Attacks, counts.Skills, counts.Powers, counts.LivingPlayers })
                stamp = (stamp ^ (uint)value) * 16777619;
        }
        SetAmount(1 + (int)(stamp % 999999998u), silent: true);
    }

    public void Clear() => SetAmount(1, silent: true);
}
