using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Services;

/// <summary>The receiver names of the email challenge delivery process, as the process catalog spells them.</summary>
public static class EmailChallengeDeliveryReceivers
{
    public const string DeliverEmailChallenge = nameof(DeliverEmailChallenge);
    public const string DeliverRecoveryChallenge = nameof(DeliverRecoveryChallenge);
}
