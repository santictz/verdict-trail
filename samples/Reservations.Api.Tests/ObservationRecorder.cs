using System.Text.Json;

namespace Reservations.Api.Tests;

/// <summary>Hands expected and observed values to VerdictTrail when it asks for them.</summary>
internal static class ObservationRecorder
{
    private static readonly Lock Gate = new();

    public static void Record(string expected, string observed)
    {
        var directory = Environment.GetEnvironmentVariable("VERDICT_TRAIL_OBSERVATIONS_DIR");
        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        var testId = TestContext.Current.Test!.TestDisplayName;
        var line = JsonSerializer.Serialize(new { testId, expected, observed });
        lock (Gate)
        {
            File.AppendAllText(Path.Combine(directory, "observations.jsonl"), line + "\n");
        }
    }
}
