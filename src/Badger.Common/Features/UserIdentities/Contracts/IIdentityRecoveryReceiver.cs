using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
namespace Badger.Features.UserIdentities.Contracts;

/// <summary>An internal receiver command of the identity recovery process; only the system principal may send it.</summary>
public interface IIdentityRecoveryReceiver : IRequest<ReceiverOutcome>, IIdentifiedRequest
{
    /// <summary>The deterministic command id the process driver chose for this receiver step.</summary>
    Uuid CommandId { get; }

    /// <summary>The recovery challenge, which is the root operation of the process.</summary>
    Uuid ChallengeId { get; }
}
