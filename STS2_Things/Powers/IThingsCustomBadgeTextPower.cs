namespace STS2_Things.Powers;

/// <summary>
/// Allows a power model to supply formatted badge text (e.g. <c>00:00</c>~<c>23:00</c>)
/// rendered inside <c>NPower</c>'s native amount label instead of a plain integer.
/// </summary>
public interface IThingsCustomBadgeTextPower
{
    string CustomBadgeText { get; }
}
