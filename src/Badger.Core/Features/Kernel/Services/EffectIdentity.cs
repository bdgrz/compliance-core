using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Kernel.Services;

/// <summary>Deterministic identities for effects caused by a source event.</summary>
public static class EffectIdentity
{
    /// <summary>Command id of one effect of a source event; a null episode means the initial episode.</summary>
    public static Uuid CommandId(Uuid sourceEventId, string effectKind, string target, string? episode) =>
        Uuid.CreateVersion5(sourceEventId, Encoding.UTF8.GetBytes($"{effectKind}:{target}:{episode ?? "initial"}"));
}
