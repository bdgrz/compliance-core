using Badger.Tests.Testing;
using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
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
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Handlers;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class RecordExaminationOutcomeHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 18, 17, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldRecordAuditorOutcomeGivenExactDeliveredPackageAndAvailableReport()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        var package = await SeedDeliveredPackageAsync(fixture, packageId);
        var artifactId = await SeedReportArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);
        var request = Request(fixture, packageId, artifactId);
        var handler = Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)));

        // Act
        var result = await handler.HandleAsync(Context(fixture.UserId, request),
            CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new AuditOutcome(fixture.TenantId,
            fixture.ProgramId, request.OutcomeId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var recorded = saved.Current!.Content;
        Assert.Equal(fixture.ExaminationId, recorded.ExaminationId);
        Assert.Equal("type_i", recorded.ScopeKind);
        Assert.Equal(packageId, recorded.PackageId);
        Assert.Equal(1, recorded.PackageVersion);
        Assert.Equal(package.Manifest.AuditPackageManifestId, recorded.PackageManifestId);
        Assert.Equal(package.Manifest.ManifestSha256, recorded.PackageManifestSha256);
        Assert.Equal("auditor", recorded.SourceKind);
        Assert.Equal("qualified", recorded.OutcomeCode);
        Assert.Equal("The auditor issued a qualified opinion.", recorded.OutcomeSummary);
        Assert.Equal("report-2026-09", recorded.ReportReference);
        Assert.Equal(artifactId, recorded.ReportArtifactId);
        Assert.Equal(new string('c', 64), recorded.ReportArtifactSha256);
    }

    [Fact]
    public async Task ShouldRejectUndeliveredPackageGivenAuditorOutcome()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        var baseline = await fixture.SeedBaselineAsync();
        await fixture.SeedBuiltPackageAsync(packageId, baseline);
        var request = Request(fixture, packageId, null);

        // Act
        var result = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)))
            .HandleAsync(Context(fixture.UserId, request), CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new AuditOutcome(fixture.TenantId,
            fixture.ProgramId, request.OutcomeId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Null(saved.Current);
        Assert.Equal(0, saved.Revision);
    }

    [Fact]
    public async Task ShouldRejectUnavailableReportArtifactGivenDeliveredPackage()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var artifactId = await SeedReportArtifactAsync(fixture, EvidenceInspectionOutcome.Malware);
        var request = Request(fixture, packageId, artifactId);

        // Act
        var result = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)))
            .HandleAsync(Context(fixture.UserId, request), CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new AuditOutcome(fixture.TenantId,
            fixture.ProgramId, request.OutcomeId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Null(saved.Current);
        Assert.Equal(0, saved.Revision);
    }

    [Fact]
    public async Task ShouldRejectOutcomeIssuedBeforePackageDeliveryGivenDeliveredPackage()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var request = Request(fixture, packageId, null) with
        { IssuedOn = new DateOnly(2026, 9, 30) };

        // Act
        var result = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)))
            .HandleAsync(Context(fixture.UserId, request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectFutureOutcomeDateGivenDeliveredPackage()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var request = Request(fixture, packageId, null) with
        { IssuedOn = new DateOnly(2026, 10, 19) };

        // Act
        var result = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)))
            .HandleAsync(Context(fixture.UserId, request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectPackageFromDifferentExaminationGivenAuditorOutcome()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var request = Request(fixture, packageId, null) with
        { ExaminationId = Uuid.CreateVersion4() };

        // Act
        var result = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)))
            .HandleAsync(Context(fixture.UserId, request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldTreatExactOutcomeRetryAsIdempotentGivenLaterHandlerTime()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var request = Request(fixture, packageId, null);
        var context = Context(fixture.UserId, request);
        var handler = Handler(fixture, new FixedTimeProvider(Now.AddMinutes(8)));
        Assert.True((await handler.HandleAsync(context, CancellationToken.None)).IsSuccess);

        // Act
        var retry = await Handler(fixture, new FixedTimeProvider(Now.AddMinutes(10)))
            .HandleAsync(context, CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new AuditOutcome(fixture.TenantId,
            fixture.ProgramId, request.OutcomeId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(1, saved.Revision);
        Assert.Equal(Now.AddMinutes(8), saved.Current!.RecordedAt);
    }

    [Fact]
    public async Task ShouldAnswerRetryFromRecordedOutcomeGivenReportArtifactNoLongerAvailable()
    {
        // Arrange
        await using var fixture = new AmendAuditPackageHandlerTests.Fixture();
        var packageId = Uuid.CreateVersion4();
        await SeedDeliveredPackageAsync(fixture, packageId);
        var request = Request(fixture, packageId, await SeedReportArtifactAsync(fixture, EvidenceInspectionOutcome.Clean));
        var clock = new FixedTimeProvider(Now.AddMinutes(8));
        Assert.True((await Handler(fixture, clock).HandleAsync(Context(fixture.UserId, request),
            CancellationToken.None)).IsSuccess);
        var later = new RecordExaminationOutcomeHandler(fixture.Executor, new ReaderWithoutArtifacts(fixture.Reader),
            fixture.Packages, clock);

        // Act
        var retry = await later.HandleAsync(Context(fixture.UserId, request), CancellationToken.None);
        var changed = await later.HandleAsync(Context(fixture.UserId, request with { OutcomeSummary = "Another opinion." }),
            CancellationToken.None);
        var otherActor = await later.HandleAsync(Context(Uuid.CreateVersion4(), request), CancellationToken.None);
        var saved = await fixture.Reader.HydrateAsync(new AuditOutcome(fixture.TenantId, fixture.ProgramId,
            request.OutcomeId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, otherActor.Error?.Kind);
        Assert.Equal(1, saved.Revision);
    }

    static RecordExaminationOutcomeHandler Handler(AmendAuditPackageHandlerTests.Fixture fixture,
        TimeProvider clock) => new(fixture.Executor, fixture.Reader, fixture.Packages, clock);

    static RecordExaminationOutcome Request(AmendAuditPackageHandlerTests.Fixture fixture,
        Uuid packageId, Uuid? reportArtifactId) => new(fixture.TenantId, fixture.ProgramId,
        fixture.ExaminationId, Uuid.CreateVersion4(), packageId, 1, "qualified",
        "The auditor issued a qualified opinion.", "report-2026-09", reportArtifactId,
        new DateOnly(2026, 10, 18));

    static async Task<Uuid> SeedReportArtifactAsync(
        AmendAuditPackageHandlerTests.Fixture fixture, EvidenceInspectionOutcome inspection)
    {
        var artifactId = Uuid.CreateVersion4();
        var artifact = new EvidenceArtifact(fixture.TenantId, artifactId);
        Assert.True(artifact.Register(new EvidenceArtifactContent("Issued SOC 2 report", null,
                "document", "Auditor issued report", Now.AddMinutes(5),
                new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), "confidential"),
            new string('c', 64), 512,
            ActorReference.ForMember(RbacIds.Member(fixture.TenantId, fixture.UserId), "Audit manager"),
            Now.AddMinutes(5)).IsSuccess);
        Assert.Null(artifact.RecordInspection(inspection, Now.AddMinutes(6)));
        await fixture.Writer.SaveAsync(artifact, new RequestDispatchContext(RequestActor.System));
        return artifactId;
    }

    static Cntryl.Portia.RequestContext<RecordExaminationOutcome> Context(Uuid userId,
        RecordExaminationOutcome request) => new(request,
        new RequestDispatchContext(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()),
                new Claim("email", "audit-manager@example.test")], "BdgrzSession")),
            new HttpInvocation("POST", "/v1/examinations/outcomes",
                "/v1/examinations/outcomes", "audit-outcome-test")));

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    static async Task<AuditPackageVersionView> SeedDeliveredPackageAsync(
        AmendAuditPackageHandlerTests.Fixture fixture, Uuid packageId)
    {
        var baseline = await fixture.SeedBaselineAsync();
        await fixture.SeedBuiltPackageAsync(packageId, baseline);
        var package = await fixture.ReadPackageAsync(packageId);
        var actorMemberId = RbacIds.Member(fixture.TenantId, fixture.UserId);
        Assert.Null(package.RecordValidation(package.Revision, 1, "outcome-test", [],
            actorMemberId, "Audit manager", new DateTimeOffset(2026, 10, 18, 17, 4, 0,
                TimeSpan.Zero)));
        Assert.Null(package.ApproveDisclosure(package.Revision, 1, "auditor@example.test",
            "Type I examination", "The exact package is approved for auditor delivery.",
            actorMemberId, "Audit manager", new DateTimeOffset(2026, 10, 18, 17, 5, 0,
                TimeSpan.Zero)));
        Assert.Null(package.RecordDelivery(package.Revision, 1, "auditor@example.test",
            "delivery-reference-1", actorMemberId, "Audit manager",
            new DateTimeOffset(2026, 10, 18, 17, 6, 0, TimeSpan.Zero)));
        await PackageSeeds.AppendAsync(fixture.Reader, fixture.Writer, fixture.PeriodEvents, fixture.ContentStore, package.Current!);
        return package.Current!.Versions[0];
    }
}
