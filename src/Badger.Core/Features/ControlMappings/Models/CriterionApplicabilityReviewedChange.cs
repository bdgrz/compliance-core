using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.ControlMappings.Models;

public sealed record CriterionApplicabilityReviewedChange(Uuid TenantId, Uuid ProgramId, Uuid DecisionId, long Revision,
    int VersionNumber, Uuid ReviewDecisionId, string Outcome, string Rationale, ActorReference Actor,
    DateTimeOffset ReviewedAt, Uuid? SeparationOfDutiesWaiverId, Uuid EditionId, string CriterionIdentifier,
    OperationProvenance Operation)
   ;
