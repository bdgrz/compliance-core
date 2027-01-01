using Cntryl.Portia;
using Badger.Features.Changes.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Changes.Commands;

/// <summary>Copies one exact approved description or no-change decision into a change record.</summary>
[Discriminator("bdgrz.changes.record-system-description-decision", 3)]
public sealed record RecordSignificantChangeSystemDescriptionDecision(Uuid CommandId, Uuid TenantId,
    Uuid ProgramId, Uuid ChangeId, int ContentVersion, Uuid SystemDescriptionId,
    Uuid SystemDescriptionVersionId, Uuid DecisionId, string Decision, string AssessmentSha256)
    : IRequest<UnitResult>, IIdentifiedRequest, IComplianceImpactReactionRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
