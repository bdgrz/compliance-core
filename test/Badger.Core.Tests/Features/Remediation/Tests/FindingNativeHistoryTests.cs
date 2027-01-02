using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class FindingNativeHistoryTests
{
    [Fact]
    public void ShouldKeepBoundedCommandAuthorityGivenManyCanceledClosureAttempts()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var actionId = Uuid.CreateVersion4();
        var source = new FindingAggregate(tenant, program, id, actionId);
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Lead");
        var terms = new FindingRaiseTerms(new FindingSource("manual", null, null, "Original source text."),
            "Retained access", "Access survived offboarding.", "high", "VPN", Uuid.CreateVersion4(),
            new DateOnly(2026, 10, 15), actor, NativeFacts.Now, "manual", null);
        Assert.True(source.Raise(Root(id, nameof(RaiseFinding), null), terms,
            NativeFacts.Ref(FindingContent.LinksSchema), NativeFacts.Ref(), NativeFacts.Ref(), null).IsSuccess);
        Assert.True(source.AdmitAction(Root(actionId, nameof(AddCorrectiveAction), 1),
            NativeFacts.Ref(ChildAdmissionIntent.Schema), NativeFacts.Ref()).IsSuccess);
        var terminal = new NativeFactReference(new CorrectiveAction(tenant, program, id, actionId).Stream,
            Uuid.CreateVersion4(), 2);
        var report = Root(Uuid.CreateVersion5(terminal.EventId, nameof(RecordCorrectiveActionOutcome)),
            nameof(RecordCorrectiveActionOutcome), null) with
        {
            Actor = ActorReference.ForSystemProcess("report_action_outcome", "Report outcome"),
            CausationEventId = terminal.EventId,
        };
        Assert.True(source.RecordActionOutcome(report, actionId, "completed", terminal,
            NativeFacts.Ref("source-fact-locator.v1")).IsSuccess);
        var closure = Uuid.CreateVersion4();
        Assert.True(source.ProposeClosure(Root(Uuid.CreateVersion4(), nameof(ProposeFindingClosure), source.Revision), closure, 0,
            new FindingClosureTerms([new FindingClosureArtifactVersion(Uuid.CreateVersion4(), new string('b', 64))],
                "Verified removal.", "Resolution is complete."),
            new ImmutableSelectionManifest(NativeFacts.Ref(), FindingContent.AdmittedChildSchema, source.AdmittedCount,
                SelectionOrder.CanonicalKey, new string('c', 64)), NativeFacts.Ref(), NativeFacts.Ref()).IsSuccess);
        var reviewer = ActorReference.ForMember(Uuid.CreateVersion4(), "Reviewer");
        for (var index = 0; index < 128; index++)
        {
            var operation = Root(Uuid.CreateVersion4(), nameof(ReviewFindingClosure), source.Revision) with { Actor = reviewer };
            Assert.True(source.ReviewClosure(operation, closure, 1, true, null, null, NativeFacts.Ref(ClosureIntent.Schema),
                NativeFacts.Ref(), null).IsSuccess);
            var child = operation with
            {
                LogicalId = Uuid.CreateVersion4(),
                CommandKind = nameof(AbortFindingClosure),
                CausationEventId = source.PendingClosure!.Metadata.EventId,
            };
            Assert.True(source.CancelClosure(child, NativeFacts.Ref(FindingContent.FailureSchema)).IsSuccess);
        }
        var facts = new AggregateScenario<FindingAggregate>(source).PendingEvents.ToArray();

        // Act
        var owner = NativeFacts.Replay(new FindingAggregate(tenant, program, id), facts);
        var retained = typeof(FindingAggregate).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(260, owner.Revision);
        Assert.Equal(1, owner.Generation);
        Assert.Null(owner.PendingClosure);
        Assert.Null(owner.Closed);
        Assert.Equal("Original source text.", owner.Raised!.Source.SourceText);
        Assert.Equal((ulong)facts.Length, owner.Version);

        OperationProvenance Root(Uuid logical, string kind, long? expected) => FindingContent.Provenance(logical,
            kind, source.Stream, actor, expected is null ? null : (ulong)expected.Value, new string('a', 64),
            NativeFacts.Now) with
        { FirstOwner = source.Stream };
    }
}
