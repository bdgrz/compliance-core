using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Features.Work.Models;

/// <summary>Exact supplied receiver intent and server-prepared bounded authority/source at admission.</summary>
public sealed record WeeklyDigestMutationContent(string CommandKind, DeliverWeeklyWorkDigest? Delivery,
    RecordWorkDigestDelivery? Recording, ActorReference Actor, ActorAttribution OriginalActor,
    DateTimeOffset AcceptedAt, WeeklyWorkDigestHeader Before, WorkDigestDeliveryAttemptView? SelectedBefore,
    WorkDigestDeliveryAttemptView? LatestBefore, string? SuppressionReason,
    SourceFactProof<WeeklyWorkDigestScheduled>? ScheduleSource,
    SourceFactProof<WeeklyWorkDigestDeliveryRequested>? RequestSource, bool NoChange);
