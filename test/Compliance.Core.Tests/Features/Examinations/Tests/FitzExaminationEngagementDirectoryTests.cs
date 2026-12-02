using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Examinations.Models;
using Bdgrz.Compliance.Features.Examinations.Readers;
using Bdgrz.Compliance.Features.Examinations.Rules;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.Examinations.Events;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.Examinations.Tests;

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
}
