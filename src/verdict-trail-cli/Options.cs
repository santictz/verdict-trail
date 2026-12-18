using VerdictTrail.Core;

namespace VerdictTrail.Cli;

/// <summary>Parses <c>--name value</c> pairs and refuses anything it does not know.</summary>
internal sealed class Options
{
    private readonly Dictionary<string, string> _values = [];

    public Options(string[] args, params string[] allowed)
    {
        for (var index = 0; index < args.Length; index += 2)
        {
            var name = args[index];
            if (!allowed.Contains(name))
            {
                throw new InvalidInputException($"Unknown option '{name}'.");
            }

            if (index + 1 == args.Length)
            {
                throw new InvalidInputException($"Option '{name}' needs a value.");
            }

            if (!_values.TryAdd(name, args[index + 1]))
            {
                throw new InvalidInputException($"Option '{name}' is repeated.");
            }
        }
    }

    public string? Optional(string name) => _values.GetValueOrDefault(name);

    public string Required(string name) =>
        Optional(name) ?? throw new InvalidInputException($"Option '{name}' is required.");
}
