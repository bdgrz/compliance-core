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
///     The projected state of one mapping line: <paramref name="LineId" /> is the identity of its owner stream and
///     <paramref name="PendingMappingId" /> the id of the proposal awaiting review, if any.
/// </summary>
public sealed record ControlCriterionMappingWorkState(Uuid TenantId, Uuid ProgramId, Uuid LineId, Uuid ControlId,
    Uuid ControlVersionId, Uuid EditionId, string CriterionIdentifier, string CriterionKind, long Revision,
    int LastVersionNumber, int? ActiveVersionNumber, int? PendingVersionNumber, Uuid? PendingMappingId,
    Uuid? ProposerMemberId, DateTimeOffset? ProposedAt, string State);
