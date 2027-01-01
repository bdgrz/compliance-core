using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.TechnologyInventory.Events;
namespace Badger.Features.UserIdentities.Contracts;

/// <summary>
///     A typed outcome of one delivery attempt of an email challenge. Outcomes are recorded by the named delivery
///     process principal only; an outcome of an attempt that a newer attempt has replaced is ignored.
/// </summary>
public interface IEmailChallengeDeliveryOutcome : IRequest, IIdentifiedRequest
{
    /// <summary>The deterministic command id of this outcome: one per source fact, effect and attempt.</summary>
    Uuid CommandId { get; }

    /// <summary>The challenge being delivered; the delivery ledger is keyed by it.</summary>
    Uuid ChallengeId { get; }

    /// <summary>The attempt the outcome reports on.</summary>
    Uuid AttemptId { get; }
}
