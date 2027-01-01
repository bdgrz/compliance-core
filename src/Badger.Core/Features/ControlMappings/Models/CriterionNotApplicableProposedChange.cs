using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.ControlMappings.Models;

public sealed record CriterionNotApplicableProposedChange(Uuid TenantId, Uuid ProgramId, Uuid DecisionId, long Revision,
    int VersionNumber, Uuid EditionId, string CriterionIdentifier, string Rationale, Uuid ProposerMemberId,
    ActorReference Actor, DateTimeOffset ProposedAt, OperationProvenance Operation);
