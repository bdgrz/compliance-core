using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
namespace Badger.Features.UserIdentities.Reactors;

public sealed partial class EmailReservationReactor(IRequestBus bus)
    : IReactor,
      IReactorHandler<UserIdentityRegistered>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<UserIdentityRegistered> context, CancellationToken ct)
    {
        if (context.Trigger.EmailAddress is not { } address)
            return Result.Success;
        // The command id is derived from the registration it reacts to, so a replayed reaction is the same command;
        // the reactor reserves as the system and does not constrain the address revision.
        var commandId = EffectIdentity.CommandId(context.Trigger.Metadata.EventId, nameof(ReserveEmail), address, null);
        var result = await bus.SendAsync(new ReserveEmail(commandId, context.Trigger.UserId, address, -1), context, ct)
            .ConfigureAwait(false);
        // A second provider identity may assert an address already owned by another user. That
        // conflict is terminal for this event; retrying it would block all later registrations. A transient
        // conflict only says the address changed while it was read, so the reservation is still owed.
        if (!result.IsSuccess && (result.Error.IsTransient || result.Error.Kind != RequestErrorKind.Conflict))
            return Result.Failure(result.Error);
        return Result.Success;
    }
}
