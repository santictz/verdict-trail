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

            var methods = root.Elements(Trx + "TestDefinitions").Elements(Trx + "UnitTest")
                .ToLookup(test => test.Attribute("id")?.Value, ToMethod);
            return [.. root.Elements(Trx + "Results").Elements(Trx + "UnitTestResult")
                .Select(result => ToResult(result, methods[result.Attribute("testId")?.Value].FirstOrDefault()))];
        }
        catch (XmlException exception)
        {
            throw new InvalidInputException($"trx: {exception.Message}", exception);
        }
    }

    private static string? ToMethod(XElement test) =>
        test.Element(Trx + "TestMethod") is { } method
            ? $"{method.Attribute("className")?.Value}.{method.Attribute("name")?.Value}"
            : null;

    private static TestResult ToResult(XElement element, string? method)
    {
        var message = element.Element(Trx + "Output")?.Element(Trx + "ErrorInfo")?.Element(Trx + "Message")?.Value;
        return new TestResult(
            RequiredAttribute(element, "testName"),
            ToOutcome(RequiredAttribute(element, "outcome")),
            message is null ? null : ToExcerpt(message),
            method);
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
}
