using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Starts <c>FirmStaffRegistrationProcess</c> from a committed registration root fact. The process record exists
///     before the source checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class FirmStaffRegistrationReactor(ProcessRootReaction process,
    IImmutableContentStore content, ISourceFactResolver sources, IAggregateReader reader)
    : IReactor,
        IReactorHandler<FirmStaffRegistrationAccepted>
{
    public const string WorkloadName = "FirmStaffRegistrationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<FirmStaffRegistrationAccepted> context, CancellationToken ct)
    {
        await FirmStaffSource.VerifyAsync(sources, content, context.Source.Stream, context.Source.ResourceOffset,
            context.Trigger, ct).ConfigureAwait(false);
        var owner = await reader.HydrateAsync(new FirmStaffRecord(context.Trigger.Operation.RootOperationId), ct)
            .ConfigureAwait(false);
        if (owner.Accepted != context.Trigger || owner.Accepted.Metadata != context.Trigger.Metadata)
            throw new SourceFactVerificationException("The registration source differs from its authoritative root admission.");
        FirmStaffRegistrationIntent intent;
        try
        {
            intent = await FirmStaffContent.ReadIntentAsync(content, context.Trigger.Intent, ct).ConfigureAwait(false);
            FirmStaffContent.RequireIntent(owner, intent);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen registration cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        await process.StartAsync(FirmStaffEffects.ProcessName, context, context.Trigger.Intent,
            [intent.CanonicalUserId.ToString()], $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
