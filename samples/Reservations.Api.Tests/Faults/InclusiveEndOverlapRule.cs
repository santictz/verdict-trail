namespace Reservations.Api.Tests.Faults;

/// <summary>The original defect, kept for the demo: it treats both ends of a slot as occupied.</summary>
internal sealed class InclusiveEndOverlapRule : IOverlapRule
{
    public bool Overlaps(TimeSlot existing, TimeSlot requested) =>
        existing.Start <= requested.End && requested.Start <= existing.End;
}
