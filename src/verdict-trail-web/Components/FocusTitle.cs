using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using RouteData = Microsoft.AspNetCore.Components.RouteData;

namespace VerdictTrail.Web.Components;

/// <summary>
/// Moves the focus to the title when another page opens, as <c>FocusOnNavigate</c> does. That one would take the focus from
/// Refresh or Retry if it was pressed while the move was on its way.
/// </summary>
public sealed class FocusTitle : ComponentBase
{
    private Type? page;
    private bool opened;

    [Inject] private IJSRuntime Script { get; set; } = default!;
    [Parameter, EditorRequired] public RouteData RouteData { get; set; } = default!;

    protected override void OnParametersSet()
    {
        opened |= RouteData.PageType != page;
        page = RouteData.PageType;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!opened) return;
        opened = false;
        await Script.InvokeVoidAsync("verdictTrail.focusTitle");
    }
}
