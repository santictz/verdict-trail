using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

// Every renderer needs these types, and they can change with a new version of Blazor. Only this test helper uses them.
#pragma warning disable BL0006

namespace VerdictTrail.Web.Tests;

/// <summary>
/// A browser on a slow connection. bUnit confirms every render at once, and what runs after a render cannot fall behind the
/// server there. Here the renders wait until <see cref="ConfirmAsync"/>. There is no markup: a test reads what the
/// components received and raises their events.
/// </summary>
internal sealed class SlowBrowser : Renderer
{
    private readonly Made made;
    private readonly Queue<TaskCompletionSource> unconfirmed = [];
    private readonly Dictionary<string, (object? Key, object? Id)> elements = [];

    public SlowBrowser(IServiceProvider services) : this(services, new Made()) { }

    private SlowBrowser(IServiceProvider services, Made made)
        : base(services, services.GetRequiredService<ILoggerFactory>(), made)
    {
        this.made = made;
        ElementReferenceContext = new WebElementReferenceContext(services.GetRequiredService<IJSRuntime>());
    }

    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    /// <summary>From now on the renders wait.</summary>
    public bool Slow { get; set; }

    /// <summary>The newest one, because another run gets another panel. Only on the dispatcher: elsewhere, a render can be half done.</summary>
    public T Find<T>() where T : IComponent
    {
        Dispatcher.AssertAccess();
        return made.Components.OfType<T>().Last();
    }

    /// <summary>Reads the screen between two renders.</summary>
    public Task<T> ReadAsync<T>(Func<T> read) => Dispatcher.InvokeAsync(read);

    public Task ShowAsync<T>(Dictionary<string, object?> parameters) where T : IComponent => Dispatcher.InvokeAsync(() =>
        RenderRootComponentAsync(AssignRootComponentId(InstantiateComponent(typeof(T))), ParameterView.FromDictionary(parameters)));

    /// <summary>Raises an event and does not wait for what it starts.</summary>
    public Task RaiseAsync(Func<Task> raise) => Dispatcher.InvokeAsync(() => { _ = raise(); });

    /// <summary>Confirms every render that waits, in order.</summary>
    public Task ConfirmAsync() => Dispatcher.InvokeAsync(() =>
    {
        Slow = false;
        while (unconfirmed.TryDequeue(out var render)) render.SetResult();
    });

    /// <summary>The key and the ID of the element that a reference points to.</summary>
    public (object? Key, object? Id) Element(ElementReference reference) => elements[reference.Id];

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch)
    {
        var frames = renderBatch.ReferenceFrames;
        (object? Key, object? Id) element = default;
        for (var index = 0; index < frames.Count; index++)
        {
            ref var frame = ref frames.Array[index];
            if (frame.FrameType == RenderTreeFrameType.Element) element = (frame.ElementKey, null);
            else if (frame is { FrameType: RenderTreeFrameType.Attribute, AttributeName: "id" }) element.Id = frame.AttributeValue;
            // The reference comes right after the attributes of its element.
            else if (frame.FrameType == RenderTreeFrameType.ElementReferenceCapture) elements[frame.ElementReferenceCaptureId] = element;
        }

        if (!Slow) return Task.CompletedTask;
        var render = new TaskCompletionSource();
        unconfirmed.Enqueue(render);
        return render.Task;
    }

    protected override void HandleException(Exception exception) => ExceptionDispatchInfo.Throw(exception);

    private sealed class Made : IComponentActivator
    {
        public List<IComponent> Components { get; } = [];

        public IComponent CreateInstance(Type componentType)
        {
            var component = (IComponent)Activator.CreateInstance(componentType)!;
            Components.Add(component);
            return component;
        }
    }
}
