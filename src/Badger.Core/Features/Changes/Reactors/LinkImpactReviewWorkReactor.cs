using Cntryl.Portia;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Persistence;
using Badger.Features.Changes.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Events;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Work.Commands;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Changes.Reactors;

public sealed partial class LinkImpactReviewWorkReactor(IRequestBus bus, IImmutableContentStore content)
    : IReactor, IReactorHandler<SignificantChangeImpactAssessed>
{
    public const string WorkloadName = "SignificantChangeImpactWorkLinksV2";
    public async ValueTask<Result> HandleAsync(IReactorContext<SignificantChangeImpactAssessed> context, CancellationToken ct)
    {
        var ev = context.Trigger;
        if (context.Source.Stream.Realm != ev.TenantId.ToString() ||
            context.Source.Stream != new SignificantChange(ev.TenantId, ev.Header.ProgramId, ev.SubjectId).Stream ||
            ev.Metadata.EventId == Uuid.Empty || ev.ChangeCount != 1)
            throw new InvalidOperationException("The work-link reaction requires its exact native assessment source.");
        var mutation = await content.ReadJsonAsync<SignificantChangeMutation>(ev.TenantId.ToString(), ev.Change, ct).ConfigureAwait(false);
        var view = await content.ReadJsonAsync<SignificantChangeView>(ev.TenantId.ToString(), ev.CurrentContent, ct).ConfigureAwait(false);
        if (ev.Change.Schema != SignificantChangeContentStore.ChangeSchema || ev.CurrentContent.Schema != SignificantChangeContentStore.BodySchema ||
            mutation.Kind != nameof(AssessSignificantChange) || !mutation.Changed ||
            mutation.AfterSha256 != AuthoredIntentDigest.Compute(view) || SignificantChangeContentStore.Header(view) != ev.Header ||
            view.CurrentAssessment is not { } assessment || assessment.ContentVersion != ev.Header.CurrentVersionNumber)
            throw new ImmutableContentIntegrityException("The work-link source content differs from its native exact assessment.");
        if (assessment.RelatedReviewWorkIds.Count == 0 && assessment.RelatedCorrectiveActionIds.Count == 0)
            return Result.Success;
        try
        {
            await ImpactReactionOutcomes.SendAsync(bus, new LinkImpactReviewWork(
                EffectIdentity.CommandId(ev.Metadata.EventId, "change:impact-work-links", ev.SubjectId.ToString(), null),
                ev.TenantId, ev.Header.ProgramId, ev.SubjectId, assessment.ContentVersion), context, ct).ConfigureAwait(false);
        }
        catch (ReactionCommandFailedException exception)
        {
            return Result.Failure(exception.Error);
        }
        return Result.Success;
    }
}
