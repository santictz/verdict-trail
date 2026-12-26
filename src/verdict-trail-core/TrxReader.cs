using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace VerdictTrail.Core;

public static class TrxReader
{
    private const int MaxMessageLength = 500;

    private static readonly XNamespace Trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    /// <exception cref="InvalidInputException">The content is not a usable TRX report.</exception>
    public static IReadOnlyList<TestResult> Read(Stream stream)
    {
        // Reports can come from outside, so document types and external resources are refused.
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        try
        {
            using var reader = XmlReader.Create(stream, settings);
            var root = XDocument.Load(reader).Root!;
            if (root.Name != Trx + "TestRun")
            {
                throw new InvalidInputException("trx: the root element is not a TestRun.");
            }

            if (root.Descendants(Trx + "InnerResults").Any())
            {
                // Reading only the outer result would hide what happened to each one inside.
                throw new InvalidInputException("trx: results inside other results (InnerResults) are not supported.");
            }

            var definitions = root.Elements(Trx + "TestDefinitions").Elements(Trx + "UnitTest")
                .ToLookup(test => test.Attribute("id")?.Value, ToDefinition);
            return [.. root.Elements(Trx + "Results").Elements(Trx + "UnitTestResult")
                .Select(result => ToResult(result, result.Attribute("testId")?.Value is { Length: > 0 } id ? definitions[id].FirstOrDefault() : null))];
        }
        catch (XmlException exception)
        {
            throw new InvalidInputException($"trx: {exception.Message}", exception);
        }
    }

    private static Definition? ToDefinition(XElement test) =>
        test.Element(Trx + "TestMethod") is { } method
        && method.Attribute("className")?.Value is { Length: > 0 } type
        && method.Attribute("name")?.Value is { Length: > 0 } name
            ? new Definition(type, name)
            : null;

    private static TestResult ToResult(XElement element, Definition? definition)
    {
        var message = element.Element(Trx + "Output")?.Element(Trx + "ErrorInfo")?.Element(Trx + "Message")?.Value;
        var name = RequiredAttribute(element, "testName");
        return new TestResult(
            definition?.NameFor(name) ?? name,
            ToOutcome(RequiredAttribute(element, "outcome")),
            message is null ? null : ToExcerpt(message),
            definition?.MethodFor(name));
    }

    private static string RequiredAttribute(XElement element, string name) =>
        element.Attribute(name)?.Value
            ?? throw new InvalidInputException($"trx: a UnitTestResult has no '{name}' attribute.");

    // Unknown outcomes count as not executed, so a new value can never turn a criterion green.
    private static TestOutcome ToOutcome(string outcome) => outcome switch
    {
        "Passed" => TestOutcome.Passed,
        "Failed" or "Error" or "Timeout" or "Aborted" => TestOutcome.Failed,
        _ => TestOutcome.NotExecuted,
    };

    // Control characters could rewrite the terminal where the excerpt is printed.
    private static string ToExcerpt(string message)
    {
        var excerpt = new StringBuilder();
        foreach (var character in message)
        {
            var text = char.IsControl(character) && character != '\n'
                ? $"\\u{(int)character:X4}"
                : character.ToString();
            if (excerpt.Length + text.Length > MaxMessageLength)
            {
                break;
            }

            excerpt.Append(text);
        }

        return excerpt.ToString();
    }

    /// <summary>The class and the method that a report gives to a test. See "Names" in specs/verify/test-frameworks.md.</summary>
    private sealed record Definition(string Type, string Method)
    {
        /// <summary>Only xUnit writes the class in the name, and without it two tests can have the same one.</summary>
        public string NameFor(string testName) =>
            testName.StartsWith(Method, StringComparison.Ordinal) && IsEndOrArguments(testName.AsSpan(Method.Length))
                ? $"{Type}.{testName}"
                : testName;

        public string MethodFor(string testName)
        {
            // NUnit on VSTest writes the arguments here too, or the name that the author chose.
            var end = Method == testName ? Method.IndexOfAny(['(', '<']) : -1;
            var name = end < 0 ? "" : Method[..end].TrimEnd(' ');
            return $"{Type}.{(name.Length == 0 ? Method : name)}";
        }

        private static bool IsEndOrArguments(ReadOnlySpan<char> rest) =>
            rest.IsEmpty || rest[0] is '(' or '<' || rest.StartsWith(" (");
    }
}
