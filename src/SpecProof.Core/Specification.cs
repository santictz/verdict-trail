using System.Text.Json;

namespace SpecProof.Core;

public sealed record Criterion(string Id, string Title, string Given, string When, string Then);

/// <summary>A validated set of acceptance criteria and the tests linked to each of them.</summary>
public sealed class Specification
{
    private const int SupportedSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Strict)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly Dictionary<string, IReadOnlyList<string>> _testsByCriterion;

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

    public IReadOnlyList<string> TestsFor(string criterionId) =>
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
            Require(link.Tests.All(test => !string.IsNullOrWhiteSpace(test)), $"links: '{link.CriterionId}' has a blank test.");
            RequireUnique(link.Tests, $"links: '{link.CriterionId}' repeats test");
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

    private sealed record CriterionLink(string CriterionId, IReadOnlyList<string> Tests);
}
