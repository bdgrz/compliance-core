using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Controls.Commands;

/// <summary>
///     Withdraws the pending successor draft or retirement proposal at its exact revision. The
///     current approved version and every recorded decision are retained.
/// </summary>
[Discriminator("bdgrz.control.proposal.withdraw", 2)]
public sealed record WithdrawControlProposal(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long ExpectedRevision, string Rationale) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
