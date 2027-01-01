using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using DescriptionOwner = Badger.Features.SystemDescription.Aggregates.SystemDescription;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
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
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.SystemDescription.Rules;
using Badger.Features.SystemDescription.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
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
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Readers;
namespace Badger.Tests.Features.SystemDescription.Tests;

/// <summary>Explicit native source fixture publication; never a production legacy adapter or permit.</summary>
static class DescriptionSeeds
{
    public static IImmutableContentStore Content() => new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
    public static async ValueTask<DescriptionOwner> WriteAsync(IAggregateWriter writer, IImmutableContentStore content, SystemDescriptionRules source)
    {
        var owner = new DescriptionOwner(source.TenantId, source.ProgramId, source.Id);
        var rules = new SystemDescriptionRules(source.TenantId, source.ProgramId, source.Id);
        await ApplyAsync(owner, rules, source.AppliedChanges, content).ConfigureAwait(false);
        await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System)).ConfigureAwait(false);
        source.ClearPendingChanges();
        source.SourceNativeSequence = owner.NativeSequence;
        source.SourcePhysicalPosition = owner.CommittedStreamPosition;
        return owner;
    }
    public static async ValueTask<DescriptionOwner> AppendAsync(IAggregateWriter writer, IAggregateReader reader, IDomainEventReader events,
        IImmutableContentStore content, SystemDescriptionRules source)
    {
        var snapshot = await new SystemDescriptionReader(reader, events, content).ReadAsync(source.TenantId, source.ProgramId, source.Id).ConfigureAwait(false);
        await ApplyAsync(snapshot.Owner, snapshot.Rules, source.PendingChanges.ToArray(), content).ConfigureAwait(false);
        await writer.SaveAsync(snapshot.Owner, new RequestDispatchContext(RequestActor.System)).ConfigureAwait(false);
        source.ClearPendingChanges();
        source.SourceNativeSequence = snapshot.Owner.NativeSequence;
        source.SourcePhysicalPosition = snapshot.Owner.CommittedStreamPosition;
        return snapshot.Owner;
    }
    public static async ValueTask<DescriptionOwner> OwnerAsync(IImmutableContentStore content, SystemDescriptionRules source)
    {
        var owner = new DescriptionOwner(source.TenantId, source.ProgramId, source.Id);
        await ApplyAsync(owner, new SystemDescriptionRules(source.TenantId, source.ProgramId, source.Id), source.AppliedChanges, content).ConfigureAwait(false);
        return owner;
    }
    static async ValueTask ApplyAsync(DescriptionOwner owner, SystemDescriptionRules rules, IReadOnlyList<object> changes, IImmutableContentStore content)
    {
        foreach (var value in changes)
        {
            var before = rules.Read();
            rules.ClearPendingChanges();
            rules.RaiseEvent(value);
            var kind = value switch
            {
                SystemDescriptionDraftCreatedBody => nameof(CreateSystemDescriptionDraft),
                SystemDescriptionDraftRevisedBody => nameof(ReviseSystemDescriptionDraft),
                SystemDescriptionSourcesBoundBody => nameof(BindSystemDescriptionSources),
                SystemDescriptionSuccessorProposedBody => nameof(ProposeSystemDescriptionSuccessor),
                SystemDescriptionReviewedBody => nameof(ReviewSystemDescription),
                SystemDescriptionApprovedBody => nameof(ApproveSystemDescription),
                SystemDescriptionNoChangeRecordedBody => nameof(RecordSystemDescriptionNoChangeDecision),
                SystemDescriptionBoundBody => nameof(BindSystemDescriptionToExamination),
                _ => throw new InvalidOperationException("The description fixture has another mutation kind."),
            };
            var id = before.Revision == 0 ? owner.Id : Uuid.CreateVersion5(owner.Id, $"seed:{owner.NativeSequence + 1}:{kind}");
            var member = SystemDescriptionContent.Actor(value);
            var op = OwnerProvenance.For(owner, id, kind, ActorReference.ForMember(member, "Fixture actor"), owner.Id.ToString(),
                before.Revision == 0 ? null : unchecked((ulong)before.Revision), AuthoredIntentDigest.Compute(rules.Read()), SystemDescriptionContent.At(value)) with
            { FirstOwner = owner.Stream };
            var frozen = await SystemDescriptionContent.FreezeAsync(content, before, rules, kind, null, CancellationToken.None).ConfigureAwait(false);
            frozen = frozen with { SourceSnapshotContent = owner.SourceSnapshotContent };
            var response = await NativeContent.FreezeUnitAsync(content, owner.TenantId).ConfigureAwait(false);
            var first = await FirstResponses.FreezeAsync(content, owner.TenantId.ToString(), response.Response).ConfigureAwait(false);
            var result = owner.Append(SystemDescriptionFactFactory.Create(frozen, owner.NativeSequence + 1, op, first, response.Result),
                frozen, owner.NativeSequence, owner.CommittedStreamPosition);
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
    }
}
