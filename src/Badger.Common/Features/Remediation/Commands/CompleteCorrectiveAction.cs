using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Remediation.Commands;

/// <summary>
///     The action owner, or a program manager, records the completed corrective work on the action's own owner.
///     <paramref name="ExpectedRevision" /> is the revision of the corrective action, not of the finding.
/// </summary>
[Discriminator("bdgrz.finding.corrective_action.complete", 2)]
public sealed record CompleteCorrectiveAction(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, Uuid ActionId, string ResolutionNotes,
    IReadOnlyList<EvidenceReference> Evidence)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest,
        ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
