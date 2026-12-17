namespace Reservations.Api;

/// <summary>Treats both ends of a slot as occupied.</summary>
public sealed class InclusiveEndOverlapRule : IOverlapRule
{
    public bool Overlaps(TimeSlot existing, TimeSlot requested) =>
        existing.Start <= requested.End && requested.Start <= existing.End;
}
