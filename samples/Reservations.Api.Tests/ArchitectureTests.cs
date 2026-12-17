namespace Reservations.Api.Tests;

public class ArchitectureTests
{
    [Fact]
    public void ApiShipsExactlyOneOverlapRule()
    {
        var rules = typeof(IOverlapRule).Assembly.GetTypes()
            .Where(type => type.IsClass && type.IsAssignableTo(typeof(IOverlapRule)));

        Assert.Equal(typeof(HalfOpenIntervalOverlapRule), Assert.Single(rules));
    }
}
