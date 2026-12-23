using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web;

/// <summary>Preferences of one visit. Scoped to the Blazor circuit, so a new visit or a reload starts over.</summary>
public sealed class ReviewSession
{
    public bool Dark { get; set; }

    /// <summary>The filters and the page of the run list.</summary>
    public RunQuery Query { get; set; } = new();

    private (string Key, ChoiceQuery Query)? choosing;

    /// <summary>The search and the page of the other runs. Only the last run that was compared keeps them.</summary>
    public ChoiceQuery Choosing(string key) => choosing is { } last && last.Key == key ? last.Query : new();

    public void KeepChoosing(string key, ChoiceQuery query) => choosing = (key, query);

    /// <summary>The evidence key of the row last opened, to return to it.</summary>
    public string? LastOpened { get; set; }

    private readonly Dictionary<string, string> unsent = [];

    /// <summary>Closing the tab would lose a reason that nobody sent.</summary>
    public bool HasUnsent => unsent.Values.Any(reason => !string.IsNullOrWhiteSpace(reason));

    /// <summary>The reason typed for one evidence file and not saved yet.</summary>
    public string Unsent(string key) => unsent.GetValueOrDefault(key, "");

    public void KeepUnsent(string key, string reason)
    {
        if (reason.Length == 0) unsent.Remove(key);
        else unsent[key] = reason;
    }

    /// <summary>A saved reason was dropped. It can happen on a screen that has nothing else to do with it.</summary>
    public event Action? Dropped;

    /// <summary>A newer text stays.</summary>
    public void DropSaved(string key, string reason)
    {
        if (Unsent(key) != reason) return;
        unsent.Remove(key);
        Dropped?.Invoke();
    }
}
