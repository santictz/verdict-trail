using System.Text.Json;

namespace SpecProof.Core;

/// <summary>What a test expected and observed, as opaque text supplied by the test itself.</summary>
public sealed record Observation(string TestId, string Expected, string Observed);

public static class ObservationsReader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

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

            var observation = Parse(lines[index], index + 1);
            if (!observations.TryAdd(observation.TestId, observation))
            {
                throw new InvalidInputException($"observations: line {index + 1} repeats test '{observation.TestId}'.");
            }
        }

        return observations;
    }

    private static Observation Parse(string line, int number)
    {
        try
        {
            return JsonSerializer.Deserialize<Observation>(line, Json)
                ?? throw new InvalidInputException($"observations: line {number} is null.");
        }
        catch (JsonException exception)
        {
            throw new InvalidInputException($"observations: line {number} is malformed.", exception);
        }
    }
}
