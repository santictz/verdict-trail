namespace Reservations.Api;

public readonly record struct TimeSlot(DateTime Start, DateTime End);

public interface IOverlapRule
{
    bool Overlaps(TimeSlot existing, TimeSlot requested);
}
