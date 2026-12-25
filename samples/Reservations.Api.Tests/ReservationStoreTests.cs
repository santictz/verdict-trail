using Dapper;
using Microsoft.Data.Sqlite;

namespace Reservations.Api.Tests;

public sealed class ReservationStoreTests : IDisposable
{
    private const string Day = "2030-05-10T";
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"verdict-trail-{Guid.NewGuid():N}.db");

    // Without pooling the file is released as soon as each connection closes.
    private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

    public void Dispose() => File.Delete(_databasePath);

    // The rule decides what overlaps, also when two slots only touch. The rest of the history is not read.
    [Fact]
    public void TheRuleSeesOnlyTheSlotsThatTouchTheRequestedOne()
    {
        var rule = new RecordingRule();
        var store = new ReservationStore(ConnectionString, rule);
        store.EnsureSchema();
        string[] near = ["09:00:00-10:00:00", "09:00:00-13:00:00", "09:30:00-10:30:00", "10:30:00-11:30:00", "11:30:00-12:30:00", "12:00:00-13:00:00"];
        string[] far = ["08:00:00-09:59:59", "12:00:01-13:00:00", "00:00:00-01:00:00", "22:00:00-23:00:00"];
        foreach (var slot in near.Concat(far)) Insert("A", slot);
        Insert("B", "10:00:00-12:00:00");

        Assert.NotNull(store.TryReserve("A", Slot("10:00:00-12:00:00")));

        Assert.Equal(near.Select(Slot).OrderBy(slot => slot.Start).ThenBy(slot => slot.End),
            rule.Seen.OrderBy(slot => slot.Start).ThenBy(slot => slot.End));
    }

    [Fact]
    public void ADatabaseWithTheFirstIndexKeepsItsDataAndGetsTheNewOne()
    {
        Execute(
            """
            CREATE TABLE reservations (id TEXT NOT NULL PRIMARY KEY, equipment_id TEXT NOT NULL, start_utc TEXT NOT NULL, end_utc TEXT NOT NULL);
            CREATE INDEX ix_reservations_equipment ON reservations (equipment_id);
            """);
        Insert("A", "10:00:00-12:00:00");
        var store = new ReservationStore(ConnectionString, new HalfOpenIntervalOverlapRule());

        // The API does this each time it starts.
        store.EnsureSchema();
        store.EnsureSchema();

        Assert.Null(store.TryReserve("A", Slot("11:00:00-13:00:00")));
        Assert.NotNull(store.TryReserve("A", Slot("12:00:00-13:00:00")));
        using var connection = new SqliteConnection(ConnectionString);
        Assert.Equal(
            ["ix_reservations_equipment_time"],
            connection.Query<string>("SELECT name FROM sqlite_master WHERE type = 'index' AND sql IS NOT NULL"));
        // In this order SQLite skips every reservation that ended before the requested time.
        Assert.Equal(
            ["equipment_id", "end_utc", "start_utc"],
            connection.Query<string>("SELECT name FROM pragma_index_info('ix_reservations_equipment_time') ORDER BY seqno"));
    }

    private void Insert(string equipmentId, string slot)
    {
        var ends = slot.Split('-');
        Execute(
            "INSERT INTO reservations (id, equipment_id, start_utc, end_utc) VALUES (@id, @equipmentId, @start, @end)",
            new { id = Guid.NewGuid().ToString(), equipmentId, start = $"{Day}{ends[0]}Z", end = $"{Day}{ends[1]}Z" });
    }

    private void Execute(string sql, object? values = null)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Execute(sql, values);
    }

    private static TimeSlot Slot(string slot)
    {
        var ends = slot.Split('-');
        return new(UtcTimestamp.Parse($"{Day}{ends[0]}Z"), UtcTimestamp.Parse($"{Day}{ends[1]}Z"));
    }

    private sealed class RecordingRule : IOverlapRule
    {
        public List<TimeSlot> Seen { get; } = [];

        public bool Overlaps(TimeSlot existing, TimeSlot requested)
        {
            Seen.Add(existing);
            return false;
        }
    }
}
