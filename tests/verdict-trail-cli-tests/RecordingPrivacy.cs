using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace VerdictTrail.Cli.Tests;

/// <summary>What a recording must not publish about the person and the computer that made it.</summary>
internal static partial class RecordingPrivacy
{
    private const string Allowed = "session";

    /// <returns>One line for each problem. It does not repeat what it found, because the output of the tests is public too.</returns>
    public static IEnumerable<string> ProblemsOf(string path, byte[] content)
    {
        // Latin1 keeps every byte, so nothing hides behind one that is not UTF-8.
        var text = Encoding.Latin1.GetString(content);
        if (HomeFolder().IsMatch(text)) yield return $"{path}: a home folder";
        if (Email().IsMatch(text)) yield return $"{path}: an email address";
        if (Secret().IsMatch(text)) yield return $"{path}: the form of a key or a token";
        if (path.EndsWith(".trx", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var problem in ProblemsOfReport(path, content)) yield return problem;
        }
    }

    private static IEnumerable<string> ProblemsOfReport(string path, byte[] content)
    {
        using var reader = XmlReader.Create(new MemoryStream(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var report = XDocument.Load(reader);
        if (report.Root!.Attribute("runUser")?.Value != Allowed) yield return $"{path}: the user of the run";

        // user@computer and the date
        if (report.Root.Attribute("name")?.Value.StartsWith($"{Allowed}@{Allowed} ", StringComparison.Ordinal) != true)
        {
            yield return $"{path}: the name of the run";
        }

        var computers = report.Descendants().Attributes("computerName").Select(computer => computer.Value).ToArray();
        if (computers.Length == 0 || computers.Any(computer => computer != Allowed)) yield return $"{path}: the computer";
    }

    [GeneratedRegex(@"/(home|Users)/[\w.-]|(?<![\w/.-])/root\b|[A-Za-z]:\\+Users\\", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HomeFolder();

    // Nobody can have an address in .invalid, which is reserved.
    [GeneratedRegex(
        @"[a-z0-9._%+-]+@(?!([a-z0-9-]+\.)+invalid(?![a-z0-9-]|\.[a-z0-9]))([a-z0-9-]+\.)+[a-z]{2,}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Email();

    [GeneratedRegex(
        @"\bgh[pousr]_[A-Za-z0-9]{20}|\bgithub_pat_\w{20}|\bsk-[A-Za-z0-9_-]{16}|\b(AKIA|ASIA)[A-Z0-9]{16}|\bAIza[\w-]{30}|\bxox[a-z]-[\w-]{10}"
        + @"|\beyJ[\w-]{10,}\.[\w-]{10,}|-----BEGIN [A-Z ]*PRIVATE KEY|\bBearer +[\w.~+/-]{16}")]
    private static partial Regex Secret();
}
