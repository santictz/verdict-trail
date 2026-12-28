using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Decisions;

/// <summary>One saved row. Whether it still applies is not part of it.</summary>
public sealed record SavedDecision(long Id, DateTimeOffset DecidedAtUtc, HumanOutcome Outcome, string Reason);

/// <summary>The message is safe to show: it never carries an absolute path, SQL or another exception's text.</summary>
public sealed class DecisionStoreException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The only thing the dashboard writes: new rows in artifacts/decisions.db (ADR-006).</summary>
public sealed class DecisionStore(Repository repository, TimeProvider clock)
{
    private const string Folder = "artifacts";
    private const string RelativePath = Folder + "/decisions.db";
    private const int SchemaVersion = 1;
    private const int BusyTimeoutSeconds = 2;

    // specs/dashboard/decisions.md, Storage.
    private const string Schema = """
        CREATE TABLE decisions (
            id              INTEGER PRIMARY KEY AUTOINCREMENT,
            decided_at_utc  TEXT NOT NULL,
            evidence_sha256 TEXT NOT NULL CHECK (length(evidence_sha256) = 64),
            run_id          TEXT NOT NULL,
            outcome         TEXT NOT NULL CHECK (outcome IN ('approved', 'rejected')),
            reason          TEXT NOT NULL CHECK (length(trim(reason)) BETWEEN 1 AND 1000)
        ) STRICT;
        CREATE INDEX decisions_by_evidence ON decisions (evidence_sha256, id);
        CREATE TRIGGER decisions_no_update BEFORE UPDATE ON decisions
        BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
        CREATE TRIGGER decisions_no_delete BEFORE DELETE ON decisions
        BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
        CREATE TRIGGER decisions_no_replace BEFORE INSERT ON decisions
        WHEN EXISTS (SELECT 1 FROM decisions WHERE id = NEW.id)
        BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
        PRAGMA user_version = 1;
        """;

    private const string Columns = "id AS Id, evidence_sha256 AS EvidenceKey, decided_at_utc AS DecidedAtUtc, outcome AS Outcome, reason AS Reason";

    private sealed record Row(long Id, string EvidenceKey, string DecidedAtUtc, string Outcome, string Reason);

    /// <summary>Newest first. Never creates the file: without one there are no decisions.</summary>
    /// <exception cref="DecisionStoreException">The history cannot be read.</exception>
    public IReadOnlyList<SavedDecision> Read(string evidenceKey) =>
        [.. Query($"SELECT {Columns} FROM decisions WHERE evidence_sha256 = @evidenceKey ORDER BY id DESC", new { evidenceKey })
            .Select(item => item.Decision)];

    /// <summary>The newest row of each evidence file, by its key. It never creates the file either.</summary>
    /// <exception cref="DecisionStoreException">The history cannot be read.</exception>
    public IReadOnlyDictionary<string, SavedDecision> ReadLatest() =>
        Query($"SELECT {Columns} FROM decisions WHERE id IN (SELECT max(id) FROM decisions GROUP BY evidence_sha256)")
            .ToDictionary(item => item.EvidenceKey, item => item.Decision);

    private IReadOnlyList<(string EvidenceKey, SavedDecision Decision)> Query(string sql, object? values = null) => Guard("read", () =>
    {
        var path = FindPath();
        if (!File.Exists(path)) return (IReadOnlyList<(string, SavedDecision)>)[];

        using var connection = Open(path, SqliteOpenMode.ReadWrite);
        connection.Execute("PRAGMA query_only = ON");
        // One view of the file for every step. Another request can save the first decision between two of them.
        using var transaction = connection.BeginTransaction(deferred: true);
        if (IsEmpty(connection, transaction)) return [];
        return [.. connection.Query<Row>(sql, values, transaction).Select(row => (row.EvidenceKey, ToDecision(row)))];
    });

    /// <summary>Adds one row, creating the file with it when it is the first.</summary>
    /// <exception cref="DecisionStoreException">Nothing was saved.</exception>
    public SavedDecision Add(string evidenceKey, string runId, HumanOutcome outcome, string reason) => Guard("written", () =>
    {
        var path = FindPath();
        var decidedAt = clock.GetUtcNow().ToUniversalTime();
        using var connection = Open(path, SqliteOpenMode.ReadWriteCreate);
        // It takes the write lock at once, so two first decisions cannot both create the schema.
        using var transaction = connection.BeginTransaction();
        if (IsEmpty(connection, transaction)) connection.Execute(Schema, transaction: transaction);
        var id = connection.ExecuteScalar<long>("""
            INSERT INTO decisions (decided_at_utc, evidence_sha256, run_id, outcome, reason)
            VALUES (@decidedAtUtc, @evidenceKey, @runId, @outcome, @reason) RETURNING id
            """, new
        {
            decidedAtUtc = decidedAt.ToString("O", CultureInfo.InvariantCulture),
            evidenceKey,
            runId,
            outcome = outcome switch
            {
                HumanOutcome.Approved => "approved",
                HumanOutcome.Rejected => "rejected",
                _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
            },
            reason,
        }, transaction);
        transaction.Commit();
        return new SavedDecision(id, decidedAt, outcome, reason);
    });

    // Following a link could read or create a file anywhere, even when it points inside the repository.
    private string FindPath()
    {
        var folder = new DirectoryInfo(Path.Combine(repository.Root, Folder));
        var file = new FileInfo(Path.Combine(repository.Root, RelativePath));
        return folder.LinkTarget is null && file.LinkTarget is null
            ? file.FullName
            : throw new DecisionStoreException($"{RelativePath} is a symbolic link or is inside one, so it was refused.");
    }

    // Read access also opens for writing: after a crash, SQLite must roll back before anyone can read.
    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = BusyTimeoutSeconds,
        }.ToString());
        try
        {
            connection.Open();
            // Without this, only the library waits. It tries again each 150 ms, so eight saves at the same time need a second.
            connection.Execute($"PRAGMA busy_timeout = {BusyTimeoutSeconds * 1000}");
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // A new file is empty until its first transaction commits. Anything else must be this exact version.
    private static bool IsEmpty(SqliteConnection connection, SqliteTransaction transaction)
    {
        var version = connection.ExecuteScalar<long>("PRAGMA user_version", transaction: transaction);
        if (version == SchemaVersion) return false;
        if (version == 0 && connection.ExecuteScalar<long>("SELECT count(*) FROM sqlite_schema", transaction: transaction) == 0)
            return true;
        throw new DecisionStoreException($"{RelativePath} was not created by this version of VerdictTrail.");
    }

    private static SavedDecision ToDecision(Row row) => new(row.Id,
        DateTimeOffset.ParseExact(row.DecidedAtUtc, "O", CultureInfo.InvariantCulture),
        row.Outcome == "approved" ? HumanOutcome.Approved : HumanOutcome.Rejected, row.Reason);

    private static T Guard<T>(string action, Func<T> work)
    {
        try
        {
            return work();
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6) // SQLITE_BUSY, SQLITE_LOCKED
        {
            throw new DecisionStoreException($"{RelativePath} is in use by another program. Try again.", error);
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException or FormatException)
        {
            throw new DecisionStoreException(
                $"{RelativePath} cannot be {action}. Check that it is not damaged and its access permissions.", error);
        }
    }
}
