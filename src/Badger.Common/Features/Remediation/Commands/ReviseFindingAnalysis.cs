using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Remediation.Models;
namespace Badger.Features.Remediation.Commands;

/// <summary>Revises the team's analysis without changing the finding's source, owner or due date.</summary>
[Discriminator("bdgrz.finding.analysis.revise", 1)]
public sealed record ReviseFindingAnalysis(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid FindingId,
    long ExpectedRevision, string Analysis, string Severity, IReadOnlyList<FindingLink> AffectedRecords)
    : IRequest<FindingView>, IControlOperationRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
