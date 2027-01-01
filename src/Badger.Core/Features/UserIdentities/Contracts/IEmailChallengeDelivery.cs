using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.UserIdentities.Contracts;

/// <summary>Delivery boundary for a verification challenge. The domain stores only a token hash.</summary>
public interface IEmailChallengeDelivery
{
    ValueTask SendAsync(Uuid challengeId, Uuid userId, string emailAddress, string token,
        CancellationToken ct);

    ValueTask SendRecoveryAsync(Uuid challengeId, Uuid userId, string emailAddress, string token,
        CancellationToken ct);

    ValueTask SendRecoveryCompletedAsync(Uuid challengeId, Uuid userId, string emailAddress,
        CancellationToken ct);
}
