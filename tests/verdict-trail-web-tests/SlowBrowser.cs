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
/// components received and raises their events. It never holds a component, because outside the dispatcher a render can be
/// half done.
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

    private bool slow;

    /// <summary>From now on the renders wait.</summary>
    public Task SlowDownAsync() => Dispatcher.InvokeAsync(() => { slow = true; });

    /// <summary>Reads the only component of a type, between two renders.</summary>
    public Task<TResult> ReadAsync<T, TResult>(Func<T, TResult> read) where T : IComponent => Dispatcher.InvokeAsync(() =>
        read(Find<T>()) is var result and not IComponent
            ? result
            : throw new InvalidOperationException("Read what the test needs. The component stays here."));

    private T Find<T>() where T : IComponent => made.Components.OfType<T>().Single();

    public Task ShowAsync<T>(Dictionary<string, object?> parameters) where T : IComponent => Dispatcher.InvokeAsync(() =>
        RenderRootComponentAsync(AssignRootComponentId(InstantiateComponent(typeof(T))), ParameterView.FromDictionary(parameters)));

    /// <summary>Raises an event and does not wait for what it starts.</summary>
    public Task RaiseAsync<T>(Func<T, Task> raise) where T : IComponent => Dispatcher.InvokeAsync(() => { _ = raise(Find<T>()); });

    /// <summary>Confirms every render that waits, in order.</summary>
    public Task ConfirmAsync() => Dispatcher.InvokeAsync(() =>
    {
        slow = false;
        while (unconfirmed.TryDequeue(out var render)) render.SetResult();
    });

    /// <summary>The key and the ID of the element that a reference points to.</summary>
    public Task<(object? Key, object? Id)> ElementAsync(ElementReference reference) =>
        Dispatcher.InvokeAsync(() => elements[reference.Id]);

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

        if (!slow) return Task.CompletedTask;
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
