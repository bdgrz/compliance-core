using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Queries;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Handlers;

public sealed class GetIdentityRecoveryOptionsHandler(
    IAggregateReader aggregates,
    IUserIdentityDirectoryReader identities,
    IUserIdentityDirectoryReadConsistency consistency,
    TimeProvider clock) : IRequestHandler<GetIdentityRecoveryOptions, IdentityRecoveryOptions>
{
    public async ValueTask<Result<IdentityRecoveryOptions>> HandleAsync(
        IRequestContext<GetIdentityRecoveryOptions> context, CancellationToken ct)
    {
        if (!EmailAddresses.TryNormalize(context.Request.EmailAddress, out var normalized))
            return Result<IdentityRecoveryOptions>.Failure(new RequestError(RequestErrorKind.Validation,
                "Enter a valid email address."));

        var address = await aggregates.HydrateAsync(new EmailAddress(normalized, Uuid.Empty, null, context.Request.ChallengeId), ct).ConfigureAwait(false);
        if (address.Owner is not { } owner)
            return Result<IdentityRecoveryOptions>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "No verified recovery address is available."));
        var proof = address.ValidateIdentityRecoveryChallenge(owner, context.Request.ChallengeId,
            context.Request.Token, clock.GetUtcNow());
        if (!proof.IsSuccess)
            return Result<IdentityRecoveryOptions>.Failure(proof.Error);

        var caughtUp = await consistency.EnsureCaughtUpAsync(ct).ConfigureAwait(false);
        if (!caughtUp.IsSuccess)
            return Result<IdentityRecoveryOptions>.Failure(caughtUp.Error);
        if (context.Request.Limit is < 1 or > 100)
            return Result<IdentityRecoveryOptions>.Failure(new RequestError(RequestErrorKind.Validation,
                "Identity recovery options limit must be between 1 and 100."));
        if (context.Request.MinimumProjectionRevision is < 0)
            return Result<IdentityRecoveryOptions>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum identity directory revision cannot be negative."));

        var snapshot = await identities.ListAsync(owner, context.Request.Limit ?? 50,
            context.Request.Cursor, ct).ConfigureAwait(false);
        if (context.Request.MinimumProjectionRevision is { } minimum && snapshot.Revision < minimum)
            return Result<IdentityRecoveryOptions>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The identity directory has not reached the requested revision. Retry the query.",
                isTransient: true));
        var options = new Page<IdentityRecoveryOption>([.. snapshot.Identities.Items.Select(identity =>
                new IdentityRecoveryOption(identity.UserIdentityId, identity.Provider)).ToArray()],
            snapshot.Identities.NextCursor);
        return Result<IdentityRecoveryOptions>.Success(
            new IdentityRecoveryOptions(snapshot.Revision, options));
    }
}
