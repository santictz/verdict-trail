namespace Reservations.Api.Tests;

/// <summary>
/// A stored row or a response body, as the tests see it. It belongs to the tests so that the API
/// cannot decide when two reservations are equal.
/// </summary>
public sealed record StoredReservation(string Id, string EquipmentId, string Start, string End);
