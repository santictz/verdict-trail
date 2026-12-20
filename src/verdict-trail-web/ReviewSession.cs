namespace VerdictTrail.Web;

/// <summary>Preferences of one visit. Scoped to the Blazor circuit, so a new visit or a reload starts over.</summary>
public sealed class ReviewSession
{
    public bool Dark { get; set; }
}
