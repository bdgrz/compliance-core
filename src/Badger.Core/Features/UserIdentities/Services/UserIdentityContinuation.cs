using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.UserIdentities.Services;

public sealed class UserIdentityContinuation(IAggregateExecutor executor, TimeProvider? clock = null)
{
    public async ValueTask<Result<AuthenticatedUserIdentity>> ContinueAsync(
        string provider,
        string identifier,
        string? emailAddress,
        Uuid? existingUserId,
        IExecutionContext context,
        CancellationToken ct,
        bool observeProfile = false,
        string? displayName = null)
    {
        // Freeze a new account candidate once for this continuation, before aggregate preparation.
        var registrationUserId = existingUserId ?? Uuid.CreateVersion4();
        var authenticated = await executor.ExecuteAsync(
            new UserIdentity(provider, identifier),
            identity => AggregateOutcome.CommitOnSuccess(identity.IsRegistered
                ? identity.Authenticate()
                : identity.Register(registrationUserId, emailAddress)),
            context, ct).ConfigureAwait(false);
        if (!authenticated.IsSuccess || !observeProfile)
            return authenticated;

        // Registration and audits use separate append sessions. Rehydrate current authority for
        // presentation admission; audit persistence never advances its physical OCC position.
        return await executor.ExecuteAsync(new UserIdentity(provider, identifier),
            identity => AggregateOutcome.CommitOnSuccess(identity.ObserveAuthenticatedProfile(
                displayName, (clock ?? TimeProvider.System).GetUtcNow())),
            context, ct).ConfigureAwait(false);
    }
}
