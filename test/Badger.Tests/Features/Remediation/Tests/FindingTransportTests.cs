using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Remediation.Tests;

[Trait("Category", "WebIntegration")]
public sealed class FindingTransportTests
{
    const string Base = "/v1/findings/{finding_id}";

    [Fact]
    public async Task ShouldDescribeFindingRoutesAsIdentifiedPutOperationsGivenOpenApi()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var immediate = new[]
        {
            "/v1/findings/{finding_id}",
            Base + "/revisions/{command_id}",
            Base + "/acceptances/{command_id}",
            Base + "/reopenings/{command_id}",
            Base + "/corrective-actions/{action_id}/completions/{command_id}",
            "/v1/finding-closure-proposals/{command_id}",
            "/v1/finding-closure-withdrawals/{command_id}",
        };
        var accepted = new[]
        {
            "/v1/corrective-actions/{action_id}",
            "/v1/finding-closure-reviews/{command_id}",
        };

        // Act
        using var response = await client.GetAsync("/openapi/v1.json", cancellationToken: TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        var paths = document.RootElement.GetProperty("paths");
        foreach (var route in immediate)
        {
            var operation = paths.GetProperty(route).GetProperty("put");
            Assert.True(operation.TryGetProperty("requestBody", out _), route);
            Assert.True(operation.GetProperty("responses").TryGetProperty("200", out _), route);
            Assert.False(operation.GetProperty("responses").TryGetProperty("202", out _), route);
        }

        foreach (var route in accepted)
        {
            var operation = paths.GetProperty(route).GetProperty("put");
            Assert.True(operation.GetProperty("responses").TryGetProperty("202", out _), route);
            Assert.False(operation.GetProperty("responses").TryGetProperty("200", out _), route);
        }

        foreach (var retired in new[]
                 {
                     "/v1/findings", "/v1/corrective-actions", Base + "/revisions",
                     Base + "/corrective-actions", Base + "/acceptances", Base + "/closures", Base + "/reopenings",
                 })
            Assert.False(paths.TryGetProperty(retired, out var item) && item.TryGetProperty("post", out _), retired);
    }

    [Fact]
    public async Task ShouldReplayOriginalResponseAndConflictChangedIntentGivenFindingRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var lead = factory.CreateClient();
        using var reviewer = factory.CreateClient();
        var scope = await ArrangeAsync(factory, lead, reviewer);
        var findingId = Guid.NewGuid();
        var findingPath = $"/v1/findings/{findingId}";
        var raise = scope.Raise();
        var actionId = Guid.NewGuid();
        var actionPath = $"/v1/corrective-actions/{actionId}";
        var action = $$"""{"program_id":"{{scope.Program}}","finding_id":"{{findingId}}","expected_finding_revision":1,"description":"Remove access.","owner_member_id":"{{scope.OwnerMember}}","due_on":"2027-01-15"}""";
        var closePath = $"/v1/finding-closure-proposals/{Guid.NewGuid()}";
        var close = JsonSerializer.Serialize(new
        {
            program_id = scope.Program.ToString(),
            finding_id = findingId,
            expected_revision = 2,
            closure_id = Guid.NewGuid(),
            previous_proposal_revision = 0,
            terms = new
            {
                resolution_evidence = new[] { new { artifact_id = Guid.NewGuid(), content_sha256 = new string('a', 64) } },
                verification_rationale = "Verified.",
                rationale = "Closed.",
            },
        });

        // Act
        using var raised = await lead.ForTenant(scope.Tenant).PutAsync(findingPath, Json(raise), cancellationToken: TestContext.Current.CancellationToken);
        var raisedText = await raised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var raisedAgain = await lead.ForTenant(scope.Tenant).PutAsync(findingPath, Json(raise), cancellationToken: TestContext.Current.CancellationToken);
        using var changedRaise = await lead.ForTenant(scope.Tenant).PutAsync(findingPath, Json(raise.Replace("Stale access", "Other", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        using var admitted = await lead.ForTenant(scope.Tenant).PutAsync(actionPath, Json(action), cancellationToken: TestContext.Current.CancellationToken);
        var admittedText = await admitted.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var admittedAgain = await lead.ForTenant(scope.Tenant).PutAsync(actionPath, Json(action), cancellationToken: TestContext.Current.CancellationToken);
        using var changedAction = await lead.ForTenant(scope.Tenant).PutAsync(actionPath,
            Json(action.Replace("Remove access.", "Other.", StringComparison.Ordinal)), cancellationToken: TestContext.Current.CancellationToken);
        using var closeBeforeWork = await lead.ForTenant(scope.Tenant).PutAsync(closePath, Json(close), cancellationToken: TestContext.Current.CancellationToken);
        using var read = await lead.ForTenant(scope.Tenant).GetAsync($"{findingPath}?program_id={scope.Program}", cancellationToken: TestContext.Current.CancellationToken);
        using var list = await lead.ForTenant(scope.Tenant).GetAsync($"/v1/findings?program_id={scope.Program}", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, raised.StatusCode);
        Assert.Equal(raisedText, await raisedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changedRaise.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, admitted.StatusCode);
        Assert.Equal(admittedText, await admittedAgain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Accepted, admittedAgain.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, changedAction.StatusCode);
        Assert.Equal(actionId.ToString(), JsonElement.Parse(admittedText).GetProperty("operation_id").GetString());
        // The finding has no recorded action outcome, so closure is refused before admission.
        Assert.Equal(HttpStatusCode.Conflict, closeBeforeWork.StatusCode);
        using var view = JsonDocument.Parse(await read.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Single(view.RootElement.GetProperty("corrective_actions").EnumerateArray());
        Assert.Equal(0, view.RootElement.GetProperty("corrective_actions")[0].GetProperty("revision").GetInt32());
        Assert.Equal(1, JsonElement.Parse(await list.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).GetProperty("items").GetArrayLength());
        await using var services = factory.Services.CreateAsyncScope();
        var owner = await services.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(new FindingAggregate(
            Uuid.Parse(view.RootElement.GetProperty("tenant_id").GetString()!, CultureInfo.InvariantCulture),
            Uuid.Parse(view.RootElement.GetProperty("program_id").GetString()!, CultureInfo.InvariantCulture),
            Uuid.Parse(findingId.ToString(), CultureInfo.InvariantCulture)), TestContext.Current.CancellationToken);
        Assert.Equal(2, owner.Revision);
        Assert.Null(owner.PendingClosure);
        await foreach (var fact in services.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(owner.Stream, 0))
            Assert.False(fact.Event is FindingClosureProposed or FindingClosureAccepted);
    }

    static async Task<Scope> ArrangeAsync(WebApplicationFactory<Program> factory, HttpClient lead, HttpClient reviewer)
    {
        var leadUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(lead,
            $"finding-lead-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var reviewerUser = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(reviewer,
            $"finding-reviewer-{Guid.NewGuid():N}@example.com"), CultureInfo.InvariantCulture);
        var (tenant, program) = (Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var owner = RbacIds.Member(tenant, leadUser);
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, leadUser), member => member.Register());
        await ControlOperationTestSupport.SeedAsync(factory, new Member(tenant, reviewerUser), member => member.Register());
        return new Scope(tenant, program, owner);
    }

    static StringContent Json(string value) => new(value, Encoding.UTF8, "application/json");

    static WebApplicationFactory<Program> Factory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("BDGRZ_DEVELOPER_AUTH", "true");
            builder.UseSetting("Fitz:Endpoint", "ws://127.0.0.1:4090/ws");
            builder.UseSetting("Fitz:ApplicationName", "finding-tests");
            builder.ConfigureServices(services =>
            {
                InMemoryWebHost.RemoveInfrastructure(services);
                var store = new InMemoryEventStore();
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(store);
                services.AddSingleton<IDomainEventReader>(store);
                services.RemoveAll<IKvClient>();
                services.AddSingleton<IKvClient>(new InMemoryKvClient());
                services.RemoveAll<ITenantMembershipDirectoryReader>();
                services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
                services.RemoveAll<ITenantActivity>();
                services.AddSingleton<ITenantActivity, ActiveTenant>();
                services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                services.AddSingleton<IAccessGrantPermissionAuthorizer>(
                    new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true)));
                services.RemoveAll<IProgramResourceScopeResolver>();
                services.AddSingleton(ProgramManagementServices.ResourceScopes());
            });
        });

    sealed record Scope(Uuid Tenant, Uuid Program, Uuid OwnerMember)
    {
        public string Raise() => JsonSerializer.Serialize(new
        {
            program_id = Program.ToString(),
            source = new { kind = "manual", source_text = "Terminated users kept access." },
            title = "Stale access",
            description = "Two leavers retained access.",
            severity = "high",
            affected_scope = "VPN",
            owner_member_id = OwnerMember.ToString(),
            due_on = "2027-01-15",
            links = Array.Empty<object>(),
        });
    }
}
