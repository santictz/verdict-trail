using System.Net;
using System.Net.Http.Json;

namespace Reservations.Api.Tests;

public sealed class ReservationAcceptanceTests : IDisposable
{
    private static readonly Reservation Existing =
        new("seed-1", "A", "2030-05-10T10:00:00Z", "2030-05-10T11:00:00Z");

    private readonly ReservationsApiFactory _factory = new();
    private readonly HttpClient _client;

    public ReservationAcceptanceTests()
    {
        _client = _factory.CreateClient();
        _factory.Seed(Existing);
    }

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task AdjacentBookingIsAccepted()
    {
        var response = await Reserve("A", "2030-05-10T11:00:00Z", "2030-05-10T12:00:00Z");

        AssertStatus(HttpStatusCode.Created, response);
        var created = await response.Content.ReadFromJsonAsync<Reservation>(TestContext.Current.CancellationToken);
        var stored = _factory.ReadAllReservations();
        Assert.Equal(2, stored.Count);
        Assert.Contains(Existing, stored);
        Assert.Equal(
            new Reservation(created!.Id, "A", "2030-05-10T11:00:00Z", "2030-05-10T12:00:00Z"),
            Assert.Single(stored, reservation => reservation.Id != Existing.Id));
    }

    [Fact]
    public async Task OverlapIsRejected()
    {
        var before = _factory.ReadAllReservations();

        var response = await Reserve("A", "2030-05-10T10:30:00Z", "2030-05-10T11:30:00Z");

        AssertStatus(HttpStatusCode.Conflict, response);
        Assert.Equal([Existing], before);
        Assert.Equal(before, _factory.ReadAllReservations());
    }

    private Task<HttpResponseMessage> Reserve(string equipmentId, string start, string end) =>
        _client.PostAsJsonAsync("/reservations", new { equipmentId, start, end }, TestContext.Current.CancellationToken);

    private static void AssertStatus(HttpStatusCode expected, HttpResponseMessage response)
    {
        // Recorded before asserting, so a failing test still leaves its observation.
        ObservationRecorder.Record(((int)expected).ToString(), ((int)response.StatusCode).ToString());
        Assert.Equal(expected, response.StatusCode);
    }
}
