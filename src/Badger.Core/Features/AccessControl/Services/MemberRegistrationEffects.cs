using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Services;

/// <summary>Deterministic member registrations dispatched by internal reactors, so replays reuse one logical id.</summary>
static class MemberRegistrationEffects
{
    /// <summary>The registration command a source event causes for one tenant user.</summary>
    public static RegisterMember Register(Uuid sourceEventId, Uuid tenantId, Uuid userId,
        string affiliation = "client_personnel", DateOnly? membershipExpiresOn = null, IReadOnlyList<Uuid>? programIds = null) =>
        new(CommandId(sourceEventId, tenantId, userId), tenantId, userId, affiliation, membershipExpiresOn, programIds);

    /// <summary>The logical registration id, which is also the membership episode id.</summary>
    public static Uuid CommandId(Uuid sourceEventId, Uuid tenantId, Uuid userId) =>
        EffectIdentity.CommandId(sourceEventId, "member:register", $"{tenantId}:{userId}", null);
}
