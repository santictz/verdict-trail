using VerdictTrail.Core;
using VerdictTrail.Workspace;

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

    /// <summary>
    /// A path of the repository. A target that is not valid UTF-8 is a mistake in the option, and not of the repository. A place
    /// that the person may not look in is neither, so it stops as any other file that cannot be read, with its path.
    /// </summary>
    public string RequiredIn(Repository repository, string name)
    {
        var path = Required(name);
        try
        {
            repository.Resolve(path);
            return path;
        }
        catch (ToolException exception) when (exception.Failure == ToolFailure.NotUtf8)
        {
            throw new InvalidInputException($"{name}: the path cannot be read.", exception);
        }
    }

    public string? OptionalIn(Repository repository, string name) => Optional(name) is null ? null : RequiredIn(repository, name);
}
