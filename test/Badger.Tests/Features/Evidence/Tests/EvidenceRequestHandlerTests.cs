using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Tests;
namespace Badger.Tests.Features.Evidence.Tests;

public sealed class EvidenceRequestHandlerTests
{
    const string Sha256 = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08";

    [Theory]
    [InlineData(" ", "Upload the export.", 0)]
    [InlineData("Access export", " ", 0)]
    [InlineData("Access export", "Upload the export.", -1)]
    public async Task ShouldPreserveRequestAbsenceGivenInvalidOpeningContent(string title, string instructions,
        int dueOffsetDays)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = new OpenEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, title,
            instructions, fixture.OwnerMemberId, fixture.Today.AddDays(dueOffsetDays));

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var retained = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new EvidenceRequest(fixture.TenantId, fixture.ProgramId, request.EvidenceRequestId));

        // Assert
        Assert.False(retained.IsOpened);
        Assert.Equal(0UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldReplayOpenWithoutAppendingGivenSameCommandIdentity()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = new OpenEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            "Q3 export", "Upload the export.", fixture.OwnerMemberId, fixture.Today.AddDays(7));
        var first = await fixture.AsAsync(fixture.LeadUserId, request);

        // Act
        var replay = await fixture.AsAsync(fixture.LeadUserId, request);
        await fixture.Scenario(fixture.LeadUserId).When(request with { Title = "Changed" }, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var retained = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new EvidenceRequest(fixture.TenantId, fixture.ProgramId, request.EvidenceRequestId));

        // Assert
        Assert.Equal(first, replay);
        Assert.Equal(1, retained.Revision);
        Assert.Equal(1UL, retained.CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldPreserveOpenRequestGivenEmptyCancellationRationale()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);

        // Act
        await fixture.Scenario(fixture.LeadUserId).When(new CancelEvidenceRequest(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, " "), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        var retained = await fixture.AsAsync(fixture.LeadUserId, new GetEvidenceRequest(fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId));

        // Assert
        Assert.Equal(opened, retained);
    }

    [Fact]
    public async Task ShouldOpenAndLetTheOwnerFulfilGivenAnAvailableArtifact()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);
        var artifactId = await ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);

        // Act
        var fulfilled = await fixture.AsAsync(fixture.OwnerUserId, new FulfilEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, artifactId));

        // Assert
        Assert.Equal(EvidenceRequest.Open, opened.Status);
        Assert.Equal(fixture.ControlId, opened.ControlId);
        Assert.Equal(EvidenceRequest.Fulfilled, fulfilled.Status);
        Assert.Equal(artifactId, fulfilled.ArtifactId);
        var listed = await fixture.AsAsync(fixture.LeadUserId, new ListEvidenceRequests(fixture.TenantId,
            fixture.ProgramId, EvidenceRequest.Fulfilled));
        Assert.Equal(opened.EvidenceRequestId, Assert.Single(listed.Items).EvidenceRequestId);
    }

    [Fact]
    public async Task ShouldForbidFulfilmentGivenNeitherOwnerNorManager()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);
        var artifactId = await ArtifactAsync(fixture, EvidenceInspectionOutcome.Clean);

        // Act
        var result = fixture.Scenario(fixture.ReviewerUserId).When(new FulfilEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, artifactId), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRefuseFulfilmentGivenARejectedArtifact()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);
        var artifactId = await ArtifactAsync(fixture, EvidenceInspectionOutcome.SecretDetected);

        // Act
        var result = fixture.Scenario(fixture.OwnerUserId).When(new FulfilEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, artifactId), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldRefuseFulfilmentAndPreserveOpenRequestGivenPendingInspection()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);
        var artifactId = await ArtifactAsync(fixture, null);

        // Act
        var result = fixture.Scenario(fixture.OwnerUserId).When(new FulfilEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, artifactId), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Conflict);
        var unchanged = await fixture.AsAsync(fixture.LeadUserId, new GetEvidenceRequest(fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId));
        Assert.Equal(EvidenceRequest.Open, unchanged.Status);
        Assert.Equal(opened.Revision, unchanged.Revision);
        Assert.Null(unchanged.ArtifactId);
    }

    [Fact]
    public async Task ShouldRefuseFulfilmentAndPreserveOpenRequestGivenQuarantinedArtifact()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);
        var artifactId = await ArtifactAsync(fixture, EvidenceInspectionOutcome.Malware);

        // Act
        var result = fixture.Scenario(fixture.OwnerUserId).When(new FulfilEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, artifactId), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Conflict);
        var unchanged = await fixture.AsAsync(fixture.LeadUserId, new GetEvidenceRequest(fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId));
        Assert.Equal(EvidenceRequest.Open, unchanged.Status);
        Assert.Equal(opened.Revision, unchanged.Revision);
        Assert.Null(unchanged.ArtifactId);
    }

    [Fact]
    public async Task ShouldRejectOpeningGivenAnUnknownOwner()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        // Act
        var result = fixture.Scenario(fixture.LeadUserId).When(new OpenEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, "Export", "Upload it.", Uuid.CreateVersion4(), fixture.Today.AddDays(7)), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldForbidOpeningGivenANonManager()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        // Act
        var result = fixture.Scenario(fixture.OwnerUserId).When(new OpenEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, "Export", "Upload it.", fixture.OwnerMemberId, fixture.Today.AddDays(7)), TestContext.Current.CancellationToken);

        // Assert
        await result.ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldCancelWithRationaleGivenAManager()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var opened = await OpenAsync(fixture);

        // Act
        var cancelled = await fixture.AsAsync(fixture.LeadUserId, new CancelEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId,
            fixture.ProgramId, opened.EvidenceRequestId, opened.Revision, "Superseded by the Q4 request"));

        // Assert
        Assert.Equal(EvidenceRequest.Cancelled, cancelled.Status);
        Assert.Equal("Superseded by the Q4 request", cancelled.CancellationRationale);
    }

    static Task<EvidenceRequestView> OpenAsync(OperationsFixture fixture) =>
        fixture.AsAsync(fixture.LeadUserId, new OpenEvidenceRequest(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
            "Q3 access review export", "Upload the signed review record.", fixture.OwnerMemberId,
            fixture.Today.AddDays(14), fixture.ControlId));

    static async Task<Uuid> ArtifactAsync(OperationsFixture fixture, EvidenceInspectionOutcome? outcome)
    {
        var artifactId = Uuid.CreateVersion4();
        var collector = ActorReference.ForMember(fixture.OwnerMemberId, "Owner");
        await ProgramManagementServices.SeedAsync<EvidenceArtifact, EvidenceArtifactRegistration>(fixture.Provider,
            new EvidenceArtifact(fixture.TenantId, artifactId), artifact => artifact.Register(
                new EvidenceArtifactContent("Signed review", null, "document", "Okta", DateTimeOffset.UtcNow,
                    fixture.Today, fixture.Today, "internal"), Sha256, 4, collector, DateTimeOffset.UtcNow));
        if (outcome is { } inspection)
            await ProgramManagementServices.SeedAsync(fixture.Provider, new EvidenceArtifact(fixture.TenantId, artifactId),
                artifact => artifact.RecordInspection(inspection, DateTimeOffset.UtcNow) is null
                    ? Result.Success
                    : Result.Failure(new RequestError(RequestErrorKind.Conflict, "inspection")));
        return artifactId;
    }
}
