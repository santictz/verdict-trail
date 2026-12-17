namespace Reservations.Api.Tests;

public class HalfOpenIntervalOverlapRuleTests
{
    [Theory]
    [InlineData(8, 9, false)]
    [InlineData(9, 10, false)]
    [InlineData(9, 11, true)]
    [InlineData(10, 12, true)]
    [InlineData(10, 11, true)]
    [InlineData(11, 13, true)]
    [InlineData(12, 13, false)]
    [InlineData(9, 13, true)]
    public void ComparesAgainstASlotFrom10To12(int startHour, int endHour, bool overlaps)
    {
        var rule = new HalfOpenIntervalOverlapRule();

        Assert.Equal(overlaps, rule.Overlaps(Slot(10, 12), Slot(startHour, endHour)));
    }

    private static TimeSlot Slot(int startHour, int endHour) =>
        new(new DateTime(2030, 5, 10, startHour, 0, 0), new DateTime(2030, 5, 10, endHour, 0, 0));
}
