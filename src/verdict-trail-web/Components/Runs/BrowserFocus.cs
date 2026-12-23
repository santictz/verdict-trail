using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace VerdictTrail.Web.Components.Runs;

internal static class BrowserFocus
{
    /// <summary>
    /// Moves the focus, unless Refresh or Retry was pressed while this was on its way. Use it instead of
    /// <see cref="ElementReferenceExtensions.FocusAsync(ElementReference)"/>, which would take the focus from that button.
    /// </summary>
    public static ValueTask MoveFocusAsync(this IJSRuntime script, ElementReference target) =>
        script.InvokeVoidAsync("verdictTrail.moveFocus", target);
}
