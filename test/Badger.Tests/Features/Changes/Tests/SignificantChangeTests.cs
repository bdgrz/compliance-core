using Cntryl.Portia;
using Cntryl.Portia.Testing;
using SignificantChangeAggregate = Badger.Features.Changes.Rules.SignificantChangeRules;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Models;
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
using Badger.Features.Changes.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Changes.Tests;

public sealed class SignificantChangeTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid ChangeId = Uuid.CreateVersion4();
    static readonly Uuid OwnerId = Uuid.CreateVersion4();
    static readonly Uuid RecorderId = Uuid.CreateVersion4();
    static readonly Uuid AssessorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRetainCompleteChronologyGivenMoreThanThirtyTwoGovernedVersions()
    {
        // Arrange
        var change = RecordedChange();

        // Act
        for (var version = 2; version <= 40; version++)
            Assert.Null(change.Revise(change.Revision, Content() with { Title = "Governed correction " + version },
                "Correct source narrative", RecorderId, "Compliance lead", Now.AddMinutes(version)));

        // Assert
        Assert.Equal(40, change.Current!.CurrentVersionNumber);
        Assert.Equal(40, change.Current.Versions.Count);
        await using var fixture = new SignificantChangeNativeFixture();
        await ChangeSeeds.WriteAsync(fixture.Writer, fixture.Content, change);
        var snapshot = await fixture.Changes.ReadAsync(TenantId, ProgramId, ChangeId, TestContext.Current.CancellationToken);
        Assert.Equal(40, snapshot.Owner.NativeSequence);
        Assert.Equal(40, snapshot.View!.Versions.Count);
        await foreach (var source in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), "significant-changes", ChangeId.ToString()), EventCursor.Start, CancellationToken.None))
            if (!source.Event.Metadata.IsAudit)
                Assert.True(Badger.Execution.Persistence.DomainEventPayload.Size(source.Event) < Badger.Execution.Persistence.DomainEventPayload.MaximumBytes);
    }

    [Fact]
    public void ShouldRequireCorrectiveActionLinkGivenCurrentAssessmentWithoutDescriptionReview()
    {
        // Arrange
        var change = RecordedChange();
        var correctiveAction = Uuid.CreateVersion4();
        var impact = Impact("significant", [AffectedRecord("control")], changesKeyControl: true) with
        {
            RelatedCorrectiveActionIds = [correctiveAction],
        };
        Assert.Null(change.Assess(change.Revision, impact, AssessorId, "Compliance lead", Now.AddHours(1)));

        // Act
        var eligibleBeforeLink = change.Current!.PeriodCloseEligible;
        var linked = change.LinkReviewWork(change.Revision, [correctiveAction], ReviewerId, "Compliance lead", Now.AddHours(2));

        // Assert
        Assert.False(eligibleBeforeLink);
        Assert.Null(linked);
        Assert.True(change.Current!.PeriodCloseEligible);
    }

    [Fact]
    public async Task ShouldRecordCompleteGovernedReferencesGivenSourceContentExceedsEventBudget()
    {
        // Arrange
        var change = NewChange();
        var content = Content() with
        {
            AffectedSystemIds = Enumerable.Range(0, 1000).Select(index => Uuid.CreateVersion5(ChangeId, "system:" + index)).ToArray(),
            EvidenceArtifactIds = Enumerable.Range(0, 1000).Select(index => Uuid.CreateVersion5(ChangeId, "evidence:" + index)).ToArray(),
        };

        // Act
        var result = change.Record(content, RecorderId, "Compliance lead", Now);

        // Assert
        Assert.Null(result);
        Assert.Equal(1000, change.Current!.Current!.Content.AffectedSystemIds.Count);
        Assert.Equal(1000, change.Current.Current.Content.EvidenceArtifactIds.Count);
        await using var fixture = new SignificantChangeNativeFixture();
        await ChangeSeeds.WriteAsync(fixture.Writer, fixture.Content, change);
        var owner = await fixture.Reader.HydrateAsync(new Badger.Features.Changes.Aggregates.SignificantChange(TenantId, ProgramId, ChangeId), TestContext.Current.CancellationToken);
        Assert.Equal(1, owner.NativeSequence);
        await foreach (var source in fixture.Events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(), "significant-changes", ChangeId.ToString()), EventCursor.Start, CancellationToken.None))
            if (!source.Event.Metadata.IsAudit)
                Assert.True(Badger.Execution.Persistence.DomainEventPayload.Size(source.Event) < Badger.Execution.Persistence.DomainEventPayload.MaximumBytes);
        var read = await fixture.Changes.ReadAsync(TenantId, ProgramId, ChangeId, TestContext.Current.CancellationToken);
        Assert.Equal(1000, read.View!.Current!.Content.AffectedSystemIds.Count);
        Assert.Equal(1000, read.View.Current.Content.EvidenceArtifactIds.Count);
    }

    [Fact]
    public void ShouldRecordManualChangeWithoutExternalProvenanceGivenAuthorizedOwner()
    {
        // Arrange
        var change = NewChange();

        // Act
        var failure = change.Record(Content(), RecorderId, "Compliance lead", Now);

        // Assert
        Assert.Null(failure);
        Assert.Equal("recorded", change.Current!.Status);
        Assert.Null(change.Current.Current!.Content.SourceSystem);
        Assert.Null(change.Current.Current.Content.SourceIdentifier);
        Assert.Equal("confidential", change.Current.Current.Content.HandlingClass);
        Assert.Equal(OwnerId, change.Current.Current.Content.OwnerMemberId);
    }

    [Fact]
    public void ShouldRequireRuleBasedSignificanceAndAffectedRecordsGivenChangeImpactAssessment()
    {
        // Arrange
        var change = RecordedChange();

        // Act
        var contradictory = change.Assess(change.Revision, Impact("not_significant",
            [AffectedRecord("control")], changesKeyControl: true), AssessorId,
            "Compliance lead", Now.AddHours(1));
        var missingAffectedRecord = change.Assess(change.Revision, Impact("significant",
            [], changesKeyControl: true), AssessorId, "Compliance lead", Now.AddHours(1));
        var assessed = change.Assess(change.Revision, Impact("significant",
            [AffectedRecord("control")], changesKeyControl: true, requiresSystemDescriptionReview: true),
            AssessorId, "Compliance lead", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(contradictory).Code);
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(missingAffectedRecord).Code);
        Assert.Null(assessed);
        Assert.Equal("significant", change.Current!.CurrentAssessment!.Significance);
        Assert.Equal("needs_review", change.Current.CurrentAssessment.SystemDescriptionStatus);
        Assert.False(change.Current.PeriodCloseEligible);
    }

    [Fact]
    public void ShouldRequireExactReviewWorkAndSystemDescriptionDispositionGivenSignificantChange()
    {
        // Arrange
        var change = RecordedChange();
        var workId = Uuid.CreateVersion4();
        Assert.Null(change.Assess(change.Revision, Impact("significant",
            [AffectedRecord("system_description_section")], changesBoundary: true, requiresSystemDescriptionReview: true,
            relatedWorkIds: [workId]), AssessorId, "Compliance lead", Now.AddHours(1)));

        // Act
        var missingWork = change.LinkReviewWork(change.Revision, [], ReviewerId,
            "Compliance lead", Now.AddHours(2));
        var linked = change.LinkReviewWork(change.Revision, [workId], ReviewerId,
            "Compliance lead", Now.AddHours(2));
        var selfDecision = change.RecordSystemDescriptionDecision(change.Revision, "no_change",
            Uuid.CreateVersion4(), "Change does not alter the approved description", AssessorId,
            "Compliance lead", Now.AddHours(3));
        var decisionId = Uuid.CreateVersion4();
        var decided = change.RecordSystemDescriptionDecision(change.Revision, "no_change",
            decisionId, "The approved description remains accurate", ReviewerId,
            "Compliance lead", Now.AddHours(3));

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent, Assert.IsType<CommandFailure>(missingWork).Code);
        Assert.Null(linked);
        Assert.Equal(CommandFailureCode.ActorProhibited, Assert.IsType<CommandFailure>(selfDecision).Code);
        Assert.Null(decided);
        Assert.Equal("no_change", change.Current!.CurrentSystemDescriptionDecision!.Decision);
        Assert.True(change.Current.PeriodCloseEligible);
    }

    [Fact]
    public void ShouldRetainExactRelatedExceptionReferencesGivenImpactAssessment()
    {
        // Arrange
        var change = RecordedChange();
        var exceptionId = Uuid.CreateVersion4();

        // Act
        var assessed = change.Assess(change.Revision, Impact("not_significant", [],
            relatedExceptionIds: [exceptionId]), AssessorId, "Compliance lead", Now.AddHours(1));

        // Assert
        Assert.Null(assessed);
        Assert.Equal([exceptionId], change.Current!.CurrentAssessment!.RelatedExceptionIds);
    }

    [Fact]
    public void ShouldReviseAndReplayChangeChronologyGivenLaterCorrection()
    {
        // Arrange
        var change = RecordedChange();
        Assert.Null(change.Assess(change.Revision, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", Now.AddHours(1)));
        var revision = Content() with { Title = "Revised network migration" };
        Assert.Null(change.Revise(change.Revision, revision, "Corrected title", RecorderId,
            "Compliance lead", Now.AddHours(2)));
        var changes = change.AppliedChanges.ToArray();

        // Act
        var replay = NewChange();
        foreach (var mutation in changes)
            replay.Apply(mutation);

        // Assert
        Assert.Equal("recorded", replay.Current!.Status);
        Assert.Equal(2, replay.Current.CurrentVersionNumber);
        Assert.Equal("Revised network migration", replay.Current.Current!.Content.Title);
        Assert.Single(replay.Current.Assessments);
        Assert.Equal(change.Revision, replay.Current.Revision);
    }

    [Fact]
    public void ShouldRefuseSecondAssessmentGivenVersionAlreadyAssessed()
    {
        // Arrange
        var change = RecordedChange();
        Assert.Null(change.Assess(change.Revision, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", Now.AddHours(1)));
        var revision = change.Revision;
        var applied = change.AppliedChanges.Count;

        // Act
        var second = change.Assess(change.Revision, Impact("significant",
            [AffectedRecord("control")], changesKeyControl: true), AssessorId,
            "Compliance lead", Now.AddHours(2));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict, Assert.IsType<CommandFailure>(second).Code);
        Assert.Equal(revision, change.Revision);
        Assert.Equal(applied, change.AppliedChanges.Count);
        Assert.Equal("not_significant", change.Current!.CurrentAssessment!.Significance);
    }

    [Fact]
    public void ShouldAcknowledgeExactRetryWithoutNewFactGivenIdenticalAssessmentRepeated()
    {
        // Arrange
        var change = RecordedChange();
        var assessedAt = Now.AddHours(1);
        Assert.Null(change.Assess(change.Revision, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", assessedAt));
        var revision = change.Revision;
        var applied = change.AppliedChanges.Count;

        // Act
        var retry = change.Assess(1, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", assessedAt);

        // Assert
        Assert.Null(retry);
        Assert.Equal(revision, change.Revision);
        Assert.Equal(applied, change.AppliedChanges.Count);
    }

    [Fact]
    public void ShouldRefuseAssessmentGivenStaleExpectedRevision()
    {
        // Arrange
        var change = RecordedChange();
        var stale = change.Revision - 1;
        var applied = change.AppliedChanges.Count;

        // Act
        var result = change.Assess(stale, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.VersionConflict, Assert.IsType<CommandFailure>(result).Code);
        Assert.Equal(applied, change.AppliedChanges.Count);
        Assert.Null(change.Current!.CurrentAssessment);
    }

    [Fact]
    public void ShouldRefuseAssessmentGivenChangeNotRecorded()
    {
        // Arrange
        var change = NewChange();

        // Act
        var result = change.Assess(0, Impact("not_significant", [], []),
            AssessorId, "Compliance lead", Now.AddHours(1));

        // Assert
        Assert.Equal(CommandFailureCode.MissingRecord, Assert.IsType<CommandFailure>(result).Code);
        Assert.Empty(change.AppliedChanges);
    }

    static SignificantChangeAggregate NewChange() => new(TenantId, ProgramId, ChangeId);

    static SignificantChangeAggregate RecordedChange()
    {
        var change = NewChange();
        Assert.Null(change.Record(Content(), RecorderId, "Compliance lead", Now));
        return change;
    }

    static SignificantChangeContent Content() => new(null, null, null,
        "Network migration", "Move the in-scope payment service to a new subnet",
        new DateOnly(2026, 11, 1), null, OwnerId, [Uuid.CreateVersion4()], "high",
        "confidential", [Uuid.CreateVersion4()]);

    static SignificantChangeImpactContent Impact(string significance,
        IReadOnlyList<SignificantChangeAffectedRecordReference> affectedRecords,
        IReadOnlyList<Uuid> relatedWorkIds = default!,
        IReadOnlyList<Uuid> relatedExceptionIds = default!,
        bool changesBoundary = false, bool changesCommitment = false,
        bool changesKeyControl = false, bool changesInfrastructure = false,
        bool requiresSystemDescriptionReview = false) => new(significance,
        "Reviewed the change against scope and control operation",
        changesBoundary, changesCommitment, changesKeyControl, changesInfrastructure,
        ["scope", "control", "system_description"], affectedRecords,
        relatedWorkIds ?? [], [], relatedExceptionIds ?? [], [], requiresSystemDescriptionReview);

    static SignificantChangeAffectedRecordReference AffectedRecord(string recordType) => new(
        recordType, Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1);
}
