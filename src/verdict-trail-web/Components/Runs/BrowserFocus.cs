using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace VerdictTrail.Web.Components.Runs;

internal static class BrowserFocus
{
    /// <summary>
    /// Moves the focus, unless the person has pressed Refresh or Retry since. Use it instead of
    /// <see cref="ElementReferenceExtensions.FocusAsync(ElementReference)"/>, which would take the focus from that button.
    /// </summary>
    /// <param name="isResult">It is what a save gave, which can also end after the press. Then it takes the focus.</param>
    public static ValueTask MoveFocusAsync(this IJSRuntime script, ElementReference target, bool isResult = false) =>
        script.InvokeVoidAsync("verdictTrail.moveFocus", target, isResult);
}
