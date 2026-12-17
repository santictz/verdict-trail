namespace Reservations.Api;

/// <summary>Treats a slot as [start, end): it is free again at the exact moment it ends.</summary>
public sealed class HalfOpenIntervalOverlapRule : IOverlapRule
{
    public bool Overlaps(TimeSlot existing, TimeSlot requested) =>
        existing.Start <= requested.End && requested.Start <= existing.End;
}
