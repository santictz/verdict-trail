using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web;

/// <summary>Preferences of one visit. Scoped to the Blazor circuit, so a new visit or a reload starts over.</summary>
public sealed class ReviewSession
{
    public bool Dark { get; set; }

    /// <summary>The filters and the page of the run list.</summary>
    public RunQuery Query { get; set; } = new();

    /// <summary>The evidence key of the row last opened, to return to it.</summary>
    public string? LastOpened { get; set; }
}
