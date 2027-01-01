using Cntryl.Fitz;
using Cntryl.Fitz.Extensions;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class FitzTenantDirectoryReaderTests
{
    [Fact]
    public async Task ShouldReturnStoredTenantGivenMatchingId()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        await SeedAsync(client, tenantId, "Acme", "acme");
        var reader = new FitzTenantDirectoryReader(client);

        // Act
        var tenant = await reader.GetAsync(tenantId, CancellationToken.None);

        // Assert
        Assert.NotNull(tenant);
        Assert.Equal("Acme", tenant.Name);
        Assert.Equal("acme", tenant.Slug);
    }

    [Fact]
    public async Task ShouldReturnNullGivenNoSuchTenant()
    {
        // Arrange
        var reader = new FitzTenantDirectoryReader(new InMemoryKvClient());

        // Act
        var tenant = await reader.GetAsync(Uuid.CreateVersion4(), CancellationToken.None);

        // Assert
        Assert.Null(tenant);
    }

    [Fact]
    public async Task ShouldProjectActiveTenantWithoutOperatorOrInvitationGivenVerifiedCreator()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants"));

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantRegistered(tenantId, creatorId, "Acme", "acme",
                "Acme LLC", CreatorIsAdministrator: true, ActivationRequired: true), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Confirmed(tenantId, "acme"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantActivated(tenantId, creatorId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        var tenant = await repository.GetAsync(tenantId, TestContext.Current.CancellationToken);
        Assert.NotNull(tenant);
        Assert.Equal("active", tenant.Status);
        Assert.Null(tenant.OperatorUserId);
        Assert.False(tenant.RequiresInvitation);
    }

    [Fact]
    public async Task ShouldProjectLifecycleGivenSuspensionAndReactivation()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        var operatorId = Uuid.CreateVersion4();
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants"));

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantRegistered(tenantId, operatorId, "Acme", "acme"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Confirmed(tenantId, "acme"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantSuspended(tenantId, operatorId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal("suspended", (await repository.GetAsync(tenantId, TestContext.Current.CancellationToken))?.Status);

        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantReactivated(tenantId, operatorId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        Assert.Equal("active", (await repository.GetAsync(tenantId, TestContext.Current.CancellationToken))?.Status);
    }

    [Fact]
    public async Task ShouldKeepCreatorProvisioningUntilActivationGivenConfirmedSlug()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory",
            EventStreamPattern.ForPattern("bdgrz", "tenants"));

        // Act
        await using (var batch = await repository.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantRegistered(tenantId, creatorId,
                "Acme", "acme", CreatorIsAdministrator: true, ActivationRequired: true), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Confirmed(tenantId, "acme"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Equal("provisioning", (await repository.GetAsync(tenantId, TestContext.Current.CancellationToken))?.Status);

        await using (var batch = await repository.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantActivated(tenantId, creatorId), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        Assert.Equal("active", (await repository.GetAsync(tenantId, TestContext.Current.CancellationToken))?.Status);
    }

    [Fact]
    public async Task ShouldPageAllTenantLifecycleStatesGivenPrimaryDirectory()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants"));
        var operatorId = Uuid.CreateVersion4();
        var provisioningId = Uuid.CreateVersion4();
        var activeId = Uuid.CreateVersion4();
        var suspendedId = Uuid.CreateVersion4();
        var rejectedId = Uuid.CreateVersion4();
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantRegistered(provisioningId, operatorId,
                "Provisioning", "provisioning", FirstAdministratorEmail: "admin@example.com"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantRegistered(activeId, operatorId, "Active", "active"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Confirmed(activeId, "active"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantRegistered(suspendedId, operatorId, "Suspended", "suspended"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Confirmed(suspendedId, "suspended"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantSuspended(suspendedId, operatorId), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantRegistered(rejectedId, operatorId, "Rejected", "rejected"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Rejected(rejectedId, "rejected"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var seen = new List<TenantView>();
        string? cursor = null;
        do
        {
            var page = await repository.ListAsync(1, cursor, TestContext.Current.CancellationToken);
            seen.AddRange(page.Items);
            cursor = page.NextCursor;
        } while (cursor is not null);

        // Assert
        Assert.Equal(4, seen.Count);
        Assert.Equal(new[] { activeId, provisioningId, rejectedId, suspendedId }
                .OrderBy(id => id.ToString(), StringComparer.Ordinal),
            seen.Select(tenant => tenant.TenantId));
        Assert.Contains(seen, tenant => tenant.TenantId == provisioningId && tenant.Status == "provisioning");
        Assert.Contains(seen, tenant => tenant.TenantId == activeId && tenant.Status == "active");
        Assert.Contains(seen, tenant => tenant.TenantId == suspendedId && tenant.Status == "suspended");
        Assert.Contains(seen, tenant => tenant.TenantId == rejectedId && tenant.Status == "rejected");
    }

    [Fact]
    public async Task ShouldProjectProvisioningGivenRejectedInitialAddressRecovered()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        var creator = Uuid.CreateVersion4();
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants"));
        var owner = new Badger.Features.Tenants.Aggregates.Tenant(tenantId);
        var operation = TenantFacts.Provenance(owner, "ConfirmTenantSlug");

        // Act
        await using (var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await repository.ApplyAsync(new TenantRegistered(tenantId, creator, "Company", "company",
                CreatorIsAdministrator: true, ActivationRequired: true), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(TenantFacts.Rejected(tenantId, "company"), TestContext.Current.CancellationToken);
            await repository.ApplyAsync(new TenantSlugChanged(tenantId, "company", "company-next",
                operation.LogicalId, operation, TenantFacts.Response()), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var view = await repository.GetAsync(tenantId, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(view);
        Assert.Equal("company-next", view.Slug);
        Assert.Equal("provisioning", view.Status);
    }

    static async Task SeedAsync(InMemoryKvClient client, Uuid tenantId, string name, string slug)
    {
        var repository = new FitzTenantDirectoryReader(client);
        var identity = new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants"));
        await using var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        await repository.ApplyAsync(new TenantRegistered(tenantId, Uuid.CreateVersion4(), name, slug));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
