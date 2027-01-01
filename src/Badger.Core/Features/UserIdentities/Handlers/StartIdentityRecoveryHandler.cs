using System.Security.Cryptography;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Starts recovery for a verified address. The challenge identity is the caller's, an exact retry replays the
///     original result and a changed address conflicts on the same logical identity. An unknown or unverified
///     address, and an address with an outstanding challenge, answer the same success without a fact, so the
///     response never reveals whether the address exists.
/// </summary>
public sealed class StartIdentityRecoveryHandler(
    NativeOperationExecutor operations,
    IAggregateReader reader,
    IEmailChallengeDeliveryLedger deliveries,
    EmailChallengeTokenKeys tokenKeys,
    IImmutableContentStore content,
    TimeProvider clock) : IRequestHandler<StartIdentityRecovery>
{
    const string CommandKind = nameof(StartIdentityRecovery);

    public async ValueTask<Result> HandleAsync(IRequestContext<StartIdentityRecovery> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.ChallengeId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A challenge id is required."));
        if (!EmailAddresses.TryNormalize(request.EmailAddress, out var normalized))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "Enter a valid email address."));

        var now = clock.GetUtcNow();
        var current = await reader.HydrateAsync(new EmailAddress(normalized, request.ChallengeId, CommandKind, request.ChallengeId), ct)
            .ConfigureAwait(false);
        var provenance = Provenance(request, normalized, current.Stream, now);
        var binding = AcceptedOperationBinding.Of(provenance);
        var decided = current.Acceptance.Decide(binding);
        // A challenge whose delivery ended in a definite failure no longer blocks a new one; the delivery process
        // owns that technical state, not the address.
        var deliveryFailed = current.CurrentRecoveryChallengeId is { } outstanding &&
                             await deliveries.ReadAsync(outstanding, ct).ConfigureAwait(false) is { IsFailed: true };
        if (decided == NativeAcceptanceDecision.None &&
            (current.Owner is null || !current.IsVerified || current.HasOutstandingRecoveryChallenge(now, deliveryFailed)))
            return Result.Success;

        var owner = current.Owner;
        var expiresAt = now.AddMinutes(15);
        var hash = string.Empty;
        if (decided == NativeAcceptanceDecision.None)
        {
            var token = tokenKeys.DeriveRecovery(tokenKeys.ActiveKeyId, request.ChallengeId, owner!.Value, normalized,
                expiresAt);
            hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        var preparation = new IdentityOwnerPreparation(current);
        var accepted = await operations.ExecuteAsync(new NativeOperation<EmailAddress>(binding,
            () => new EmailAddress(normalized, request.ChallengeId, CommandKind, request.ChallengeId),
            address => address.Acceptance,
            (address, cancel) => preparation.PrepareAsync(address,
                address.PrepareIssueRecoveryChallenge(address.Owner ?? Uuid.Empty, request.ChallengeId, hash,
                    expiresAt, now, tokenKeys.ActiveKeyId, deliveryFailed),
                bodyCancel => EmailAddressOperations.UnitResponseAsync(content, bodyCancel), cancel),
            (EmailAddress address, ImmutableContentRef frozen) => preparation.Apply(address,
                () => address.IssueRecoveryChallenge(provenance, frozen, address.Owner ?? Uuid.Empty, request.ChallengeId,
                    hash, expiresAt, now, tokenKeys.ActiveKeyId, deliveryFailed))),
            context, ct).ConfigureAwait(false);
        if (!accepted.IsSuccess)
            return accepted.Error == EmailAddress.OutstandingRecoveryChallenge
                ? Result.Success
                : Result.Failure(accepted.Error!);
        return accepted.Value switch
        {
            AcceptedAppendResult.Committed or AcceptedAppendResult.Replayed => Result.Success,
            _ => Result.Failure(AcceptedAppendResult.ConflictError),
        };
    }

    /// <summary>The provenance of an issuance; the binding of a retry is derived from it.</summary>
    static OperationProvenance Provenance(StartIdentityRecovery request, string normalizedAddress,
        EventStreamAddress owner, DateTimeOffset acceptedAt) =>
        new(request.ChallengeId, request.ChallengeId, null, CommandKind, Anonymous, owner,
            request.ChallengeId.ToString(), null,
            AuthoredIntentDigest.Compute(request with { EmailAddress = normalizedAddress }), acceptedAt, owner, owner);

    /// <summary>Recovery starts are unauthenticated by design; the verified address is the only proof.</summary>
    static ActorReference Anonymous { get; } = new("anonymous", "anonymous", "Anonymous recovery request");
}
