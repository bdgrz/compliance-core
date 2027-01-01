using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.ControlMappings.Models;

public sealed record CriterionNotApplicableWithdrawnChange(Uuid TenantId, Uuid ProgramId, Uuid DecisionId, long Revision,
    int VersionNumber, string Rationale, ActorReference Actor, DateTimeOffset WithdrawnAt, Uuid EditionId,
    string CriterionIdentifier, OperationProvenance Operation);
