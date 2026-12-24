using Dapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Reservations.Api.Tests.Faults;

namespace Reservations.Api.Tests;

/// <summary>Hosts the API on its own SQLite file, which is deleted afterwards.</summary>
public sealed class ReservationsApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"verdict-trail-{Guid.NewGuid():N}.db");

    // Without pooling the file is released as soon as each connection closes.
    private string ConnectionString => $"Data Source={_databasePath};Pooling=False";

    /// <summary>Every stored row with its full content, in a stable order.</summary>
    public IReadOnlyList<StoredReservation> ReadAllReservations()
    {
        using var connection = new SqliteConnection(ConnectionString);
        return [.. connection.Query<StoredReservation>(
            """
            SELECT id AS Id, equipment_id AS EquipmentId, start_utc AS Start, end_utc AS "End"
            FROM reservations
            ORDER BY id
            """)];
    }

    public void Seed(StoredReservation reservation)
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Execute(
            "INSERT INTO reservations (id, equipment_id, start_utc, end_utc) VALUES (@Id, @EquipmentId, @Start, @End)",
            reservation);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Reservations", ConnectionString);
        builder.ConfigureTestServices(DemoFault.Apply);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        File.Delete(_databasePath);
    }
}
