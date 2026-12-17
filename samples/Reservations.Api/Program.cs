using Reservations.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IOverlapRule, HalfOpenIntervalOverlapRule>();
builder.Services.AddSingleton(services => new ReservationStore(
    services.GetRequiredService<IConfiguration>().GetConnectionString("Reservations")
        ?? throw new InvalidOperationException("Connection string 'Reservations' is missing."),
    services.GetRequiredService<IOverlapRule>()));

var app = builder.Build();

app.Services.GetRequiredService<ReservationStore>().EnsureSchema();

app.MapPost("/reservations", (ReservationRequest request, ReservationStore store) =>
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(request.EquipmentId))
    {
        errors["equipmentId"] = ["An equipment id is required."];
    }

    if (!UtcTimestamp.TryParse(request.Start, out var start))
    {
        errors["start"] = ["Use a UTC time such as 2030-05-10T10:00:00Z."];
    }

    if (!UtcTimestamp.TryParse(request.End, out var end))
    {
        errors["end"] = ["Use a UTC time such as 2030-05-10T11:00:00Z."];
    }
    else if (!errors.ContainsKey("start") && end <= start)
    {
        errors["end"] = ["The end must be after the start."];
    }

    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    var created = store.TryReserve(request.EquipmentId!, new TimeSlot(start, end));
    return created is null
        ? Results.Problem(
            title: "The equipment is already reserved for that time.",
            statusCode: StatusCodes.Status409Conflict)
        : Results.Json(created, statusCode: StatusCodes.Status201Created);
});

app.Run();

internal sealed record ReservationRequest(string? EquipmentId, string? Start, string? End);
