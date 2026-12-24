using System.Net;
using System.Net.Http.Json;

namespace Reservations.Api.Tests;

public sealed class ReservationAcceptanceTests : IDisposable
{
    private static readonly StoredReservation Existing =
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
        var created = await response.Content.ReadFromJsonAsync<StoredReservation>(TestContext.Current.CancellationToken);
        var stored = _factory.ReadAllReservations();
        Assert.Equal(2, stored.Count);
        Assert.Contains(Existing, stored);
        Assert.Equal(
            new StoredReservation(created!.Id, "A", "2030-05-10T11:00:00Z", "2030-05-10T12:00:00Z"),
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

    [Fact]
    public async Task OtherEquipmentIsIndependent()
    {
        var response = await Reserve("B", "2030-05-10T10:30:00Z", "2030-05-10T11:30:00Z");

        AssertStatus(HttpStatusCode.Created, response);
        var created = await response.Content.ReadFromJsonAsync<StoredReservation>(TestContext.Current.CancellationToken);
        var stored = _factory.ReadAllReservations();
        Assert.Equal(2, stored.Count);
        Assert.Contains(Existing, stored);
        Assert.Equal(
            new StoredReservation(created!.Id, "B", "2030-05-10T10:30:00Z", "2030-05-10T11:30:00Z"),
            Assert.Single(stored, reservation => reservation.EquipmentId == "B"));
    }

    [Theory]
    [InlineData("2030-05-10T11:00:00Z", "2030-05-10T11:00:00Z", Label = "end equals start")]
    [InlineData("2030-05-10T12:00:00Z", "2030-05-10T11:00:00Z", Label = "end before start")]
    public async Task InvalidIntervalIsRejected(string start, string end)
    {
        var response = await Reserve("A", start, end);

        AssertStatus(HttpStatusCode.BadRequest, response);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal([Existing], _factory.ReadAllReservations());
    }

    [Fact]
    public async Task ConcurrentBookingIsAtomic()
    {
        // Continuations run asynchronously so that releasing the gate starts both requests at once
        // instead of running one after the other on this thread.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = Enumerable.Range(0, 2).Select(_ => ReserveWhenReleased()).ToArray();
        gate.SetResult();
        var responses = await Task.WhenAll(requests);

        var statuses = responses.Select(response => (int)response.StatusCode).Order().ToArray();
        ObservationRecorder.Record("201, 409", string.Join(", ", statuses));
        Assert.Equal([201, 409], statuses);
        var created = await responses.Single(response => response.StatusCode == HttpStatusCode.Created)
            .Content.ReadFromJsonAsync<StoredReservation>(TestContext.Current.CancellationToken);
        var stored = _factory.ReadAllReservations();
        Assert.Equal(2, stored.Count);
        Assert.Contains(Existing, stored);
        Assert.Contains(
            new StoredReservation(created!.Id, "A", "2030-05-10T13:00:00Z", "2030-05-10T14:00:00Z"), stored);

        async Task<HttpResponseMessage> ReserveWhenReleased()
        {
            await gate.Task;
            return await Reserve("A", "2030-05-10T13:00:00Z", "2030-05-10T14:00:00Z");
        }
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
