using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerdictTrail.Core;

/// <summary>Reads the tool's own JSON files without guessing: anything unexpected is invalid input.</summary>
internal static class StrictJson
{
    // Strict rejects unknown, repeated and missing members, nulls where the type does not allow them,
    // comments and trailing commas.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // Only for the kind of a recorded event, which a person can write in any place.
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Checks the version before the shape, so a newer file is reported as such.</summary>
    public static T DeserializeVersioned<T>(string json, string source, params int[] supportedVersions)
    {
        Version(json, source, supportedVersions);
        return Deserialize<T>(json, source);
    }

    public static int Version(string json, string source, params int[] supportedVersions)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("schemaVersion", out var version)
                || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var number))
            {
                throw new InvalidInputException($"{source}: a numeric schemaVersion is required.");
            }

            if (!supportedVersions.Contains(number))
            {
                throw new InvalidInputException(
                    $"{source}: unsupported schemaVersion {number}; this version reads {string.Join(" and ", supportedVersions)}.");
            }
            return number;
        }
        catch (JsonException exception)
        {
            throw new InvalidInputException($"{source}: {exception.Message}", exception);
        }
    }

    public static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new InvalidInputException($"{source}: the value is null.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // The second one is how the serializer reports an object without the kind that tells its type.
            throw new InvalidInputException($"{source}: {exception.Message}", exception);
        }
    }
}
