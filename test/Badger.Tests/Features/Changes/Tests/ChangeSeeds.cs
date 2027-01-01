using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Persistence;
using Badger.Features.Changes.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Changes.Tests;

/// <summary>Publishes real verified native facts for rule-arranged fixture histories; never a production compatibility path.</summary>
static class ChangeSeeds
{
    public static IImmutableContentStore Content() => new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
    public static async ValueTask<SignificantChange> WriteAsync(IAggregateWriter writer, IImmutableContentStore content,
        SignificantChangeRules source)
    {
        var owner = await OwnerAsync(content, source).ConfigureAwait(false);
        await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System)).ConfigureAwait(false);
        return owner;
    }
    public static async ValueTask<SignificantChange> OwnerAsync(IImmutableContentStore content, SignificantChangeRules source)
    {
        var owner = new SignificantChange(source.TenantId, source.ProgramId, source.Id);
        var rules = new SignificantChangeRules(source.TenantId, source.ProgramId, source.Id);
        foreach (var change in source.AppliedChanges)
        {
            var before = rules.Current;
            rules.ClearPendingChanges();
            rules.RaiseEvent(change);
            var state = rules.Current!;
            var kind = change switch
            {
                SignificantChangeRecordedBody => nameof(RecordSignificantChange),
                SignificantChangeRevisedBody => nameof(ReviseSignificantChange),
                SignificantChangeImpactAssessedBody => nameof(AssessSignificantChange),
                ImpactReviewWorkLinkedBody => nameof(LinkImpactReviewWork),
                SignificantChangeSystemDescriptionDecisionRecordedBody => nameof(RecordSignificantChangeSystemDescriptionDecision),
                _ => throw new InvalidOperationException("The fixture has another rule mutation."),
            };
            var memberCommand = kind is nameof(RecordSignificantChange) or nameof(ReviseSignificantChange) or nameof(AssessSignificantChange);
            var actor = memberCommand ? ActorReference.ForMember(state.ActorMemberId, state.ActorDisplay) : ActorReference.ForSystemProcess("fixture", "fixture");
            var id = before is null ? source.Id : Uuid.CreateVersion5(source.Id, $"seed:{owner.NativeSequence + 1}:{kind}");
            var op = OwnerProvenance.For(owner, id, kind, actor, source.Id.ToString(),
                before is not null && memberCommand ? unchecked((ulong)before.Revision) : null,
                AuthoredIntentDigest.Compute(state), state.UpdatedAt) with
            { FirstOwner = owner.Stream };
            var frozen = await SignificantChangeContentStore.FreezeAsync(content, before, rules, kind, CancellationToken.None).ConfigureAwait(false);
            var response = await NativeContent.FreezeUnitAsync(content, source.TenantId).ConfigureAwait(false);
            var first = await FirstResponses.FreezeAsync(content, source.TenantId.ToString(), response.Response).ConfigureAwait(false);
            var result = owner.Append(SignificantChangeContentStore.Fact(frozen, owner.NativeSequence + 1, op, first, response.Result),
                frozen, owner.NativeSequence, owner.CommittedStreamPosition);
            if (!result.IsSuccess)
                throw new InvalidOperationException(result.Error!.Message);
        }
        return owner;
    }
}
