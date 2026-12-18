namespace VerdictTrail.Core;

/// <summary>What a test expected and observed, as opaque text supplied by the test itself.</summary>
public sealed record Observation(string TestId, string Expected, string Observed);

public static class ObservationsReader
{
    /// <summary>Reads JSON lines and indexes them by test id.</summary>
    /// <exception cref="InvalidInputException">A line is malformed or repeats a test.</exception>
    public static IReadOnlyDictionary<string, Observation> Read(string content)
    {
        var observations = new Dictionary<string, Observation>();
        var lines = content.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (string.IsNullOrWhiteSpace(lines[index]))
            {
                continue;
            }

            var observation = StrictJson.Deserialize<Observation>(lines[index], $"observations: line {index + 1}");
            if (!observations.TryAdd(observation.TestId, observation))
            {
                throw new InvalidInputException($"observations: line {index + 1} repeats test '{observation.TestId}'.");
            }
        }

        return observations;
    }
}
