using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Bunit;
using VerdictTrail.Web.Components;
using VerdictTrail.Web.Components.Pages;
using RouteData = Microsoft.AspNetCore.Components.RouteData;

namespace VerdictTrail.Web.Tests;

// Run review 23e, URL and focus
public class FocusTitleTests : BunitContext
{
    private const string FocusTheTitle = "verdictTrail.focusTitle";

    public FocusTitleTests() => JSInterop.SetupVoid(FocusTheTitle).SetVoidResult();

    private static RouteData Route<TPage>(string key) => new(typeof(TPage), new Dictionary<string, object?> { ["Key"] = key });

    [Fact]
    public void OnlyAnotherPageMovesTheFocusToItsTitle()
    {
        var view = Render<FocusTitle>(p => p.Add(v => v.RouteData, Route<RunPage>("a")));
        JSInterop.VerifyInvoke(FocusTheTitle, 1);

        // The same page moves it by itself when the run or the criterion changes.
        view.Render(p => p.Add(v => v.RouteData, Route<RunPage>("b")));
        view.Render();
        JSInterop.VerifyInvoke(FocusTheTitle, 1);

        view.Render(p => p.Add(v => v.RouteData, Route<CompareChoicePage>("b")));
        JSInterop.VerifyInvoke(FocusTheTitle, 2);
    }

    // These two of Blazor move the focus on their own, so Refresh could not keep it.
    [Fact]
    public void EveryMoveOfTheFocusGoesThroughTheScript()
    {
        using var file = new PEReader(File.OpenRead(typeof(FocusTitle).Assembly.Location));
        var code = file.GetMetadataReader();
        var used = code.MemberReferences.Select(item => code.GetString(code.GetMemberReference(item).Name))
            .Concat(code.TypeReferences.Select(item => code.GetString(code.GetTypeReference(item).Name))).ToHashSet();
        Assert.Contains("InvokeVoidAsync", used);
        Assert.DoesNotContain("FocusAsync", used);
        Assert.DoesNotContain("FocusOnNavigate", used);
    }
}
