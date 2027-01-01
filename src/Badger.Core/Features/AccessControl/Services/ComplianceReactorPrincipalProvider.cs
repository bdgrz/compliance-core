using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
namespace Badger.Features.AccessControl.Services;

/// <summary>Attributes each reactor's effects to its stable registered workload name.</summary>
sealed class ComplianceReactorPrincipalProvider : IReactorPrincipalProvider
{
    public ClaimsPrincipal GetPrincipal(string reactorName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reactorName);
        return RequestActor.CreateSystem($"reactor:{reactorName}", "bdgrz.system");
    }
}
