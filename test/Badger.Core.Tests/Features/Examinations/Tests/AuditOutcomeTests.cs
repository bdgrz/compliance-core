using Cntryl.Portia;
using Cntryl.Portia.Testing;
using AuditOutcomeAggregate = Badger.Features.Examinations.Aggregates.AuditOutcome;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class AuditOutcomeTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid OutcomeId = Uuid.CreateVersion4();
    static readonly Uuid ExaminationId = Uuid.CreateVersion4();
    static readonly Uuid RecorderId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 17, 22, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldRecordAuditorSuppliedOutcomeWithoutInferringProductReadinessGivenDeliveredPackage()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        var content = Content();

        // Act
        var recorded = outcome.Record(content, RecorderId, "Audit manager", Now);

        // Assert
        Assert.Null(recorded);
        Assert.Equal("auditor", outcome.Current!.Content.SourceKind);
        Assert.Equal("qualified", outcome.Current!.Content.OutcomeCode);
        Assert.Equal("Auditor-supplied opinion summary", outcome.Current!.Content.OutcomeSummary);
        Assert.Equal(content.ReportArtifactSha256, outcome.Current!.Content.ReportArtifactSha256);
        Assert.Equal(content.PackageManifestSha256, outcome.Current!.Content.PackageManifestSha256);
    }

    [Fact]
    public void ShouldRejectProductCalculatedOpinionGivenOutcomeContent()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);

        // Act
        var failure = outcome.Record(Content() with { SourceKind = "product_calculated" },
            RecorderId, "Audit manager", Now);

        // Assert
        Assert.Equal(CommandFailureCode.InvalidContent,
            Assert.IsType<CommandFailure>(failure).Code);
        Assert.Equal(0, outcome.Revision);
    }

    [Fact]
    public void ShouldTreatExactOutcomeRetryAsIdempotentGivenLaterRecordingTime()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        var content = Content();
        Assert.Null(outcome.Record(content, RecorderId, "Audit manager", Now));

        // Act
        var retried = outcome.Record(content, RecorderId, "Updated display name",
            Now.AddMinutes(5));

        // Assert
        Assert.Null(retried);
        Assert.Equal(1, outcome.Revision);
        Assert.Equal(Now, outcome.Current!.RecordedAt);
        Assert.Equal("Audit manager", outcome.Current.RecordedByDisplay);
    }

    [Fact]
    public void ShouldRejectChangedOutcomeRetryGivenRecordedOutcomeIdentity()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        var content = Content();
        Assert.Null(outcome.Record(content, RecorderId, "Audit manager", Now));

        // Act
        var changed = outcome.Record(content with { OutcomeSummary = "Changed auditor opinion." },
            RecorderId, "Audit manager", Now.AddMinutes(5));

        // Assert
        Assert.Equal(CommandFailureCode.StateConflict,
            Assert.IsType<CommandFailure>(changed).Code);
        Assert.Equal(1, outcome.Revision);
        Assert.Equal(content.OutcomeSummary, outcome.Current!.Content.OutcomeSummary);
    }

    [Fact]
    public void ShouldReplayAuditorOutcomeAndExactReportBindingGivenRecordedOutcome()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        Assert.Null(outcome.Record(Content(), RecorderId, "Audit manager", Now));
        var events = new AggregateScenario<AuditOutcomeAggregate>(outcome).PendingEvents.ToArray();

        // Act
        var replay = new AggregateScenario<AuditOutcomeAggregate>(
            new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId)).Given(events).Aggregate;

        // Assert
        Assert.Equal(outcome.Current!.ContentSha256, replay.Current!.ContentSha256);
        Assert.Equal("auditor", replay.Current.Content.SourceKind);
        Assert.Equal("report-ref-2026-09", replay.Current.Content.ReportReference);
    }

    [Fact]
    public void ShouldRetainAuditorWordingExactlyGivenReceivedWhitespace()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        var content = Content() with { OutcomeSummary = "  Auditor wording\nsecond line  " };

        // Act
        var failure = outcome.Record(content, RecorderId, "Lead", Now);

        // Assert
        Assert.Null(failure);
        Assert.Equal(content.OutcomeSummary, outcome.Current!.Content.OutcomeSummary);
    }

    [Fact]
    public void ShouldRetainMemberAttributionAndReportBindingGivenAssignedAttestRecorder()
    {
        // Arrange
        var outcome = new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId);
        var content = Content() with
        {
            ReportArtifactId = Uuid.CreateVersion4(),
            ReportArtifactSha256 = new string('d', 64)
        };

        // Act
        var failure = outcome.Record(content, RecorderId, "Assigned attest staff", Now);
        var replay = new AggregateScenario<AuditOutcomeAggregate>(new AuditOutcomeAggregate(TenantId, ProgramId, OutcomeId))
            .Given(new AggregateScenario<AuditOutcomeAggregate>(outcome).PendingEvents.ToArray()).Aggregate;

        // Assert
        Assert.Null(failure);
        Assert.Equal(RecorderId, outcome.Current!.RecordedByMemberId);
        Assert.Equal("Assigned attest staff", outcome.Current.RecordedByDisplay);
        var replayed = Assert.IsType<AuditOutcomeView>(replay.Current);
        Assert.Equal(content.ReportArtifactId, replayed.Content.ReportArtifactId);
        Assert.Equal(content.ReportArtifactSha256, replayed.Content.ReportArtifactSha256);
        Assert.Equal(RecorderId, replayed.RecordedByMemberId);
    }

    static AuditOutcomeContent Content() => new(ExaminationId, "type_i",
        Uuid.CreateVersion4(), new string('a', 64), Uuid.CreateVersion4(), 1,
        Uuid.CreateVersion4(), new string('b', 64), "auditor", "qualified",
        "Auditor-supplied opinion summary", "report-ref-2026-09", Uuid.CreateVersion4(),
        new string('c', 64), new DateOnly(2026, 9, 30));
}
