using Dapper;
using Microsoft.Data.Sqlite;

namespace Reservations.Api;

public sealed record Reservation(string Id, string EquipmentId, string Start, string End);

public sealed class ReservationStore(string connectionString, IOverlapRule overlapRule)
{
    // How long a request waits for the write lock. The provider retries on SQLITE_BUSY until then.
    private const int LockTimeoutSeconds = 5;

    public void EnsureSchema()
    {
        using var schema = typeof(ReservationStore).Assembly.GetManifestResourceStream("schema.sql")!;
        using var reader = new StreamReader(schema);
        using var connection = new SqliteConnection(connectionString);
        connection.Execute(reader.ReadToEnd());
    }

    /// <summary>Stores the reservation, or returns null when it overlaps an existing one.</summary>
    public Reservation? TryReserve(string equipmentId, TimeSlot requested)
    {
        using var connection = new SqliteConnection(connectionString) { DefaultTimeout = LockTimeoutSeconds };
        connection.Open();

        // BEGIN IMMEDIATE takes the write lock before reading, so two concurrent requests
        // cannot both see the slot as free.
        using var transaction = connection.BeginTransaction(deferred: false);

        // The query only discards what ends before the requested slot or starts after it. A slot that
        // touches it is returned, because the rule decides. The stored text sorts in time order.
        var existing = connection.Query<Reservation>(
            """
            SELECT id AS Id, equipment_id AS EquipmentId, start_utc AS Start, end_utc AS "End"
            FROM reservations
            WHERE equipment_id = @equipmentId
              AND end_utc >= @Start
              AND start_utc <= @End
            """,
            new
            {
                equipmentId,
                Start = UtcTimestamp.ToText(requested.Start),
                End = UtcTimestamp.ToText(requested.End),
            },
            transaction);

        if (existing.Any(reservation => overlapRule.Overlaps(ToSlot(reservation), requested)))
        {
            return null;
        }

        var created = new Reservation(
            Guid.NewGuid().ToString(),
            equipmentId,
            UtcTimestamp.ToText(requested.Start),
            UtcTimestamp.ToText(requested.End));
        connection.Execute(
            "INSERT INTO reservations (id, equipment_id, start_utc, end_utc) VALUES (@Id, @EquipmentId, @Start, @End)",
            created,
            transaction);
        transaction.Commit();
        return created;
    }

    private static TimeSlot ToSlot(Reservation reservation) =>
        new(UtcTimestamp.Parse(reservation.Start), UtcTimestamp.Parse(reservation.End));
}
