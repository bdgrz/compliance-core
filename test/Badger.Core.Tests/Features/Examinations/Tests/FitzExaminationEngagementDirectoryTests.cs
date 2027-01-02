using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Readers;
using Badger.Features.Examinations.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Examinations.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class FitzExaminationEngagementDirectoryTests
{
    [Fact]
    public async Task ShouldProjectLatestEngagementRevisionGivenOpenedEngagement()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var engagementId = Uuid.CreateVersion4();
        var actorMemberId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var opened = new ExaminationEngagementView(tenantId, programId, engagementId,
            "type_i", "Original Audit LLP", new DateOnly(2026, 9, 30), null,
            ["security"], boundaryId, [], "draft", 1, now, actorMemberId, "Examiner");
        var revised = opened with
        {
            AuditFirm = "Updated Audit LLP",
            Revision = 2,
            UpdatedAt = now.AddMinutes(1),
        };
        var frozen = revised with
        {
            Status = "baseline_frozen",
            Revision = 3,
            UpdatedAt = now.AddMinutes(2),
        };
        var preview = TypeIBaselinePreviewTestFactory.Create(tenantId, programId, engagementId,
            [new TypeIBaselineSourceReference("approved_boundary", boundaryId,
                Uuid.CreateVersion4(), 1, new string('b', 64))]);
        var baseline = new TypeIBaselineView(tenantId, programId, engagementId,
            Uuid.CreateVersion4(), "frozen", 1, preview.Sources, [], preview.CanonicalManifest,
            preview.ContentSha256,
            frozen.UpdatedAt, actorMemberId, "Examiner", "Confirmed", null, null, [], [], 0)
        { SourceCoverage = preview.SourceCoverage };
        var amendedPreview = TypeIBaselinePreviewTestFactory.Create(tenantId, programId, engagementId,
            [new TypeIBaselineSourceReference("approved_boundary", boundaryId,
                Uuid.CreateVersion4(), 2, new string('c', 64))]);
        var amended = baseline with
        {
            TypeIBaselineId = Uuid.CreateVersion4(),
            Status = "amended",
            Revision = 2,
            Sources = amendedPreview.Sources,
            SourceCoverage = amendedPreview.SourceCoverage,
            CanonicalManifest = amendedPreview.CanonicalManifest,
            ContentSha256 = amendedPreview.ContentSha256,
            UpdatedAt = now.AddMinutes(3),
            ActorDisplay = "Approver",
            AmendsBaselineId = baseline.TypeIBaselineId,
            AmendmentReason = "Boundary scope correction",
            ChangedRecordIds = [boundaryId],
            AmendmentDepth = 1,
        };
        var amendedEngagement = frozen with
        {
            Revision = 4,
            UpdatedAt = amended.UpdatedAt,
            ActorDisplay = amended.ActorDisplay,
        };
        await using var scenario = new ExaminationScenario();
        var rules = new ExaminationEngagementRules(tenantId, programId, engagementId);
        rules.Replay(new ExaminationEngagementRuleOpened(tenantId, opened, now));
        rules.Replay(new ExaminationEngagementRuleRevised(tenantId, revised, revised.UpdatedAt));
        rules.Replay(new ExaminationEngagementRuleFrozen(tenantId, frozen, baseline, frozen.UpdatedAt));
        rules.Replay(new ExaminationEngagementRuleAmended(tenantId, amendedEngagement, amended, amended.UpdatedAt));
        await scenario.SaveAsync(rules);
        var facts = await scenario.FactsAsync(rules);
        var frozenEvent = Assert.IsType<TypeIBaselineFrozen>(facts[2]);
        var amendedEvent = Assert.IsType<TypeIBaselineAmended>(facts[3]);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), scenario.Content);
        var identity = new CheckpointIdentity(FitzExaminationEngagementDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "examinations"));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(facts[0], TestContext.Current.CancellationToken);
            await directory.ApplyAsync(facts[1], TestContext.Current.CancellationToken);
            await directory.ApplyAsync(frozenEvent, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(frozenEvent, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(amendedEvent, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(amendedEvent, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var current = await directory.GetAsync(tenantId, engagementId, TestContext.Current.CancellationToken);
        var otherTenant = await directory.GetAsync(Uuid.CreateVersion4(), engagementId, TestContext.Current.CancellationToken);
        var frozenBaseline = await directory.GetBaselineAsync(tenantId, engagementId, baseline.TypeIBaselineId, TestContext.Current.CancellationToken);
        var amendedBaseline = await directory.GetBaselineAsync(tenantId, engagementId, amended.TypeIBaselineId, TestContext.Current.CancellationToken);
        var otherTenantBaseline = await directory.GetBaselineAsync(Uuid.CreateVersion4(), engagementId,
            baseline.TypeIBaselineId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("Updated Audit LLP", current?.AuditFirm);
        Assert.Equal("baseline_frozen", current?.Status);
        Assert.Equal(4, current?.Revision);
        Assert.Null(otherTenant);
        Assert.Equal("frozen", frozenBaseline?.Status);
        Assert.Equal(0, frozenBaseline?.AmendmentDepth);
        Assert.Equal("amended", amendedBaseline?.Status);
        Assert.Equal(baseline.TypeIBaselineId, amendedBaseline?.AmendsBaselineId);
        Assert.Null(otherTenantBaseline);

        var malformedEvent = await ExaminationScenario.ReplaceStateAsync(scenario.Content, amendedEvent,
            new ExaminationEngagementState(amendedEngagement, null));
        await using (var invalidBatch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                directory.ApplyAsync(malformedEvent, TestContext.Current.CancellationToken).AsTask());

        var conflictingBaseline = baseline with { ConfirmationRationale = "Different rationale" };
        var conflictingEvent = await ExaminationScenario.ReplaceStateAsync(scenario.Content, frozenEvent,
            new ExaminationEngagementState(frozen, conflictingBaseline));
        await using var conflictBatch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            directory.ApplyAsync(conflictingEvent, TestContext.Current.CancellationToken).AsTask());
    }
    [Theory]
    [InlineData(11, 0)]
    [InlineData(1, 200)]
    public async Task ShouldProjectEveryCommittedAmendmentGivenDeepLineageOrLargeChange(int amendments, int controls)
    {
        // Arrange
        await using var scenario = new ExaminationScenario();
        var tenantId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        var rules = new ExaminationEngagementRules(tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        Assert.Null(rules.Create(new ExaminationEngagementContent("type_i", "Audit LLP", new DateOnly(2026, 9, 30),
            null, ["security"], boundaryId, []), actorId, "Examiner", now));
        var preview = Preview(1);
        Assert.Null(rules.FreezeBaseline(1, Uuid.CreateVersion4(), preview, "Confirmed exact sources", actorId,
            "Examiner", now.AddMinutes(1)));
        for (var version = 2; version <= amendments + 1; version++)
        {
            var next = Preview(version);
            var changed = preview.Sources.Concat(next.Sources).Select(static source => source.RecordId).Distinct().ToArray();
            Assert.Null(rules.AmendBaseline(rules.Revision, Uuid.CreateVersion4(), next, changed, [],
                $"Amend exact source {version}", actorId, "Examiner", now.AddMinutes(version)));
            preview = next;
        }
        await scenario.SaveAsync(rules);
        var facts = await scenario.FactsAsync(rules);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), scenario.Content);
        var identity = new CheckpointIdentity(FitzExaminationEngagementDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "examinations"));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
                         ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var fact in facts)
                await directory.ApplyAsync(fact, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var latest = await directory.GetBaselineAsync(tenantId, rules.Id, rules.Baseline!.TypeIBaselineId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(amendments, latest?.AmendmentDepth);
        Assert.Equal((controls * 2) + 1, latest?.ChangedRecordIds.Count);
        TypeIBaselinePreview Preview(int version) => TypeIBaselinePreviewTestFactory.Create(tenantId,
            rules.Current!.ProgramId, rules.Id, [new TypeIBaselineSourceReference("approved_boundary", boundaryId,
                Uuid.CreateVersion4(), version, new string('a', 64)),
                .. Enumerable.Range(0, controls).Select(_ => new TypeIBaselineSourceReference("control",
                    Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1, new string('b', 64)))]);
    }
}
