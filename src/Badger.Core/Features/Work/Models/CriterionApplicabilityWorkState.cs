using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Work.Models;

/// <summary>
///     The projected state of one applicability line: <paramref name="LineId" /> is the identity of its owner stream
///     and <paramref name="DecisionId" /> the id of its latest proposal, which is the pending one while the state is
///     pending.
/// </summary>
public sealed record CriterionApplicabilityWorkState(Uuid TenantId, Uuid ProgramId, Uuid LineId, Uuid DecisionId,
    Uuid EditionId, string CriterionIdentifier, long Revision, int VersionNumber, Uuid ProposerMemberId,
    DateTimeOffset ProposedAt, string State);
