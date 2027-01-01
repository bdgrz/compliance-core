using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessReviews.Processes;

/// <summary>Shared decisions of the bulk decision receivers: the native replay or conflict, and the closed results.</summary>
static class BulkReceiverSupport
{
    /// <summary>The closed result of a receiver whose logical id was already accepted on the owner, or null.</summary>
    public static Result<ReceiverOutcome>? Decide(NativeAcceptance acceptance, EventStreamAddress stream,
        AcceptedOperationBinding binding) => acceptance.Decide(binding) switch
        {
            NativeAcceptanceDecision.Replayed => SourceUseReceiverSupport.Replayed(NativeFactReference.Of(stream,
                acceptance.SelectedFact!)),
            NativeAcceptanceDecision.Conflict => Result<ReceiverOutcome>.Failure(AcceptedAppendResult.ConflictError),
            _ => default(Result<ReceiverOutcome>?),
        };

    public static NativeFactReference Fact(EventStreamAddress stream, DomainEvent fact) =>
        NativeFactReference.Of(stream, fact);

    /// <summary>The reference of the admission fact a bulk decision's receivers and reactors name as their source.</summary>
    public static NativeFactReference Admission(AccessReviewCampaign campaign, AccessReviewDecisionBatchAdmitted admitted) =>
        NativeFactReference.Of(campaign.Stream, admitted);
}
