using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Boundaries.Tests;

[Trait("Category", "WebIntegration")]
public sealed class BoundaryNativeHttpTests
{
    static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    [Fact]
    public async Task ShouldReplayOriginalUnitGivenIdentifiedHttpRevisionAfterDiscard()
    {
        // Arrange
        await using var factory = ProviderHttpMcpTests.CreateFactory();
        using var client = factory.CreateClient();
        var author = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "boundary-native-author@example.test"), CultureInfo.InvariantCulture);
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var boundary = program;
        client.DefaultRequestHeaders.Add("Tenant-Id", tenant.ToString());
        await ProgramManagementServices.SeedAsync(factory.Services, new ProgramRules(tenant, program), owner =>
        {
            Assert.Null(owner.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(tenant, author), "Author", DateTimeOffset.UtcNow));
            return Result.Success;
        });
        var createPath = $"/v1/programs/{program}/boundary";
        var content = new BoundaryContent("Original scope", "readiness", ["security"], []);

        // Act
        using var created = await client.PutAsJsonAsync(createPath, new { content }, WireJson, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(created.StatusCode == HttpStatusCode.OK, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var createReplay = await client.PutAsJsonAsync(createPath, new { content }, WireJson, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), await createReplay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var registration = JsonDocument.Parse(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var draft = registration.RootElement.GetProperty("draft_version_id").GetString();
        var draftPath = $"/v1/boundaries/{boundary}/drafts/{draft}";
        var revisionPath = $"/v1/boundary-versions/{draft}/content";
        var revision = new { command_id = Uuid.CreateVersion4(), boundary_id = boundary, expected_revision = 1, content = content with { Statement = "Revised scope" } };
        using var revised = await client.PutAsJsonAsync(revisionPath, revision, WireJson, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(revised.StatusCode == HttpStatusCode.OK, await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        using var discarded = await client.PutAsJsonAsync($"{draftPath}/discards/{Uuid.CreateVersion4()}",
            new { expected_revision = 2, rationale = "Superseded draft" }, WireJson, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(discarded.StatusCode == HttpStatusCode.OK, await discarded.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var accepted = await ProgramManagementServices.HydrateAsync(factory.Services, new SystemBoundary(tenant, boundary));
        using var replay = await client.PutAsJsonAsync(revisionPath, revision, WireJson, cancellationToken: TestContext.Current.CancellationToken);
        var current = await ProgramManagementServices.HydrateAsync(factory.Services, new SystemBoundary(tenant, boundary));

        // Assert
        Assert.Equal(HttpStatusCode.OK, createReplay.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("{}", await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await replay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(accepted.CommittedStreamPosition, current.CommittedStreamPosition);
    }
}
