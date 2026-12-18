using Microsoft.Extensions.DependencyInjection;

namespace Reservations.Api.Tests.Faults;

/// <summary>Puts the original defect back for the VerdictTrail demo. The API itself knows nothing about it.</summary>
internal static class DemoFault
{
    private const string Variable = "VERDICT_TRAIL_DEMO_FAULT";

    public static void Apply(IServiceCollection services)
    {
        switch (Environment.GetEnvironmentVariable(Variable))
        {
            case null or "":
                break;
            case "inclusive-end":
                services.AddSingleton<IOverlapRule, InclusiveEndOverlapRule>();
                break;
            case var unknown:
                throw new InvalidOperationException($"Unknown {Variable} value '{unknown}'.");
        }
    }
}
