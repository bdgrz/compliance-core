using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Withdraws the current tentative proposal of one staff member from an open draft engagement.</summary>
sealed class WithdrawServiceEngagementStaffProposalHandler(ServiceEngagementCommands commands)
    : IRequestHandler<WithdrawServiceEngagementStaffProposal, ServiceEngagementView>
{
    public ValueTask<Result<ServiceEngagementView>> HandleAsync(
        IRequestContext<WithdrawServiceEngagementStaffProposal> context, CancellationToken ct) =>
        commands.WithdrawAsync(context, ct);
}
