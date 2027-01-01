using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Reactors;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Authorizers;
using Badger.Tests.Testing;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class SplitHostTenantE2ETests(BrokerStackFixture broker)
    : IClassFixture<BrokerStackFixture>
{
    [Fact]
    public async Task ShouldBootstrapLaterTenantGivenRejectedConcurrentSlugClaim()
    {
        // Arrange
        var applicationName = $"compliance-slug-race-{Guid.NewGuid():N}";
        await using var factory = E2EAppFactory.Create(broker, applicationName)
            .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()]))));
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
        using var creator = client;
        var email = $"creator-{Guid.NewGuid():N}@example.com";
        using (var verificationWorker = CreateActivationWorker(applicationName))
        {
            await verificationWorker.StartAsync(TestContext.Current.CancellationToken);
            var userId = await TenantInvitationTestSupport.LoginAsync(creator, email);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, creator, userId, email,
                verificationWorker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            await verificationWorker.StopAsync(TestContext.Current.CancellationToken);
        }

        var sharedSlug = $"slug-race-{Guid.NewGuid():N}"[..24];
        async Task<Uuid> RegisterAsync(string name, string slug)
        {
            using var response = await creator.PostAsJsonAsync("/api/v1/tenants", new
            {
                name,
                slug,
                legal_name = $"{name} LLC",
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var registration = await response.Content.ReadFromJsonAsync<Registration>();
            Assert.NotNull(registration);
            return Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
        }

        // The worker is stopped, so both registrations pass the preflight before either
        // slug claim runs. One claim must be rejected when processing resumes.
        // Act
        var firstId = await RegisterAsync("First Claim", sharedSlug);
        var secondId = await RegisterAsync("Second Claim", sharedSlug);
        var laterId = await RegisterAsync("Later Tenant", $"later-{Guid.NewGuid():N}"[..24]);

        using var worker = CreateActivationWorker(applicationName);
        await worker.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            bool firstActive = false, firstRejected = false, secondActive = false,
                secondRejected = false, laterActive = false;
            while (DateTimeOffset.UtcNow < deadline)
            {
                await using var scope = factory.Services.CreateAsyncScope();
                var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
                var first = await reader.HydrateAsync(new Badger.Features.Tenants.Aggregates.Tenant(firstId), Xunit.TestContext.Current.CancellationToken);
                var second = await reader.HydrateAsync(new Badger.Features.Tenants.Aggregates.Tenant(secondId), Xunit.TestContext.Current.CancellationToken);
                var later = await reader.HydrateAsync(new Badger.Features.Tenants.Aggregates.Tenant(laterId), Xunit.TestContext.Current.CancellationToken);
                firstActive = first.IsActive;
                firstRejected = !first.IsRegistered;
                secondActive = second.IsActive;
                secondRejected = !second.IsRegistered;
                laterActive = later.IsActive;
                if (laterActive &&
                    (firstActive && secondRejected || secondActive && firstRejected))
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            // Assert
            Assert.True(firstActive && secondRejected || secondActive && firstRejected,
                "Exactly one concurrent slug claimant should activate.");
            Assert.True(laterActive,
                "A rejected claim must not block RBAC bootstrap for a later tenant.");
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldKeepVerifiedTenantProvisioningUntilIndependentWorkerCompletesGrantsGivenDelayedWorker()
    {
        // Arrange
        var applicationName = $"compliance-activation-fence-{Guid.NewGuid():N}";
        await using var factory = E2EAppFactory.Create(broker, applicationName)
            .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()]))));
        var previousMode = TestHostMode.Current;
        HttpClient client;
        try
        {
            TestHostMode.Set("api");
            client = factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(previousMode);
        }
        using var creator = client;
        var email = $"creator-{Guid.NewGuid():N}@example.com";
        string? creatorId = null;

        using (var firstWorker = CreateActivationWorker(applicationName))
        {
            await firstWorker.StartAsync(TestContext.Current.CancellationToken);
            creatorId = await TenantInvitationTestSupport.LoginAsync(creator, email);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, creator, creatorId, email,
                firstWorker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            await firstWorker.StopAsync(TestContext.Current.CancellationToken);
        }

        // Act
        using var registered = await creator.PostAsJsonAsync("/api/v1/tenants", new
        {
            name = "Delayed Activation",
            slug = $"delayed-{Guid.NewGuid():N}"[..24],
            legal_name = "Delayed Activation LLC",
        }, cancellationToken: TestContext.Current.CancellationToken);
        // Assert
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
        Assert.NotNull(registration);
        var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var source = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                .HydrateAsync(new Badger.Features.Tenants.Aggregates.Tenant(tenantId), TestContext.Current.CancellationToken);
            Assert.False(source.IsActive);
        }

        var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        using (var denied = await creator.GetAsync(
                   $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken))
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);

        Assert.NotNull(creatorId);
        var activationLag = new TransientTenantAccessPermissionLag();
        activationLag.TargetUser(creatorId);
        using (var secondWorker = CreateActivationWorker(applicationName, activationLag))
        {
            await secondWorker.StartAsync(TestContext.Current.CancellationToken);
            using var activationDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            await activationLag.WaitForFirstFailureAsync(activationDeadline.Token);
            Assert.True(activationLag.FailureCount >= 1);
            activationLag.Release();
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            Tenant? view = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await creator.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    view = await response.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (view?.Status == "active")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("active", view?.Status);
            using var grant = await creator.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
            await secondWorker.StopAsync(TestContext.Current.CancellationToken);
        }

        using var replayWorker = CreateActivationWorker(applicationName);
        await replayWorker.StartAsync(TestContext.Current.CancellationToken);
        using var afterReplay = await creator.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, afterReplay.StatusCode);
        Assert.Equal("active", (await afterReplay.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken))?.Status);
        await replayWorker.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ShouldBootstrapVerifiedCreatorWithoutOperatorGivenSeparateApiAndWorker()
    {
        // Arrange: developer login supplies a session, while registration uses production authority.
        var applicationName = $"compliance-split-self-service-{Guid.NewGuid():N}";
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        using var worker = builder.Build();
        await worker.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName)
                .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                    services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()]))));
            var previousMode = TestHostMode.Current;
            HttpClient client;
            try
            {
                TestHostMode.Set("api");
                client = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using var creator = client;
            using var outsider = factory.CreateClient();
            var email = $"creator-{Guid.NewGuid():N}@example.com";
            var creatorId = await TenantInvitationTestSupport.LoginAsync(creator, email);
            var staffEmail = $"staff-{Guid.NewGuid():N}@example.com";
            var staffId = await TenantInvitationTestSupport.LoginAsync(outsider, staffEmail);
            var slug = $"self-service-{Guid.NewGuid():N}"[..24];
            var request = new
            {
                name = "Self Service",
                slug,
                legal_name = "Self Service LLC",
            };

            // Act: an unverified creator is denied; verification then permits the same account.
            using var unverified = await creator.PostAsJsonAsync("/api/v1/tenants", request, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, unverified.StatusCode);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, creator, creatorId, email,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            using var legacyInvitation = await creator.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Legacy Invitation",
                slug = $"legacy-invite-{Guid.NewGuid():N}"[..24],
                legal_name = "Legacy Invitation LLC",
                first_administrator_email = email,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, legacyInvitation.StatusCode);
            using var registered = await creator.PostAsJsonAsync("/api/v1/tenants", request, Xunit.TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
            var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            var access = HttpStatusCode.Forbidden;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await creator.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
                access = response.StatusCode;
                if (access == HttpStatusCode.OK)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(HttpStatusCode.OK, access);
            Tenant? tenant = null;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var tenantResponse = await creator.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
                Assert.Equal(HttpStatusCode.OK, tenantResponse.StatusCode);
                tenant = await tenantResponse.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                if (tenant?.Status == "active")
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("active", tenant?.Status);
            Assert.Null(tenant?.OperatorUserId);
            using var outsiderDenied = await outsider.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, outsiderDenied.StatusCode);
            Assert.False(worker.Services.GetRequiredService<MockTenantInvitationDelivery>()
                .TryGetLatest(tenantId, email, out _));
            using var openApiResponse = await creator.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
            using var openApiDocument = JsonDocument.Parse(
                await openApiResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var requestProperties = openApiDocument.RootElement.GetProperty("paths")
                .GetProperty("/api/v1/tenants").GetProperty("post")
                .GetProperty("requestBody").GetProperty("content")
                .GetProperty("application/json").GetProperty("schema")
                .GetProperty("properties");
            Assert.True(requestProperties.TryGetProperty("legal_name", out _));
            Assert.True(requestProperties.TryGetProperty("first_administrator_email", out _));

            await using var mcp = await McpScenario.ConnectAsync(creator,
                new Uri(creator.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
            _ = await mcp.When("bdgrz.tenant.register", new Dictionary<string, object?>
            {
                ["name"] = "MCP Self Service",
                ["slug"] = $"mcp-self-service-{Guid.NewGuid():N}"[..24],
                ["legal_name"] = "MCP Self Service LLC",
            }, Xunit.TestContext.Current.CancellationToken).ExpectSuccess();

            // Seed a firm-staff membership in the worker because a service-engagement
            // invitation flow is not yet part of this backend slice.
            using var secondRegistration = await creator.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Second Client",
                slug = $"second-client-{Guid.NewGuid():N}"[..24],
                legal_name = "Second Client LLC",
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, secondRegistration.StatusCode);
            var second = await secondRegistration.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(second);
            var otherTenantId = Uuid.Parse(second.TenantId, CultureInfo.InvariantCulture);
            await using (var scope = worker.Services.CreateAsyncScope())
            {
                var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
                var result = await bus.DispatchAsync(new RegisterMember(Uuid.CreateVersion4(), tenantId,
                        Uuid.Parse(staffId, CultureInfo.InvariantCulture), "firm_staff"),
                    new RequestDispatchContext(RequestActor.System), Xunit.TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess);
            }
            var memberId = RbacIds.Member(tenantId, Uuid.Parse(staffId,
                CultureInfo.InvariantCulture));
            var staffMembershipProjected = false;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await outsider.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    staffMembershipProjected = true;
                    break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.True(staffMembershipProjected);
            Uuid memberEpisodeId;
            await using (var episodeScope = worker.Services.CreateAsyncScope())
                memberEpisodeId = (await episodeScope.ServiceProvider.GetRequiredService<IAggregateReader>()
                    .HydrateAsync(Badger.Features.AccessControl.Aggregates.Member.ForVerification(tenantId, memberId), TestContext.Current.CancellationToken))
                    .MembershipEpisodeId;
            using var assigned = await creator.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}/members/{memberId}/{Uuid.CreateVersion4()}", new
            {
                member_episode_id = memberEpisodeId,
                expected_assignment_revision = 0,
                expected_assignment_generation = 0,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
            var assignmentProjected = false;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await creator.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}/members", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    assignmentProjected = document.RootElement.GetProperty("items")
                        .EnumerateArray().Any(member => member.GetProperty("member_id").GetString() ==
                            memberId.ToString());
                    if (assignmentProjected)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.True(assignmentProjected);
            using var firstDenied = await outsider.GetAsync($"/api/v1/tenants/{tenantId}/programs", Xunit.TestContext.Current.CancellationToken);
            using var secondDenied = await outsider.GetAsync($"/api/v1/tenants/{otherTenantId}/programs", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, firstDenied.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, secondDenied.StatusCode);
            await using var staffMcp = await McpScenario.ConnectAsync(outsider,
                new Uri(outsider.BaseAddress!, "/mcp"), Xunit.TestContext.Current.CancellationToken);
            _ = await staffMcp.When("bdgrz.program.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = tenantId.ToString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
            _ = await staffMcp.When("bdgrz.program.list", new Dictionary<string, object?>
            {
                ["tenant_id"] = otherTenantId.ToString(),
            }, Xunit.TestContext.Current.CancellationToken).ExpectFailure();
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldReopenVerifiedWorkspaceAndHideItFromOutsiderGivenCreatorRegistration()
    {
        // Arrange
        var applicationName = $"compliance-org-reopen-{Guid.NewGuid():N}";
        var creatorEmail = $"creator-{Guid.NewGuid():N}@example.com";
        var slug = $"reopen-{Guid.NewGuid():N}"[..24];
        using var worker = CreateActivationWorker(applicationName);
        await worker.StartAsync(TestContext.Current.CancellationToken);

        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName)
                .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                    services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()]))));
            using var creator = factory.CreateClient();
            var creatorId = await TenantInvitationTestSupport.LoginAsync(creator, creatorEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, creator, creatorId, creatorEmail,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());

            using var registered = await creator.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Reopened Organization",
                slug,
                legal_name = "Reopened Organization LLC",
            }, cancellationToken: TestContext.Current.CancellationToken);

            // Act
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
            var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
            var administratorAccess = HttpStatusCode.Forbidden;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await creator.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
                administratorAccess = response.StatusCode;
                if (administratorAccess == HttpStatusCode.OK)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }

            // Assert
            Assert.Equal(HttpStatusCode.OK, administratorAccess);
            using var reopenedCreator = factory.CreateClient();
            var reopenedCreatorId = await TenantInvitationTestSupport.LoginAsync(reopenedCreator, creatorEmail);
            Assert.Equal(creatorId, reopenedCreatorId);

            var creatorMembershipFound = false;
            var membershipStatus = HttpStatusCode.NotFound;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var memberships = await reopenedCreator.GetAsync("/api/v1/tenants/mine", TestContext.Current.CancellationToken);
                membershipStatus = memberships.StatusCode;
                if (memberships.StatusCode == HttpStatusCode.OK)
                {
                    using var document = JsonDocument.Parse(await memberships.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    creatorMembershipFound = document.RootElement.GetProperty("items").EnumerateArray()
                        .Any(item => item.GetProperty("tenant_id").GetString() == tenantId.ToString() &&
                                     item.GetProperty("slug").GetString() == slug);
                    if (creatorMembershipFound)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.True(creatorMembershipFound,
                $"Fresh creator sign-in did not list the workspace; last membership status was {membershipStatus}.");

            using var resolvedSlug = await reopenedCreator.GetAsync(
                $"/api/v1/tenant-slugs/{slug}/mine", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, resolvedSlug.StatusCode);
            using var resolution = JsonDocument.Parse(await resolvedSlug.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Equal(tenantId.ToString(), resolution.RootElement.GetProperty("tenant_id").GetString());
            Assert.Equal(slug, resolution.RootElement.GetProperty("current_slug").GetString());
            Assert.False(resolution.RootElement.GetProperty("redirect").GetBoolean());

            Tenant? tenant = null;
            var tenantStatus = HttpStatusCode.NotFound;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var reopenedTenant = await reopenedCreator.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
                tenantStatus = reopenedTenant.StatusCode;
                if (tenantStatus == HttpStatusCode.OK)
                {
                    tenant = await reopenedTenant.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (tenant?.Status == "active")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(HttpStatusCode.OK, tenantStatus);
            Assert.Equal("active", tenant?.Status);
            Assert.Equal("Reopened Organization LLC", tenant?.LegalName);

            using var outsider = factory.CreateClient();
            var outsiderEmail = $"outsider-{Guid.NewGuid():N}@example.com";
            var outsiderId = await TenantInvitationTestSupport.LoginAsync(outsider, outsiderEmail);
            Assert.NotEqual(creatorId, outsiderId);
            using var outsiderMemberships = await outsider.GetAsync("/api/v1/tenants/mine", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, outsiderMemberships.StatusCode);
            using var outsiderList = JsonDocument.Parse(await outsiderMemberships.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            Assert.Empty(outsiderList.RootElement.GetProperty("items").EnumerateArray());

            using var deniedSlug = await outsider.GetAsync($"/api/v1/tenant-slugs/{slug}/mine", Xunit.TestContext.Current.CancellationToken);
            using var deniedTenant = await outsider.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, deniedSlug.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, deniedTenant.StatusCode);
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldDeliverLaterInvitationGivenEarlierFailureAndExplicitReissue()
    {
        // Arrange
        var applicationName = $"compliance-split-direct-retry-{Guid.NewGuid():N}";
        var delivery = new FailingOnceInvitationDelivery();
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        builder.Services.AddSingleton<ITenantInvitationDelivery>(delivery);
        using var worker = builder.Build();

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient client;
            try
            {
                TestHostMode.Set("api");
                client = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using var operatorClient = client;
            await TenantInvitationTestSupport.LoginAsync(operatorClient,
                $"operator-{Guid.NewGuid():N}@example.com");
            var administratorEmail = $"administrator-{Guid.NewGuid():N}@example.com";
            using var registered = await operatorClient.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Direct Invitation Retry",
                legal_name = "Direct Invitation Retry LLC",
                slug = $"direct-retry-{Guid.NewGuid():N}"[..24],
                first_administrator_email = administratorEmail,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
            string? administratorToken = null;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline &&
                   !delivery.TryGetLatest(tenantId, administratorEmail, out administratorToken))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.NotNull(administratorToken);
            using var administratorClient = factory.CreateClient();
            var administratorId = await TenantInvitationTestSupport.LoginAsync(administratorClient,
                administratorEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, administratorClient,
                administratorId, administratorEmail,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            var administratorInvitationId = TenantInvitationIds.FirstAdministratorOf(tenantId);
            using var administratorAccepted = await administratorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{administratorInvitationId}/acceptance", new { email_address = administratorEmail, token = administratorToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, administratorAccepted.StatusCode);

            var email = $"invitee-{Guid.NewGuid():N}@example.com";
            delivery.FailureEmail = email;
            var path = $"/api/v1/tenants/{tenantId}/invitations";
            var request = new { email_address = email, affiliation = "client_personnel" };

            using var first = await operatorClient.PutAsJsonAsync($"{path}/{Uuid.CreateVersion4()}", request, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.False(factory.Services.GetRequiredService<MockTenantInvitationDelivery>()
                .TryGetLatest(tenantId, email, out _));
            InvitationPage? failedInvitation = null;
            var failureDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < failureDeadline)
            {
                using var response = await administratorClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}/member-invitations?email_address=" +
                    Uri.EscapeDataString(email), Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    failedInvitation = await response.Content.ReadFromJsonAsync<InvitationPage>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (failedInvitation?.Items.SingleOrDefault()?.DeliveryStatus == "failed")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("failed", Assert.Single(failedInvitation!.Items).DeliveryStatus);
            Assert.Equal(1, delivery.AttemptsFor(email));
            Assert.False(delivery.TryGetLatest(tenantId, email, out _));

            // The failed stream must not stall the tenant reactor's checkpoint.
            var laterEmail = $"later-{Guid.NewGuid():N}@example.com";
            using var laterInvitation = await operatorClient.PutAsJsonAsync($"{path}/{Uuid.CreateVersion4()}", new { email_address = laterEmail, affiliation = "client_personnel" }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, laterInvitation.StatusCode);
            string? laterToken = null;
            var laterDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < laterDeadline &&
                   !delivery.TryGetLatest(tenantId, laterEmail, out laterToken))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrEmpty(laterToken));

            // A recorded failure is terminal for that attempt; the operator reissues it.
            var retryInvitationId = Uuid.CreateVersion4();
            using var retry = await operatorClient.PutAsJsonAsync($"{path}/{retryInvitationId}", request, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
            string? token = null;
            var retryDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < retryDeadline &&
                   !delivery.TryGetLatest(tenantId, email, out token))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrEmpty(token));
            Assert.Equal(2, delivery.AttemptsFor(email));
            InvitationPage? deliveredInvitation = null;
            var deliveryDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deliveryDeadline)
            {
                using var response = await administratorClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}/member-invitations?email_address=" +
                    Uri.EscapeDataString(email), Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    deliveredInvitation = await response.Content.ReadFromJsonAsync<InvitationPage>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (deliveredInvitation?.Items.SingleOrDefault()?.DeliveryStatus == "delivered")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("delivered", Assert.Single(deliveredInvitation!.Items).DeliveryStatus);

            using var inviteeClient = factory.CreateClient();
            var inviteeId = await TenantInvitationTestSupport.LoginAsync(inviteeClient, email);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, inviteeClient,
                inviteeId, email,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            using var accepted = await inviteeClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{retryInvitationId}/acceptance", new { email_address = email, token }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
            Members? members = null;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await operatorClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}/members", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    members = await response.Content.ReadFromJsonAsync<Members>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (members?.Items.Count == 2)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(2, members?.Items.Count);
            Assert.Contains(members?.Items ?? [], member => member.UserId == administratorId);
            Assert.Contains(members?.Items ?? [], member => member.UserId == inviteeId);
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldRecoverInvitationGivenFirstAdministratorDeliveryFailure()
    {
        // Arrange
        var applicationName = $"compliance-split-retry-{Guid.NewGuid():N}";
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        var delivery = new FailingOnceInvitationDelivery();
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        builder.Services.AddSingleton<ITenantInvitationDelivery>(delivery);
        using var worker = builder.Build();

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient operatorClient;
            try
            {
                TestHostMode.Set("api");
                operatorClient = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using var operatorClientToDispose = operatorClient;
            using var administratorClient = factory.CreateClient();
            await TenantInvitationTestSupport.LoginAsync(operatorClient,
                $"operator-{Guid.NewGuid():N}@example.com");
            var administratorEmail = $"administrator-{Guid.NewGuid():N}@example.com";
            delivery.FailureEmail = administratorEmail;
            using var registered = await operatorClient.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Delivery Retry",
                legal_name = "Delivery Retry LLC",
                slug = $"delivery-retry-{Guid.NewGuid():N}"[..24],
                first_administrator_email = administratorEmail,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);

            var failed = false;
            var failureDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < failureDeadline)
            {
                var record = await worker.Services.GetRequiredService<ITenantInvitationDeliveryStore>().ReadAsync(tenantId, TenantInvitationIds.FirstAdministratorOf(tenantId), TestContext.Current.CancellationToken);
                failed = record?.Status == TenantInvitationDeliveryRecord.Failed;
                if (failed)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.True(failed);
            Assert.Equal(1, delivery.AttemptsFor(administratorEmail));
            var reissuedInvitationId = Uuid.CreateVersion4();
            using var reissued = await operatorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{reissuedInvitationId}", new
            {
                email_address = administratorEmail,
                affiliation = "client_personnel",
                administrator = true,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, reissued.StatusCode);
            string? invitationToken = null;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
            while (DateTimeOffset.UtcNow < deadline &&
                   !delivery.TryGetLatest(tenantId, administratorEmail, out invitationToken))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.NotNull(invitationToken);
            Assert.Equal(2, delivery.AttemptsFor(administratorEmail));

            var administratorId = await TenantInvitationTestSupport.LoginAsync(administratorClient,
                administratorEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, administratorClient,
                administratorId, administratorEmail,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            using var accepted = await administratorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{reissuedInvitationId}/acceptance", new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
            using var replayedAcceptance = await administratorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{reissuedInvitationId}/acceptance", new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, replayedAcceptance.StatusCode);
            var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
            var access = HttpStatusCode.Forbidden;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await administratorClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
                access = response.StatusCode;
                if (access == HttpStatusCode.OK)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(HttpStatusCode.OK, access);
            Members? members = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await operatorClient.GetAsync($"/api/v1/tenants/{tenantId}/members", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    members = await response.Content.ReadFromJsonAsync<Members>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (members?.Items.Count == 1)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Single(members?.Items ?? []);
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldCompleteAdministratorAndSlugFlowGivenIndependentWorker()
    {
        // Arrange
        var applicationName = $"compliance-split-invite-{Guid.NewGuid():N}";
        var activationLag = new TransientTenantAccessPermissionLag();
        var activationProbe = new ActivationReactionProbe();
        using var workerLogs = new CapturingLoggerProvider();
        string WorkerFaults() => string.Join(";", workerLogs.Records
            .Where(record => record.Level >= LogLevel.Error &&
                             (record.Category.Contains("PortiaWorkloadService", StringComparison.Ordinal) ||
                              record.Category.Contains("FleetPartitionRunner", StringComparison.Ordinal) ||
                              record.Category.Contains("MultiTenantRunner", StringComparison.Ordinal)))
            .TakeLast(40)
            .Select(record => $"{activationProbe.ElapsedMillisecondsAt(record.RecordedTimestamp):F0}ms:" +
                $"{record.Category}:{record.Message}:{record.ExceptionText}"));
        string ActivationLogs(Uuid targetTenantId) => string.Join(";", workerLogs.Records
            .Where(record => record.Category.EndsWith("TenantInvitationReactor", StringComparison.Ordinal) &&
                             string.Equals(record.Value("TenantId")?.ToString(), targetTenantId.ToString(),
                                 StringComparison.Ordinal))
            .TakeLast(40)
            .Select(record => $"{activationProbe.ElapsedMillisecondsAt(record.RecordedTimestamp):F0}ms:" +
                $"{record.EventName}:{record.Message}"));
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Logging.AddProvider(workerLogs);
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        TransientTenantAccessPermissionTestRegistration.Install(builder.Services, activationLag);
        ActivationReactionProbe.Install(builder.Services, activationProbe);
        using var worker = builder.Build();

        // Act
        await worker.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            var previousMode = TestHostMode.Current;
            HttpClient operatorClient;
            try
            {
                TestHostMode.Set("api");
                operatorClient = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using var operatorClientToDispose = operatorClient;
            using var administratorClient = factory.CreateClient();
            var operatorEmail = $"operator-{Guid.NewGuid():N}@example.com";
            var administratorEmail = $"administrator-{Guid.NewGuid():N}@example.com";
            await TenantInvitationTestSupport.LoginAsync(operatorClient, operatorEmail);

            var slug = $"split-invite-{Guid.NewGuid():N}"[..24];
            using var registered = await operatorClient.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Split Invitation",
                legal_name = "Split Invitation LLC",
                slug,
                first_administrator_email = administratorEmail,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);
            var tenantId = Uuid.Parse(registration.TenantId, CultureInfo.InvariantCulture);
            activationProbe.TargetTenant(tenantId);
            var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
            var administratorRoleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);

            await using (var restrictedFactory = E2EAppFactory.Create(broker, applicationName)
                             .WithWebHostBuilder(host => host.ConfigureTestServices(services =>
                                 services.AddSingleton(new PlatformOperatorAuthority([Uuid.CreateVersion4()])))))
            {
                var priorMode = TestHostMode.Current;
                HttpClient nonOperator;
                try
                {
                    TestHostMode.Set("api");
                    nonOperator = restrictedFactory.CreateClient();
                }
                finally
                {
                    TestHostMode.Set(priorMode);
                }
                using (nonOperator)
                {
                    await TenantInvitationTestSupport.LoginAsync(nonOperator,
                        $"nonoperator-{Guid.NewGuid():N}@example.com");
                    using var createDenied = await nonOperator.PostAsJsonAsync("/api/v1/tenants", new
                    {
                        name = "Unauthorized Tenant",
                        slug = $"unauthorized-{Guid.NewGuid():N}"[..24],
                    }, cancellationToken: TestContext.Current.CancellationToken);
                    using var inviteDenied = await nonOperator.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{Uuid.CreateVersion4()}", new { email_address = "denied@example.com", affiliation = "firm_staff" }, cancellationToken: TestContext.Current.CancellationToken);
                    using var slugDenied = await nonOperator.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/slug-changes/{Guid.NewGuid()}", new { slug = "denied-slug", expected_revision = 0 }, cancellationToken: TestContext.Current.CancellationToken);
                    using var suspendDenied = await nonOperator.PostAsync(
                        $"/api/v1/tenants/{tenantId}/suspensions", null, Xunit.TestContext.Current.CancellationToken);
                    using var reactivateDenied = await nonOperator.DeleteAsync(
                        $"/api/v1/tenants/{tenantId}/suspensions", Xunit.TestContext.Current.CancellationToken);
                    using var viewDenied = await nonOperator.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
                    Assert.Equal(HttpStatusCode.Forbidden, createDenied.StatusCode);
                    Assert.Equal(HttpStatusCode.Forbidden, inviteDenied.StatusCode);
                    Assert.Equal(HttpStatusCode.Forbidden, slugDenied.StatusCode);
                    Assert.Equal(HttpStatusCode.Forbidden, suspendDenied.StatusCode);
                    Assert.Equal(HttpStatusCode.Forbidden, reactivateDenied.StatusCode);
                    Assert.Equal(HttpStatusCode.NotFound, viewDenied.StatusCode);
                }
            }

            var delivery = worker.Services.GetRequiredService<MockTenantInvitationDelivery>();
            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            string? invitationToken = null;
            while (DateTimeOffset.UtcNow < deadline &&
                   !delivery.TryGetLatest(tenantId, administratorEmail, out invitationToken))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.NotNull(invitationToken);

            var administratorId = await TenantInvitationTestSupport.LoginAsync(administratorClient,
                administratorEmail);
            activationLag.TargetUser(administratorId);
            var administratorInvitationId = TenantInvitationIds.FirstAdministratorOf(tenantId);
            var acceptancePath = $"/api/v1/tenants/{tenantId}/invitations/{administratorInvitationId}/acceptance";
            using var unverified = await administratorClient.PutAsJsonAsync(acceptancePath, new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, unverified.StatusCode);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, administratorClient,
                administratorId, administratorEmail,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            using var accepted = await administratorClient.PutAsJsonAsync(acceptancePath, new { email_address = administratorEmail, token = invitationToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

            using var activationDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            await activationLag.WaitForFirstFailureAsync(activationDeadline.Token);
            using (var deniedDuringLag = await administratorClient.GetAsync(
                       $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken))
                Assert.Equal(HttpStatusCode.Forbidden, deniedDuringLag.StatusCode);
            Assert.True(activationLag.FailureCount >= 1);
            var invitationReactorCheckpoint = new CheckpointIdentity("TenantInvitation",
                EventStreamPattern.ForPattern(tenantId.ToString(), "tenant-invitations"));
            await using var checkpointScope = worker.Services.CreateAsyncScope();
            var checkpointStore = checkpointScope.ServiceProvider.GetRequiredService<IProjectionCheckpointStore>();
            var checkpointAtFirstFailure = await checkpointStore.LoadAsync(invitationReactorCheckpoint, Xunit.TestContext.Current.CancellationToken);
            var parsedAdministratorId = Uuid.Parse(administratorId, CultureInfo.InvariantCulture);
            var memberId = RbacIds.Member(tenantId, parsedAdministratorId);
            var projectionDeadline = DateTimeOffset.UtcNow.AddSeconds(90);
            var projectionStarted = Stopwatch.GetTimestamp();
            var permissionProjectionIdentity = new CheckpointIdentity("PermissionProjection",
                EventStreamPattern.ForPattern(tenantId.ToString()));
            var projectionServices = checkpointScope.ServiceProvider;
            var projectionGate = new BrokerProjectionGate(
                projectionServices.GetRequiredService<IDomainEventReader>(),
                projectionServices.GetRequiredService<Badger.Features.AccessControl.Projections.IPermissionProjection>(),
                permissionProjectionIdentity);
            var requiredGrantEvents = new Dictionary<string, DomainEventRecord>(StringComparer.Ordinal);
            var requiredPermissions = new HashSet<string>(StringComparer.Ordinal)
            {
                Badger.Features.AccessControl.Services.RbacPermissions.TenantAccess,
                Badger.Features.AccessControl.Services.RbacPermissions.TenantRbacManage,
                Badger.Features.AccessControl.Services.RbacPermissions.ProgramManage,
            };
            var permissionProgress = new List<string>();
            string? lastPermissionCursor = null;
            var lastGrantEventCount = 0;
            var nextProgressSampleMs = 0.0;
            var membershipProjected = false;
            var underlyingTenantAccess = false;
            var underlyingRbacManage = false;
            var underlyingProgramManage = false;
            var requiredEventsCheckpointed = false;
            var localRetryWindowExpired = false;
            var permissionCheckpoint = ProjectionCheckpoint.Start;
            IReadOnlyList<Badger.Features.AccessControl.Models.MemberAccessEdge> projectedAccessEdges = [];
            while (DateTimeOffset.UtcNow < projectionDeadline)
            {
                foreach (var record in await projectionGate.ReadNewEventsAsync(
                    ct: Xunit.TestContext.Current.CancellationToken))
                {
                    if (record.Event is Badger.Features.AccessControl.Events.RolePermissionAssigned grant &&
                        grant.RoleId == administratorRoleId && requiredPermissions.Contains(grant.Permission))
                        requiredGrantEvents[grant.Permission] = record;
                }
                var requiredEventIds = requiredGrantEvents.Values
                    .Select(record => record.Event.Metadata.EventId).ToHashSet();
                (permissionCheckpoint, requiredEventsCheckpointed) =
                    await projectionGate.ObserveAsync(requiredEventIds,
                        ct: Xunit.TestContext.Current.CancellationToken);
                membershipProjected = await projectionServices.GetRequiredService<
                    Badger.Features.Tenants.Readers.ITenantMembershipDirectoryReader>()
                    .IsMemberAsync(tenantId.ToString(), parsedAdministratorId, TestContext.Current.CancellationToken);
                projectedAccessEdges = await projectionServices.GetRequiredService<
                        Badger.Features.AccessControl.Readers.IMemberAccessReader>()
                    .ReadAsync(tenantId, memberId, TestContext.Current.CancellationToken);
                var underlyingPermissions = projectionServices.GetRequiredService<
                    Badger.Features.AccessControl.Authorizers.CassiePermissionAuthorizer>();
                underlyingTenantAccess = await underlyingPermissions.IsAllowedAsync(tenantId,
                    parsedAdministratorId, memberId,
                    Badger.Features.AccessControl.Services.RbacPermissions.TenantAccess, ct: Xunit.TestContext.Current.CancellationToken);
                underlyingRbacManage = await underlyingPermissions.IsAllowedAsync(tenantId,
                    parsedAdministratorId, memberId,
                    Badger.Features.AccessControl.Services.RbacPermissions.TenantRbacManage, ct: Xunit.TestContext.Current.CancellationToken);
                underlyingProgramManage = await underlyingPermissions.IsAllowedAsync(tenantId,
                    parsedAdministratorId, memberId,
                    Badger.Features.AccessControl.Services.RbacPermissions.ProgramManage, ct: Xunit.TestContext.Current.CancellationToken);
                var cursor = permissionCheckpoint.Cursor.ToString();
                var elapsedMs = Stopwatch.GetElapsedTime(projectionStarted).TotalMilliseconds;
                localRetryWindowExpired = workerLogs.Records.Any(record =>
                    record.Category.EndsWith("TenantInvitationReactor", StringComparison.Ordinal) &&
                    record.EventName == "LogActivationDeferred" &&
                    string.Equals(record.Value("TenantId")?.ToString(), tenantId.ToString(),
                        StringComparison.Ordinal));
                if (permissionProgress.Count == 0 || cursor != lastPermissionCursor ||
                    requiredGrantEvents.Count != lastGrantEventCount || elapsedMs >= nextProgressSampleMs)
                {
                    permissionProgress.Add($"{elapsedMs:F0}ms:cursor={cursor}:events={requiredGrantEvents.Count}:" +
                        $"checkpointed={requiredEventsCheckpointed}:underlying=" +
                        $"{underlyingTenantAccess},{underlyingRbacManage},{underlyingProgramManage}");
                    lastPermissionCursor = cursor;
                    lastGrantEventCount = requiredGrantEvents.Count;
                    nextProgressSampleMs = elapsedMs + 5000;
                }
                if (requiredGrantEvents.Count == requiredPermissions.Count &&
                    requiredEventsCheckpointed && membershipProjected &&
                    underlyingTenantAccess && underlyingRbacManage && underlyingProgramManage &&
                    activationProbe.FailedAttempts >= 5 && localRetryWindowExpired && elapsedMs >= 12_000)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            if (DateTimeOffset.UtcNow >= projectionDeadline)
            {
                var pendingEvents = new List<string>();
                await using var pending = projectionGate.ReadPendingAsync(permissionCheckpoint,
                    ct: Xunit.TestContext.Current.CancellationToken)
                    .GetAsyncEnumerator(TestContext.Current.CancellationToken);
                while (pendingEvents.Count < 100 && await pending.MoveNextAsync())
                {
                    var record = pending.Current;
                    pendingEvents.Add($"{record.ResourceOffset}:{record.Event.GetType().Name}:" +
                        $"{record.Event.Metadata.OccurredOn:O}:{record.Stream}");
                }
                Assert.Fail($"Administrator projection did not become ready while activation was held. " +
                    $"membershipProjected={membershipProjected}; permissionCheckpoint={permissionCheckpoint.Cursor}; " +
                    $"requiredGrantEvents={string.Join(";", requiredGrantEvents.Select(item =>
                        $"{item.Key}:{item.Value.ResourceOffset}:{item.Value.Event.Metadata.OccurredOn:O}"))}; " +
                    $"requiredEventsCheckpointed={requiredEventsCheckpointed}; " +
                    $"localRetryWindowExpired={localRetryWindowExpired}; " +
                    $"underlyingPermissions={underlyingTenantAccess},{underlyingRbacManage},{underlyingProgramManage}; " +
                    $"accessEdges={string.Join(";", projectedAccessEdges.Select(edge =>
                        $"{edge.TeamId}/{edge.RoleId}[{string.Join(",", edge.Permissions)}]"))}; " +
                    $"permissionProgress={string.Join(";", permissionProgress)}; " +
                    $"pendingPermissionEvents={string.Join(";", pendingEvents)}; " +
                    $"activationAttempts={string.Join(";", activationProbe.Attempts)}; " +
                    $"workerFaults={WorkerFaults()}.");
            }

            // Release just after another failed activation. This isolates reactor retry
            // latency from the time needed to build the underlying permission projection.
            var failedAttemptsAtReadiness = activationProbe.FailedAttempts;
            while (DateTimeOffset.UtcNow < projectionDeadline &&
                   activationProbe.FailedAttempts == failedAttemptsAtReadiness)
                await Task.Delay(50, TestContext.Current.CancellationToken);
            Assert.True(activationProbe.FailedAttempts > failedAttemptsAtReadiness,
                $"Activation did not retry after projection readiness: {string.Join(";", activationProbe.Attempts)}; " +
                $"permissionProgress={string.Join(";", permissionProgress)}; workerFaults={WorkerFaults()}");
            var checkpointBeforeRecovery = await checkpointStore.LoadAsync(invitationReactorCheckpoint, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(checkpointAtFirstFailure, checkpointBeforeRecovery);
            var releasedAtMs = activationProbe.ElapsedMilliseconds;
            activationLag.Release();

            // The scheduler's two-second retry cap applies between passes. A replay also
            // rechecks durable member and team assignments before dispatching activation;
            // under the full broker suite, one observed recovery took about 16 seconds.
            // Keep the post-readiness phase bounded below the original 45-second contract.
            deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            var access = HttpStatusCode.Forbidden;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await administratorClient.GetAsync(
                    $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
                access = response.StatusCode;
                if (access == HttpStatusCode.OK)
                    break;
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            if (access != HttpStatusCode.OK)
            {
                await using var diagnostics = worker.Services.CreateAsyncScope();
                var services = diagnostics.ServiceProvider;
                var reader = services.GetRequiredService<IAggregateReader>();
                var tenant = await reader.HydrateAsync(
                    new Badger.Features.Tenants.Aggregates.Tenant(tenantId), Xunit.TestContext.Current.CancellationToken);
                var member = await reader.HydrateAsync(
                    new Badger.Features.AccessControl.Aggregates.Member(tenantId, parsedAdministratorId), Xunit.TestContext.Current.CancellationToken);
                var assignment = await reader.HydrateAsync(
                    new Badger.Features.AccessControl.Aggregates.TeamMember(tenantId,
                        administratorsTeamId, memberId), Xunit.TestContext.Current.CancellationToken);
                var memberships = services.GetRequiredService<
                    Badger.Features.Tenants.Readers.ITenantMembershipDirectoryReader>();
                var isMember = await memberships.IsMemberAsync(tenantId.ToString(), parsedAdministratorId,
                    ct: Xunit.TestContext.Current.CancellationToken);
                var permissions = services.GetRequiredService<
                    Badger.Features.AccessControl.Authorizers.IPermissionAuthorizer>();
                var tenantAccess = await permissions.IsAllowedAsync(tenantId, parsedAdministratorId, memberId, Badger.Features.AccessControl.Services.RbacPermissions.TenantAccess, TestContext.Current.CancellationToken);
                var rbacManage = await permissions.IsAllowedAsync(tenantId, parsedAdministratorId, memberId, Badger.Features.AccessControl.Services.RbacPermissions.TenantRbacManage, TestContext.Current.CancellationToken);
                var programManage = await permissions.IsAllowedAsync(tenantId, parsedAdministratorId, memberId, Badger.Features.AccessControl.Services.RbacPermissions.ProgramManage, TestContext.Current.CancellationToken);
                var accessEdges = await services.GetRequiredService<
                    Badger.Features.AccessControl.Readers.IMemberAccessReader>()
                    .ReadAsync(tenantId, memberId, TestContext.Current.CancellationToken);
                var rolePermissionPage = await services.GetRequiredService<
                    Badger.Features.AccessControl.Readers.IRolePermissionDirectoryReader>()
                    .ListAsync(tenantId, administratorRoleId, 200, null, null, descending: false, ct: TestContext.Current.CancellationToken);
                var administratorRoleTeams = await services.GetRequiredService<
                    Badger.Features.AccessControl.Readers.IRoleTeamDirectoryReader>()
                    .ListAsync(tenantId, administratorRoleId, 200, null, null, descending: false, ct: TestContext.Current.CancellationToken);
                var permissionCheckpointAfterRecovery = await services.GetRequiredService<
                        Badger.Features.AccessControl.Projections.IPermissionProjection>()
                    .LoadCheckpointAsync(new CheckpointIdentity("PermissionProjection",
                        EventStreamPattern.ForPattern(tenantId.ToString())), TestContext.Current.CancellationToken);
                var pendingPermissionEventTypes = new List<string>();
                await using (var pendingPermissionEvents = services.GetRequiredService<IDomainEventReader>()
                                 .ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString()),
                                     permissionCheckpointAfterRecovery.Cursor, CancellationToken.None).GetAsyncEnumerator(TestContext.Current.CancellationToken))
                {
                    while (pendingPermissionEventTypes.Count < 100 &&
                           await pendingPermissionEvents.MoveNextAsync())
                        pendingPermissionEventTypes.Add(pendingPermissionEvents.Current.Event.GetType().Name);
                }
                var checkpointAfterRecovery = await services.GetRequiredService<IProjectionCheckpointStore>()
                    .LoadAsync(invitationReactorCheckpoint, TestContext.Current.CancellationToken);
                Assert.Fail($"Administrator activation did not recover. tenantActive={tenant.IsActive}; " +
                    $"memberRegistered={member.IsRegistered}; affiliation={member.Affiliation}; " +
                    $"administratorAssigned={assignment.IsAssigned}; membershipProjected={isMember}; " +
                    $"tenantAccess={tenantAccess}; rbacManage={rbacManage}; programManage={programManage}; " +
                    $"tenantId={tenantId}; userId={parsedAdministratorId}; memberId={memberId}; " +
                    $"administratorTeamId={administratorsTeamId}; administratorRoleId={administratorRoleId}; " +
                    $"administratorRoleTeams={string.Join(",", administratorRoleTeams.Items.Select(item => item.TeamId))}; " +
                    $"accessEdges={string.Join(";", accessEdges.Select(edge =>
                        $"{edge.TeamId}/{edge.RoleId}[{string.Join(",", edge.Permissions)}]"))}; " +
                    $"administratorRolePermissions={string.Join(",", rolePermissionPage.Items
                        .Select(item => item.Permission))}; " +
                    $"permissionProjectionCursor={permissionCheckpointAfterRecovery.Cursor}; " +
                    $"pendingPermissionEventTypes={string.Join(",", pendingPermissionEventTypes)}; " +
                    $"permissionProgress={string.Join(";", permissionProgress)}; " +
                    $"releasedAt={releasedAtMs:F0}ms; " +
                    $"elapsedSinceRelease={activationProbe.ElapsedMilliseconds - releasedAtMs:F0}ms; " +
                    $"activationAttempts={string.Join(";", activationProbe.Attempts)}; " +
                    $"preparationAttempts={string.Join(";", activationProbe.PreparationAttempts)}; " +
                    $"activationLogs={ActivationLogs(tenantId)}; " +
                    $"invitationCheckpointAdvanced={checkpointBeforeRecovery.Cursor != checkpointAfterRecovery.Cursor}; " +
                    $"injectedFailures={activationLag.FailureCount}; lastHttpStatus={access}; " +
                    $"workerFaults={WorkerFaults()}.");
            }
            // The activation event is visible before the reactor commits its checkpoint.
            // Await that separate durable phase instead of racing the successful HTTP read.
            var checkpointDeadline = DateTimeOffset.UtcNow.AddSeconds(10);
            var checkpointAfterSuccess = await checkpointStore.LoadAsync(invitationReactorCheckpoint, Xunit.TestContext.Current.CancellationToken);
            while (checkpointAfterSuccess.Cursor == checkpointBeforeRecovery.Cursor &&
                   DateTimeOffset.UtcNow < checkpointDeadline)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                checkpointAfterSuccess = await checkpointStore.LoadAsync(invitationReactorCheckpoint, Xunit.TestContext.Current.CancellationToken);
            }
            Assert.True(checkpointAfterSuccess.Cursor != checkpointBeforeRecovery.Cursor,
                $"Activation became visible but invitation checkpoint did not advance. " +
                $"before={checkpointBeforeRecovery.Cursor}; after={checkpointAfterSuccess.Cursor}; " +
                $"releasedAt={releasedAtMs:F0}ms; " +
                $"activationAttempts={string.Join(";", activationProbe.Attempts)}; " +
                $"preparationAttempts={string.Join(";", activationProbe.PreparationAttempts)}; " +
                $"activationLogs={ActivationLogs(tenantId)}; " +
                $"workerFaults={WorkerFaults()}");
            Assert.True(activationProbe.FailedAttempts >= 1);
            Assert.True(activationProbe.SuccessfulAttempts >= 1);
            using var administratorTenant = await administratorClient.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, administratorTenant.StatusCode);

            var staffEmail = $"staff-{Guid.NewGuid():N}@example.com";
            var staffInvitationId = Uuid.CreateVersion4();
            using var invitedStaff = await operatorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{staffInvitationId}", new { email_address = staffEmail, affiliation = "firm_staff", administrator = false }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, invitedStaff.StatusCode);
            string? staffToken = null;
            var apiDelivery = factory.Services.GetRequiredService<MockTenantInvitationDelivery>();
            Assert.False(apiDelivery.TryGetLatest(tenantId, "denied@example.com", out _));
            Assert.False(apiDelivery.TryGetLatest(tenantId, staffEmail, out _));
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline &&
                   !delivery.TryGetLatest(tenantId, staffEmail, out staffToken))
                await Task.Delay(250, TestContext.Current.CancellationToken);
            Assert.NotNull(staffToken);
            using var staffClient = factory.CreateClient();
            var staffId = await TenantInvitationTestSupport.LoginAsync(staffClient, staffEmail);
            await TenantInvitationTestSupport.VerifyEmailAsync(factory, staffClient, staffId, staffEmail,
                worker.Services.GetRequiredService<MockEmailChallengeDelivery>());
            using var staffAccepted = await staffClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/invitations/{staffInvitationId}/acceptance", new { email_address = staffEmail, token = staffToken }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, staffAccepted.StatusCode);
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            Members? members = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await operatorClient.GetAsync($"/api/v1/tenants/{tenantId}/members", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    members = await response.Content.ReadFromJsonAsync<Members>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (members?.Items.Count == 2)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.NotNull(members);
            Assert.Contains(members.Items, member => member.UserId == staffId &&
                member.Affiliation == "firm_staff");
            using var staffAdministratorDenied = await staffClient.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, staffAdministratorDenied.StatusCode);

            var newSlug = $"split-renamed-{Guid.NewGuid():N}"[..24];
            using var current = await operatorClient.GetAsync($"/api/v1/tenants/{tenantId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, current.StatusCode);
            var revision = (await current.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(cancellationToken: Xunit.TestContext.Current.CancellationToken))
                .GetProperty("revision").GetInt64();
            using var changed = await operatorClient.PutAsJsonAsync($"/api/v1/tenants/{tenantId}/slug-changes/{Guid.NewGuid()}", new { slug = newSlug, expected_revision = revision }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
            SlugResolution? oldLink = null;
            deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < deadline)
            {
                using var response = await administratorClient.GetAsync(
                    $"/api/v1/tenant-slugs/{slug}/mine", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    oldLink = await response.Content.ReadFromJsonAsync<SlugResolution>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (oldLink?.Redirect == true && oldLink.CurrentSlug == newSlug)
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(newSlug, oldLink?.CurrentSlug);
            Assert.True(oldLink?.Redirect);
            using var reused = await operatorClient.PostAsJsonAsync("/api/v1/tenants", new { name = "Reused Slug", slug }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);

            using var suspended = await operatorClient.PostAsync(
                $"/api/v1/tenants/{tenantId}/suspensions", null, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
            using var deniedImmediately = await administratorClient.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, deniedImmediately.StatusCode);
            using var reactivated = await operatorClient.DeleteAsync(
                $"/api/v1/tenants/{tenantId}/suspensions", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, reactivated.StatusCode);
            using var restored = await administratorClient.GetAsync(
                $"/api/v1/tenants/{tenantId}/teams/{administratorsTeamId}", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }
        finally
        {
            await worker.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ShouldProjectTenantLifecycleGivenIndependentApiAndWorker()
    {
        // Arrange
        var applicationName = $"compliance-split-e2e-{Guid.NewGuid():N}";
        var previousMode = TestHostMode.Current;

        // Act
        using var worker = StartWorker(applicationName);

        // Assert
        try
        {
            await using var factory = E2EAppFactory.Create(broker, applicationName);
            HttpClient client;
            try
            {
                TestHostMode.Set("api");
                client = factory.CreateClient();
            }
            finally
            {
                TestHostMode.Set(previousMode);
            }
            using var clientToDispose = client;
            using var login = await client.PostAsJsonAsync("/api/v1/developer-user-sessions",
                new { email_address = $"operator-{Guid.NewGuid():N}@example.com" }, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);

            var slug = $"split-{Guid.NewGuid():N}"[..24];
            using var registered = await client.PostAsJsonAsync("/api/v1/tenants", new
            {
                name = "Split Host Tenant",
                legal_name = "Split Host Tenant LLC",
                slug,
            }, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
            var registration = await registered.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.NotNull(registration);

            var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
            Tenant? tenant = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                Assert.False(worker.HasExited, "The independent worker exited before projection completed.");
                using var response = await client.GetAsync($"/api/v1/tenants/{registration.TenantId}", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    tenant = await response.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (tenant?.Status == "active")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("Split Host Tenant LLC", tenant?.LegalName);
            Assert.Equal("active", tenant?.Status);

            using var otherClient = factory.CreateClient();
            using var otherLogin = await otherClient.PostAsJsonAsync("/api/v1/developer-user-sessions",
                new { email_address = $"other-{Guid.NewGuid():N}@example.com" }, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, otherLogin.StatusCode);
            using var denied = await otherClient.GetAsync($"/api/v1/tenants/{registration.TenantId}/teams", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            using var missing = await otherClient.GetAsync($"/api/v1/tenants/{Uuid.CreateVersion4()}/teams", Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(denied.StatusCode, missing.StatusCode);
            var deniedProblem = await denied.Content.ReadFromJsonAsync<Problem>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            var missingProblem = await missing.Content.ReadFromJsonAsync<Problem>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(deniedProblem?.Title, missingProblem?.Title);
            Assert.Equal(deniedProblem?.Detail, missingProblem?.Detail);
            using var ownTenants = await otherClient.GetAsync("/api/v1/tenants/mine", TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, ownTenants.StatusCode);
            var ownTenantList = await ownTenants.Content.ReadFromJsonAsync<TenantList>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            Assert.Empty(ownTenantList?.Items ?? []);

            using var suspended = await client.PostAsync(
                $"/api/v1/tenants/{registration.TenantId}/suspensions", null, Xunit.TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
            Tenant? projected = null;
            while (DateTimeOffset.UtcNow < deadline)
            {
                Assert.False(worker.HasExited, "The independent worker exited before suspension projected.");
                using var response = await client.GetAsync($"/api/v1/tenants/{registration.TenantId}", Xunit.TestContext.Current.CancellationToken);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    projected = await response.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (projected?.Status == "suspended")
                        break;
                }
                await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal("suspended", projected?.Status);

            var contestedSlug = $"contested-{Guid.NewGuid():N}"[..24];
            var firstRegistration = client.PostAsJsonAsync("/api/v1/tenants", new { name = "First Claim", slug = contestedSlug }, cancellationToken: TestContext.Current.CancellationToken);
            var secondRegistration = client.PostAsJsonAsync("/api/v1/tenants", new { name = "Second Claim", slug = contestedSlug }, cancellationToken: TestContext.Current.CancellationToken);
            using var firstClaim = await firstRegistration;
            using var secondClaim = await secondRegistration;
            var claims = new[] { firstClaim, secondClaim };
            Assert.All(claims, claim => Assert.True(
                claim.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict));
            var acceptedClaims = new List<Registration>();
            foreach (var claim in claims.Where(claim => claim.StatusCode == HttpStatusCode.OK))
            {
                var acceptedClaim = await claim.Content.ReadFromJsonAsync<Registration>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                Assert.NotNull(acceptedClaim);
                acceptedClaims.Add(acceptedClaim);
            }
            Assert.NotEmpty(acceptedClaims);

            var resolvedStatuses = new Dictionary<string, string>();
            var claimDeadline = DateTimeOffset.UtcNow.AddSeconds(120);
            while (DateTimeOffset.UtcNow < claimDeadline && resolvedStatuses.Count < acceptedClaims.Count)
            {
                foreach (var claim in acceptedClaims)
                {
                    if (resolvedStatuses.ContainsKey(claim.TenantId))
                        continue;
                    using var response = await client.GetAsync($"/api/v1/tenants/{claim.TenantId}", Xunit.TestContext.Current.CancellationToken);
                    if (response.StatusCode != HttpStatusCode.OK)
                        continue;
                    var view = await response.Content.ReadFromJsonAsync<Tenant>(cancellationToken: Xunit.TestContext.Current.CancellationToken);
                    if (view?.Status is "active" or "rejected")
                        resolvedStatuses.Add(claim.TenantId, view.Status);
                }
                if (resolvedStatuses.Count < acceptedClaims.Count)
                    await Task.Delay(250, TestContext.Current.CancellationToken);
            }
            Assert.Equal(acceptedClaims.Count, resolvedStatuses.Count);
            Assert.Single(resolvedStatuses.Values, status => status == "active");
            Assert.All(resolvedStatuses.Values, status =>
                Assert.True(status is "active" or "rejected"));
        }
        finally
        {
            TestHostMode.Set(previousMode);
            if (!worker.HasExited)
            {
                worker.Kill(entireProcessTree: true);
                await worker.WaitForExitAsync(cancellationToken: Xunit.TestContext.Current.CancellationToken);
            }
        }
    }

    Process StartWorker(string applicationName)
    {
        var start = new ProcessStartInfo("dotnet");
        start.ArgumentList.Add(typeof(Badger.Host.Worker.WorkerProgram).Assembly.Location);

        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["BDGRZ_DEVELOPER_AUTH"] = "true";
        start.Environment["FITZ_ENDPOINT"] = broker.WebSocketEndpoint;
        start.Environment["FITZ_APPLICATION_NAME"] = applicationName;
        start.Environment["FITZ_STARTUP_TIMEOUT_SECONDS"] = "30";
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start the worker host.");
    }

    IHost CreateActivationWorker(string applicationName, TransientTenantAccessPermissionLag? activationLag = null)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = broker.WebSocketEndpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        if (activationLag is not null)
            TransientTenantAccessPermissionTestRegistration.Install(builder.Services, activationLag);
        return builder.Build();
    }

    sealed record Registration([property: JsonPropertyName("tenant_id")] string TenantId);
    sealed record Tenant([property: JsonPropertyName("legal_name")] string? LegalName, string Status,
        [property: JsonPropertyName("operator_user_id")] string? OperatorUserId = null);
    sealed record TenantList(IReadOnlyList<Tenant> Items);
    sealed record SlugResolution([property: JsonPropertyName("current_slug")] string CurrentSlug,
        bool Redirect);
    sealed record Members(IReadOnlyList<Member> Items);
    sealed record Member([property: JsonPropertyName("user_id")] string UserId,
        string Affiliation);
    sealed record InvitationPage([property: JsonPropertyName("items")] Invitation[] Items);
    sealed record Invitation([property: JsonPropertyName("delivery_status")] string DeliveryStatus);
    sealed record Problem(string? Title, string? Detail);

    sealed class FailingOnceInvitationDelivery : ITenantInvitationDelivery
    {
        readonly MockTenantInvitationDelivery _successfulDeliveries = new();
        readonly ConcurrentDictionary<string, int> _attempts = new(StringComparer.Ordinal);

        public string? FailureEmail { get; set; }

        public int AttemptsFor(string emailAddress) =>
            _attempts.TryGetValue(emailAddress, out var count) ? count : 0;

        public ValueTask SendAsync(Uuid attemptId, Uuid tenantId, string emailAddress,
            string token, CancellationToken ct)
        {
            var count = _attempts.AddOrUpdate(emailAddress, 1, (_, prior) => prior + 1);
            if (string.Equals(FailureEmail, emailAddress, StringComparison.Ordinal) && count == 1)
                throw new InvalidOperationException("Injected invitation delivery failure.");
            return _successfulDeliveries.SendAsync(attemptId, tenantId, emailAddress, token, ct);
        }

        public bool TryGetLatest(Uuid tenantId, string emailAddress, out string? token) =>
            _successfulDeliveries.TryGetLatest(tenantId, emailAddress, out token);
    }
}
