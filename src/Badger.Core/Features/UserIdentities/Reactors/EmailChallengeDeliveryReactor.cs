using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Events;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Reactors;
/// <summary>
///     Starts the email challenge delivery process when a verification or identity recovery challenge is accepted on an
///     email address. The process record, with the effect payload frozen from the accepted fact, exists before the
///     source checkpoint advances; delivery itself, and every retry of it, belongs to the process.
/// </summary>
public sealed partial class EmailChallengeDeliveryReactor(ProcessRootReaction process, IImmutableContentStore content, TimeProvider clock)
    : IReactor,
      IReactorHandler<EmailChallengeIssued>,
      IReactorHandler<IdentityRecoveryChallengeIssued>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<EmailChallengeIssued> context, CancellationToken ct)
    {
        var issued = context.Trigger;
        return await (StartAsync(context, issued.Operation, issued.ChallengeId, issued.UserId, issued.ExpiresAt,
            issued.TokenKeyId, EmailChallengeDeliveryIntent.Verification, ct)).ConfigureAwait(false);
    }

    public async ValueTask<Result> HandleAsync(IReactorContext<IdentityRecoveryChallengeIssued> context, CancellationToken ct)
    {
        var issued = context.Trigger;
        return await (StartAsync(context, issued.Operation, issued.ChallengeId, issued.UserId, issued.ExpiresAt,
            issued.TokenKeyId, EmailChallengeDeliveryIntent.Recovery, ct)).ConfigureAwait(false);
    }

    async ValueTask<Result> StartAsync(IReactorContext context, OperationProvenance operation, Uuid challengeId, Uuid userId,
        DateTimeOffset expiresAt, string tokenKeyId, string purpose, CancellationToken ct)
    {
        // A challenge that expired before this reaction can never be used, so nothing is delivered for it.
        if (clock.GetUtcNow() >= expiresAt)
            return Result.Success;
        var intent = new EmailChallengeDeliveryIntent(new DurableIntentHeader(operation.RootOperationId,
            operation.Owner, operation.AffectedOwner, operation.ExpectedRevisionOwner, operation.Actor,
            operation.Episode, operation.OriginalExpectedRevision, operation.AuthoredIntentSha256,
            operation.AcceptedAt), challengeId, userId, purpose, expiresAt, tokenKeyId);
        // The content id derives from the source fact, so a replayed reaction freezes the identical intent.
        var frozen = await content.WriteJsonAsync(EmailChallengeDeliveryWorker.Realm,
            Uuid.CreateVersion5(context.Source.Event.Metadata.EventId, EmailChallengeDeliveryIntent.Schema),
            EmailChallengeDeliveryIntent.Schema, intent, ct).ConfigureAwait(false);
        await process.StartAsync(EmailChallengeDeliveryProcess.Name, context, frozen, [],
            nameof(EmailChallengeDeliveryReactor), ct).ConfigureAwait(false);
        return Result.Success;
    }
}
