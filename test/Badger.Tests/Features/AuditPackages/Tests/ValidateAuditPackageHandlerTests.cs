using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using static Badger.Tests.Features.AuditPackages.Tests.AmendAuditPackageHandlerTests;
using AuditPackageAggregate = Badger.Features.AuditPackages.Rules.AuditPackageRules;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditPackages.Commands;
using Badger.Features.AuditPackages.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPackages.Tests;

public sealed class ValidateAuditPackageHandlerTests
{
    [Fact]
    public async Task ShouldPassExactFrozenTypeISourceSelectionGivenBuiltPackage()
    {
        // Arrange
        await using var fixture = new Fixture();
        var baseline = await fixture.SeedBaselineAsync();
        var packageId = Uuid.CreateVersion4();
        await fixture.SeedBuiltPackageAsync(packageId, baseline);
        var command = new ValidateAuditPackage(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, packageId, 1, await fixture.ManifestRevisionAsync(packageId), "validate-exact-type-i");
        var handler = new ValidateAuditPackageHandler(fixture.RootOperation,
            new AuditPackageSourceBuilder(fixture.Examinations, fixture.Periods), fixture.ArtifactStore, fixture.ContentStore);

        // Act
        var result = await handler.HandleAsync(Fixture.Context(fixture.UserId, command),
            CancellationToken.None);
        var saved = await fixture.ReadPackageAsync(packageId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var version = Assert.Single(saved.Current!.Versions);
        Assert.Equal("validated", version.Status);
        var validation = Assert.Single(version.Validations);
        Assert.Equal("passed", validation.Status);
        Assert.Empty(validation.Findings);
    }

    [Fact]
    public async Task ShouldPersistNonOverrideableFindingGivenSelectionOutsideFrozenBaseline()
    {
        // Arrange
        await using var fixture = new Fixture();
        var baseline = await fixture.SeedBaselineAsync();
        var packageId = Uuid.CreateVersion4();
        await fixture.SeedBuiltPackageAsync(packageId, baseline, firstSourceHash: new string('d', 64));
        var command = new ValidateAuditPackage(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, packageId, 1, await fixture.ManifestRevisionAsync(packageId), "validate-source-mismatch");
        var handler = new ValidateAuditPackageHandler(fixture.RootOperation,
            new AuditPackageSourceBuilder(fixture.Examinations, fixture.Periods), fixture.ArtifactStore, fixture.ContentStore);

        // Act
        var result = await handler.HandleAsync(Fixture.Context(fixture.UserId, command),
            CancellationToken.None);
        var saved = await fixture.ReadPackageAsync(packageId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var version = Assert.Single(saved.Current!.Versions);
        Assert.Equal("validation_blocked", version.Status);
        var validation = Assert.Single(version.Validations);
        Assert.Equal("blocked", validation.Status);
        var finding = Assert.Single(validation.Findings);
        Assert.Equal("frozen_source_mismatch", finding.Code);
        Assert.True(finding.BlocksDelivery);
        Assert.False(finding.OverrideAllowed);
    }

    [Fact]
    public async Task ShouldBlockUnavailableArchiveGivenExactFrozenSourceSelection()
    {
        // Arrange
        await using var fixture = new Fixture();
        var baseline = await fixture.SeedBaselineAsync();
        var packageId = Uuid.CreateVersion4();
        await fixture.SeedBuiltPackageAsync(packageId, baseline, storeArchive: false);
        var command = new ValidateAuditPackage(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, packageId, 1, await fixture.ManifestRevisionAsync(packageId), "validate-missing-archive");
        var handler = new ValidateAuditPackageHandler(fixture.RootOperation,
            new AuditPackageSourceBuilder(fixture.Examinations, fixture.Periods), fixture.ArtifactStore, fixture.ContentStore);

        // Act
        var result = await handler.HandleAsync(Fixture.Context(fixture.UserId, command),
            CancellationToken.None);
        var saved = await fixture.ReadPackageAsync(packageId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var validation = Assert.Single(saved.Current!.Versions[0].Validations);
        Assert.Equal("blocked", validation.Status);
        Assert.Equal("archive_content_unavailable", Assert.Single(validation.Findings).Code);
    }

    [Fact]
    public async Task ShouldBlockArchiveEntryChangedAfterBuildGivenExactFrozenSourceSelection()
    {
        // Arrange
        await using var fixture = new Fixture();
        var baseline = await fixture.SeedBaselineAsync();
        var packageId = Uuid.CreateVersion4();
        await fixture.SeedBuiltPackageAsync(packageId, baseline, corruptArchiveEntry: true);
        var command = new ValidateAuditPackage(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, packageId, 1, await fixture.ManifestRevisionAsync(packageId), "validate-tampered-archive-entry");
        var handler = new ValidateAuditPackageHandler(fixture.RootOperation,
            new AuditPackageSourceBuilder(fixture.Examinations, fixture.Periods), fixture.ArtifactStore, fixture.ContentStore);

        // Act
        var result = await handler.HandleAsync(Fixture.Context(fixture.UserId, command),
            CancellationToken.None);
        var saved = await fixture.ReadPackageAsync(packageId);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var validation = Assert.Single(saved.Current!.Versions[0].Validations);
        Assert.Equal("blocked", validation.Status);
        Assert.Equal("archive_content_mismatch", Assert.Single(validation.Findings).Code);
    }

    [Fact]
    public async Task ShouldRejectSystemActorGivenPackageValidation()
    {
        // Arrange
        await using var fixture = new Fixture();
        var command = new ValidateAuditPackage(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, Uuid.CreateVersion4(), 1, await fixture.ManifestRevisionAsync(Uuid.CreateVersion4()), "validate-system-actor");
        var handler = new ValidateAuditPackageHandler(fixture.RootOperation,
            new AuditPackageSourceBuilder(fixture.Examinations, fixture.Periods), fixture.ArtifactStore, fixture.ContentStore);

        // Act
        var result = await handler.HandleAsync(Fixture.SystemContext(command),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
    }
}
