using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpecProof.Core;

public sealed record Criterion(string Id, string Title, string Given, string When, string Then);

/// <summary>A test that backs a criterion, written in the links file as its name or as an object with cases.</summary>
/// <param name="Cases">The exact theory cases that must run, or null for a test without cases.</param>
[JsonConverter(typeof(TestLinkConverter))]
public sealed record TestLink(string Name, IReadOnlyList<string>? Cases = null);

/// <summary>A validated set of acceptance criteria and the tests linked to each of them.</summary>
public sealed class Specification
{
    private const int SupportedSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly Dictionary<string, IReadOnlyList<TestLink>> _testsByCriterion;

    private Specification(CriteriaFile criteria, LinksFile links)
    {
        SpecVersion = criteria.SpecVersion;
        Suite = links.Suite;
        Criteria = criteria.Criteria;
        _testsByCriterion = links.Links.ToDictionary(link => link.CriterionId, link => link.Tests);
    }

    public string SpecVersion { get; }

    /// <summary>Repository-relative path of the test project that backs the criteria.</summary>
    public string Suite { get; }

    public IReadOnlyList<Criterion> Criteria { get; }

    public IReadOnlyList<TestLink> TestsFor(string criterionId) =>
        _testsByCriterion.GetValueOrDefault(criterionId, []);

    /// <exception cref="InvalidInputException">The files are malformed or contradict each other.</exception>
    public static Specification Parse(string criteriaJson, string linksJson)
    {
        var criteria = Deserialize<CriteriaFile>(criteriaJson, "criteria");
        var links = Deserialize<LinksFile>(linksJson, "links");

        Require(criteria.SchemaVersion == SupportedSchemaVersion, "criteria: unsupported schemaVersion.");
        Require(links.SchemaVersion == SupportedSchemaVersion, "links: unsupported schemaVersion.");
        Require(criteria.Criteria.Count > 0, "criteria: at least one criterion is required.");
        Require(criteria.Criteria.All(criterion => criterion is not null), "criteria: null entry.");
        Require(links.Links.All(link => link is not null), "links: null entry.");
        Require(
            criteria.SpecVersion == links.SpecVersion,
            $"specVersion mismatch: criteria '{criteria.SpecVersion}', links '{links.SpecVersion}'.");

        RequireUnique(criteria.Criteria.Select(criterion => criterion.Id), "criteria: duplicate id");
        RequireUnique(links.Links.Select(link => link.CriterionId), "links: more than one link for criterion");

        var knownIds = criteria.Criteria.Select(criterion => criterion.Id).ToHashSet();
        foreach (var link in links.Links)
        {
            Require(knownIds.Contains(link.CriterionId), $"links: unknown criterion '{link.CriterionId}'.");
            Require(link.Tests.Count > 0, $"links: '{link.CriterionId}' has no tests.");
            Require(link.Tests.All(test => !string.IsNullOrWhiteSpace(test?.Name)), $"links: '{link.CriterionId}' has a blank test.");
            RequireUnique(link.Tests.Select(test => test.Name), $"links: '{link.CriterionId}' repeats test");
            foreach (var test in link.Tests.Where(test => test.Cases is not null))
            {
                Require(test.Cases!.Count > 0, $"links: '{test.Name}' has no cases.");
                Require(test.Cases.All(name => !string.IsNullOrWhiteSpace(name)), $"links: '{test.Name}' has a blank case.");
                RequireUnique(test.Cases, $"links: '{test.Name}' repeats case");
            }
        }

        return new Specification(criteria, links);
    }

    private static T Deserialize<T>(string json, string source)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Json)
                ?? throw new InvalidInputException($"{source}: the document is null.");
        }
        catch (JsonException exception)
        {
            throw new InvalidInputException($"{source}: {exception.Message}", exception);
        }
    }

    private static void RequireUnique(IEnumerable<string> values, string message)
    {
        var seen = new HashSet<string>();
        foreach (var value in values)
        {
            Require(seen.Add(value), $"{message} '{value}'.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidInputException(message);
        }
    }

    private sealed record CriteriaFile(int SchemaVersion, string SpecVersion, IReadOnlyList<Criterion> Criteria);

    private sealed record LinksFile(int SchemaVersion, string SpecVersion, string Suite, IReadOnlyList<CriterionLink> Links);

    private sealed record CriterionLink(string CriterionId, IReadOnlyList<TestLink> Tests);
}

internal sealed class TestLinkConverter : JsonConverter<TestLink>
{
    public override TestLink Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return new TestLink(reader.GetString()!);
        }

        var theory = JsonSerializer.Deserialize<TheoryLink>(ref reader, options)!;
        return new TestLink(theory.Name, theory.Cases);
    }

    public override void Write(Utf8JsonWriter writer, TestLink value, JsonSerializerOptions options) =>
        throw new NotSupportedException("Links are only read.");

    private sealed record TheoryLink(string Name, IReadOnlyList<string> Cases);
}
