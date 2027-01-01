using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Services;

/// <summary>One stable activation identity for one exact committed bootstrap source and target administrator.</summary>
static class TenantActivationEffects
{
    public static ActivateTenant Activate(Uuid sourceEventId, Uuid tenantId, Uuid userId, string? email = null) =>
        new(EffectIdentity.CommandId(sourceEventId, "tenant:activate", $"{tenantId}:{userId}", null), tenantId, userId, email);
}
