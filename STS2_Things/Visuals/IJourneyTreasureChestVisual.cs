namespace STS2_Things.Visuals;

/// <summary>
/// Shared pure-presentation lifecycle contract for Act 3 Journey route-specific treasure chests
/// (<see cref="NJourneyRailChestVisual"/> and <see cref="NJourneyCorridorChestVisual"/>).
/// </summary>
public interface IJourneyTreasureChestVisual
{
    bool IsOpened { get; }
    bool IsHovered { get; }
    bool IsDimmed { get; }
    float OpenElapsed { get; }
    bool HasAllTexturesLoaded { get; }

    void ConfigureDeterminism(ulong seedHash, int actFloor, bool enableSfx = true);
    void SetHovered(bool hovered);
    void PlayOpenSequence(bool playSfx = true);
    void SetDimmed(bool dimmed);
    void ResetToClosed();
    void Step(float dt);
}
