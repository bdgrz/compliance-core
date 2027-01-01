using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Completes the original email challenge of a finished recovery. Only that challenge is completed, so a newer
///     challenge slot on the address is left exactly as it is.
/// </summary>
public sealed class CompleteEmailRecoveryChallengeHandler(IdentityRecoveryReceiverSupport support, TimeProvider clock)
    : IRequestHandler<CompleteEmailRecoveryChallenge, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<CompleteEmailRecoveryChallenge> context, CancellationToken ct)
    {
        var request = context.Request;
        var verified = await support.VerifyRecoveryFactAsync(request.Source, request, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        var intent = await support.ReadIntentAsync(request, ct).ConfigureAwait(false);
        if (!intent.IsSuccess)
            return Result<ReceiverOutcome>.Failure(intent.Error!);
        var frozen = intent.Value!;
        if (request.Target.Realm != IdentityRecoveryReceiverSupport.Realm || request.Target.Area != "email-addresses" ||
            !Uuid.TryParse(request.Target.Resource, System.Globalization.CultureInfo.InvariantCulture, out var addressId))
            return IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The command does not target an email address.");

        var provenance = IdentityRecoveryReceiverSupport.Provenance(request, nameof(CompleteEmailRecoveryChallenge),
            request.Target, frozen, verified.Value!.EventId);
        return await support.ApplyAsync(
            () => new EmailAddress(addressId, request.CommandId, nameof(CompleteEmailRecoveryChallenge), request.ChallengeId),
            address => address.Acceptance, AcceptedOperationBinding.Of(provenance),
            address => address.ClaimOf(request.ChallengeId) is { } claim && claim.OldIdentityId == frozen.OldIdentityId &&
                       claim.ReplacementIdentityId == frozen.ReplacementIdentityId && claim.Fact.UserId == frozen.AccountId
                ? default(Result<ReceiverOutcome>?)
                : IdentityRecoveryReceiverSupport.Invalid<ReceiverOutcome>("The challenge was not claimed for this recovery."),
            (EmailAddress address) => address.CompleteIdentityRecovery(provenance, request.Intent, frozen.AccountId,
                request.ChallengeId, frozen.OldIdentityId, frozen.ReplacementIdentityId, clock.GetUtcNow()),
            context, ct).ConfigureAwait(false);
    }
}
