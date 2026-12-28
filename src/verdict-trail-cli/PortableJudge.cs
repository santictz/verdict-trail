using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Inputs fixed by a v2 approval, before opening the candidate bundle.</summary>
internal sealed record PortableJudge(SpecificationFiles Files, SourceFile Checks, string[] Outputs)
{
    public static async Task<PortableJudge> ReadAsync(
        Repository judge, GitRunner git, AgentScope scope, AgentScope.PortableInputs inputs)
    {
        var tree = await ApprovedRevision.ReadAsync(judge, git, scope.ApprovedRevision);
        foreach (var folder in scope.AllowedPaths)
        {
            if (tree.GoesThroughALink(folder))
            {
                throw new InvalidInputException($"approval: '{folder}' goes through a link.");
            }
            RequireNoLinks(judge, folder.TrimEnd('/'));
        }

        const string list = Approval.ProtectedPaths;
        if (tree.Files.ContainsKey(list) || tree.GoesThroughALink(list)
            || tree.Files.Keys.Any(key => key.StartsWith(list + "/", StringComparison.Ordinal)))
        {
            scope.RequireProtectedList((await ReadTrackedAsync(list)).Text);
        }

        var criteria = await ReadTrackedAsync(inputs.Criteria);
        var links = await ReadTrackedAsync(inputs.Links);
        var checks = await ReadTrackedAsync(inputs.SharedChecks);
        var specification = Specification.Parse(criteria.Text, links.Text);
        var suite = specification.Suite;
        await ReadTrackedAsync(suite);
        TestSuite.RequireOneProject(suite);
        ApprovedChecks.RequireClosed(scope.AllowedPaths, inputs.Criteria, inputs.Links, suite);

        var outputs = tree.Files.Values.Select(file => file.Name).OfType<string>()
            .Where(name => Path.GetExtension(name).ToLowerInvariant() is ".csproj" or ".vbproj" or ".fsproj")
            .Select(name => name[..(name.LastIndexOf('/') + 1)]).Distinct()
            .SelectMany(folder => new[] { $"{folder}bin/Debug/output.dll", $"{folder}obj/project.assets.json" });
        return new PortableJudge(new SpecificationFiles(specification, criteria, links), checks, [.. outputs]);

        async Task<SourceFile> ReadTrackedAsync(string path)
        {
            if (!AgentScope.IsPortablePath(path)
                || tree.Find(path) is not { Mode: TreeChange.RegularFileMode or ComparedFile.ExecutableMode } entry)
            {
                throw new InvalidInputException($"'{path}' must be a tracked regular file in the approved revision.");
            }

            RequireNoLinks(judge, path);
            await RequireRegularIfEmptyAsync(judge, path);
            SourceFile disk;
            try
            {
                disk = judge.Read(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                or ToolException { Failure: ToolFailure.NoAccess })
            {
                throw new InvalidInputException($"'{path}' cannot be read from the judge.", exception);
            }

            var blob = await tree.ReadAsync(entry);
            if (!ConvertedText.IsAsApproved(disk.Content, blob))
            {
                throw new InvalidInputException($"'{path}' differs from the approved bytes.");
            }

            return new SourceFile(path, blob);
        }
    }

    public async Task RequireReadyAsync(Repository repository, string git)
    {
        var environment = GitRunner.WithoutSettings;
        await RunsFolder.RequireReadyAsync(repository, git, environment);
        var queries = new RepositoryGit(repository, git, environment: environment);
        foreach (var batch in Outputs.Chunk(128))
        {
            if (await queries.NotIgnoredAsync(batch) is [var path, ..])
            {
                throw new ToolException($"Git does not ignore '{path}'. Add bin/ and obj/ to .gitignore.");
            }
        }
    }

    /// <summary>
    /// The approved criteria and links with the bytes that they have in the checkout, because the evidence has to describe that one.
    /// The candidate can have Git settings that convert them.
    /// </summary>
    /// <exception cref="ToolException">They have another content.</exception>
    public SpecificationFiles FilesIn(Repository checkout)
    {
        return Files with { Criteria = Read(Files.Criteria), Links = Read(Files.Links) };

        SourceFile Read(SourceFile approved)
        {
            RequireNoLinks(checkout, approved.RelativePath);
            var file = checkout.Read(approved.RelativePath);
            return ConvertedText.IsAsApproved(file.Content, approved.Content)
                ? file
                : throw new ToolException($"'{approved.RelativePath}' in the checkout is not the approved one.");
        }
    }

    // Tree hashing opens tracked files too, before the shared step gets to compare the script.
    public Task RequireReadableScriptAsync(Repository checkout) => RequireRegularIfEmptyAsync(checkout, Checks.RelativePath);

    private static async Task RequireRegularIfEmptyAsync(Repository repository, string path)
    {
        var file = new FileInfo(Path.Combine(repository.Root, path));
        if (OperatingSystem.IsWindows() || !file.Exists || file.LinkTarget is not null || file.Length != 0) return;

        // A FIFO also reports zero bytes. Opening it to check its contents could wait forever.
        var result = await ChildProcess.RunAsync("test", ["-f", file.FullName], repository.Root,
            TimeSpan.FromSeconds(5), GitRunner.WithoutSettings);
        if (result.ExitCode != 0) throw new InvalidInputException($"'{path}' must be a regular file.");
    }

    public async Task<string> CheckedScriptAsync(Repository checkout)
    {
        var path = Checks.RelativePath;
        RequireNoLinks(checkout, path);
        await RequireReadableScriptAsync(checkout);
        if (new FileInfo(Path.Combine(checkout.Root, path)).Length != Checks.Content.Length
            || checkout.Read(path).Sha256 != Checks.Sha256)
        {
            throw new ToolException("The shared checks differ from the approved script.");
        }

        return $"./{path}";
    }

    private static void RequireNoLinks(Repository repository, string path)
    {
        var current = repository.Root;
        foreach (var part in path.Split('/'))
        {
            current = Path.Combine(current, part);
            if (new FileInfo(current).LinkTarget is not null)
            {
                throw new InvalidInputException($"'{path}' must not contain symbolic links.");
            }
        }
    }
}
