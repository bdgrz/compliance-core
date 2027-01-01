using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Projections;

/// <summary>Complete transient campaign history and exact membership proof at one verified native/physical cut.</summary>
public sealed class AccessReviewCampaignHistorySnapshot
{
    readonly AccessReviewPreparedCut _cut;
    internal AccessReviewCampaignHistorySnapshot(AccessReviewCampaign owner, IReadOnlyList<DomainEvent> facts)
    {
        _cut = AccessReviewPreparedCut.Capture(owner);
        Facts = Array.AsReadOnly(facts.ToArray());
        AdmittedBatches = Array.AsReadOnly(facts.OfType<AccessReviewDecisionBatchAdmitted>().ToArray());
    }
    public IReadOnlyList<DomainEvent> Facts { get; }
    public IReadOnlyList<AccessReviewDecisionBatchAdmitted> AdmittedBatches { get; }
    public AccessReviewDecisionBatchAdmitted? AdmittedFor(Uuid id) => AdmittedBatches.SingleOrDefault(
        fact => fact.Operation.RootOperationId == id);
    public AccessReviewCampaignCompletionAccepted? AcceptedFor(Uuid id) => Facts.OfType<AccessReviewCampaignCompletionAccepted>()
        .SingleOrDefault(fact => fact.Operation.RootOperationId == id);
    public AccessReviewCampaignCompletionCanceled? CanceledFor(Uuid id) => Facts.OfType<AccessReviewCampaignCompletionCanceled>()
        .SingleOrDefault(fact => fact.Operation.RootOperationId == id);
    public bool Matches(AccessReviewCampaign owner) => _cut.Matches(owner);
}
