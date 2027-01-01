using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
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
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The authored closing decision a completion freezes into its closure intent.</summary>
public sealed record AccessReviewCompletionDecision(Uuid CommandId, Uuid CampaignId, long ExpectedRevision,
    string Attestation);

/// <summary>
///     What a completion pinned about one item when it was admitted: the item's own revision and the decision and
///     remediation state that satisfied the completion rules. The use is only granted while the item is exactly there.
/// </summary>
public sealed record AccessReviewItemCompletionFacts(Uuid ItemId, long Revision, Uuid DecisionId, string Decision,
    string RemediationStatus);

/// <summary>The held proof of one item recorded by the closing fact: its pin, its grant and the facts it satisfied.</summary>
public sealed record AccessReviewItemCompletionProof(Uuid ItemId, SourceUseRequirement Requirement,
    ReservationGrant Grant, AccessReviewItemCompletionFacts Facts);

/// <summary>The authoritative permanent proof mismatch that cancels a pending completion.</summary>
public sealed record AccessReviewCompletionFailure(string Reason, Uuid? ItemId, NativeFactReference? Evidence);
