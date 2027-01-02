using Badger.Features.Content.Contracts;
using Badger.Tests.Testing;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Badger;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Boundaries.Events;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Boundaries.Projectors;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Projectors;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Commands;
namespace Badger.Tests.E2E;

[Collection(BrokerCollectionDefinition.Name)]
[Trait("Category", "BrokerIntegration")]
public sealed class ProgramRecoveryE2ETests(RestartableBrokerStackFixture broker)
    : IClassFixture<RestartableBrokerStackFixture>
{
    static readonly string[] SecurityCategory = ["security"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ShouldRestoreProgramHistoryAndReplaySourceGivenFreshBrokerContainer(
        bool splitHosts) =>
        AssertRestoresProgramHistoryAndReplaysSourceAsync(splitHosts, broker.RestartAsync);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRestoreProgramHistoryAndReplaySourceGivenPortableBackupAndFreshVolume(
        bool splitHosts)
    {
        // Arrange
        PortableBrokerBackupRestore? restore = null;
        var expectedEventReaderVersion = EventReaderVersion();

        // Act
        await AssertRestoresProgramHistoryAndReplaysSourceAsync(splitHosts, async () =>
        {
            restore = await broker.BackupAndRestoreAsync();
        });

        // Assert
        var result = Assert.IsType<PortableBrokerBackupRestore>(restore);
        Assert.NotEqual(result.SourceProject, result.RestoredProject);
        Assert.NotEqual(result.SourceVolume, result.RestoredVolume);
        Assert.Contains("@sha256:", result.BrokerImage, StringComparison.Ordinal);
        Assert.Equal(result.BrokerImage, result.RestoredBrokerImage);
        Assert.Equal(expectedEventReaderVersion, result.EventReaderVersion);
        Assert.Matches("^[0-9A-F]{64}$", result.ArchiveSha256);
    }

    async Task AssertRestoresProgramHistoryAndReplaysSourceAsync(bool splitHosts,
        Func<Task> restoreBroker)
    {
        // Arrange
        var applicationName = $"compliance-program-recovery-{Guid.NewGuid():N}";
        var email = $"program-recovery-{Guid.NewGuid():N}@example.com";
        IHost? sourceWorker = null;
        IHost? restoredWorker = null;
        WebApplicationFactory<Program>? sourceFactory = null;
        WebApplicationFactory<Program>? restoredFactory = null;
        HttpClient? sourceClient = null;
        HttpClient? restoredClient = null;

        try
        {
            if (splitHosts)
            {
                sourceWorker = BuildApplicationWorker(broker.WebSocketEndpoint, applicationName);
                await sourceWorker.StartAsync();
            }

            sourceFactory = E2EAppFactory.Create(broker.WebSocketEndpoint, applicationName);
            sourceClient = CreateClient(sourceFactory, splitHosts);
            await TenantInvitationTestSupport.LoginAsync(sourceClient, email);
            var tenantId = await CreateTenantAsync(sourceClient, "Recovery source tenant");
            var secondTenantId = await CreateTenantAsync(sourceClient, "Recovery other tenant");
            var programId = await CreateProgramAsync(sourceClient, tenantId, sourceFactory.Services);
            await ReviseProgramAsync(sourceClient.ForTenant(tenantId), programId);
            var sourceCurrent = await WaitForProgramAsync(sourceClient.ForTenant(tenantId), programId, 2);
            var sourceHistory = await WaitForHistoryAsync(sourceClient.ForTenant(tenantId), programId, 2);
            var sourceBoundary = await CreateBoundaryAsync(sourceClient.ForTenant(tenantId), programId);
            var sourceSetup = await WaitForSetupWorkAsync(sourceClient.ForTenant(tenantId), programId,
                sourceBoundary.BoundaryId);
            var sourceSnapshot = Snapshot(sourceCurrent, sourceHistory);
            var sourceEvents = await ReadProgramEventsAsync(sourceFactory, tenantId, programId);
            var sourceBoundaryEvents = await ReadBoundaryEventsAsync(sourceFactory, tenantId,
                sourceBoundary.BoundaryId);
            Assert.Collection(sourceEvents,
                static record => Assert.IsType<ProgramCreated>(record.Event),
                static record => Assert.IsType<ProgramRevised>(record.Event));
            Assert.Collection(sourceBoundaryEvents,
                static record => Assert.IsType<BoundaryDraftCreated>(record.Event));

            // Act
            sourceClient.Dispose();
            sourceClient = null;
            await sourceFactory.DisposeAsync();
            sourceFactory = null;
            await StopAndDisposeAsync(sourceWorker);
            sourceWorker = null;
            await restoreBroker();

            if (splitHosts)
            {
                restoredWorker = BuildApplicationWorker(broker.WebSocketEndpoint, applicationName);
                await restoredWorker.StartAsync();
            }

            restoredFactory = E2EAppFactory.Create(broker.WebSocketEndpoint, applicationName);
            restoredClient = CreateClient(restoredFactory, splitHosts);
            await TenantInvitationTestSupport.LoginAsync(restoredClient, email);

            // Assert
            var restoredCurrent = await WaitForProgramAsync(restoredClient.ForTenant(tenantId), programId, 2);
            var restoredHistory = await WaitForHistoryAsync(restoredClient.ForTenant(tenantId), programId, 2);
            var restoredSetup = await WaitForSetupWorkAsync(restoredClient.ForTenant(tenantId), programId,
                sourceBoundary.BoundaryId);
            Assert.Equal(sourceCurrent.ToJsonString(), restoredCurrent.ToJsonString());
            Assert.Equal(sourceHistory.ToJsonString(), restoredHistory.ToJsonString());
            Assert.Equal(sourceSetup.ToJsonString(), restoredSetup.ToJsonString());
            var restoredEvents = await ReadProgramEventsAsync(restoredFactory, tenantId, programId);
            var restoredBoundaryEvents = await ReadBoundaryEventsAsync(restoredFactory, tenantId,
                sourceBoundary.BoundaryId);
            Assert.Equal(sourceEvents.Count, restoredEvents.Count);
            Assert.Equal(sourceBoundaryEvents.Count, restoredBoundaryEvents.Count);
            Assert.Collection(restoredEvents,
                static record => Assert.IsType<ProgramCreated>(record.Event),
                static record => Assert.IsType<ProgramRevised>(record.Event));
            Assert.Collection(restoredBoundaryEvents,
                static record => Assert.IsType<BoundaryDraftCreated>(record.Event));

            await WaitForTenantAdministrationAsync(restoredClient, secondTenantId);
            using var undisclosed = await restoredClient.ForTenant(secondTenantId).GetAsync($"/v1/programs/{programId}");
            Assert.Equal(HttpStatusCode.NotFound, undisclosed.StatusCode);

            await AssertReplayedProjectionAsync(restoredFactory.Services, tenantId, programId,
                sourceSnapshot, sourceBoundary);
        }
        finally
        {
            restoredClient?.Dispose();
            if (restoredFactory is not null)
                await restoredFactory.DisposeAsync();
            await StopAndDisposeAsync(restoredWorker);
            sourceClient?.Dispose();
            if (sourceFactory is not null)
                await sourceFactory.DisposeAsync();
            await StopAndDisposeAsync(sourceWorker);
        }
    }

    static IHost BuildApplicationWorker(string endpoint, string applicationName)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Configuration["Fitz:Endpoint"] = endpoint;
        builder.Configuration["Fitz:ApplicationName"] = applicationName;
        builder.Configuration["Fitz:StartupTimeoutSeconds"] = "30";
        builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true).AddWorkers();
        return builder.Build();
    }

    static async Task<string> CreateTenantAsync(HttpClient client, string name)
    {
        using var response = await client.PutAsJsonAsync($"/v1/tenants/{Guid.NewGuid()}", new
        {
            name,
            slug = $"recovery-{Guid.NewGuid():N}"[..24],
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadObjectAsync(response);
        return Assert.IsType<string>(body["tenant_id"]?.GetValue<string>());
    }

    static async Task<string> CreateProgramAsync(HttpClient client,
        string tenantId, IServiceProvider services)
    {
        try
        {
            await TeamAuthorityE2ESupport.WaitForFounderAdministrationAsync(client, tenantId);
        }
        catch (Xunit.Sdk.XunitException failure)
        {
            using var session = await client.GetAsync("/auth/session");
            var identity = await ReadObjectAsync(session);
            var userId = Uuid.Parse(identity["id"]!.GetValue<string>(), CultureInfo.InvariantCulture);
            var tenant = Uuid.Parse(tenantId, CultureInfo.InvariantCulture);
            await using var scope = services.CreateAsyncScope();
            var member = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
                .HydrateAsync(new Member(tenant, userId));
            var access = await scope.ServiceProvider.GetRequiredService<IMemberAccessReader>()
                .ReadAsync(tenant, RbacIds.Member(tenant, userId));
            var source = new List<string>();
            await foreach (var record in scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                               .ReadAsync(EventStreamPattern.ForPattern(tenantId), ProjectionCheckpoint.Start.Cursor,
                                   CancellationToken.None))
                source.Add(record.Event switch
                {
                    RolePermissionAssigned permission => $"{permission.GetType().Name}:{permission.RoleId}:{permission.Permission}",
                    TeamMemberAssigned assigned => $"{assigned.GetType().Name}:{assigned.TeamId}:{assigned.MemberId}",
                    _ => record.Event.GetType().Name,
                });
            throw new Xunit.Sdk.XunitException($"{failure.Message}\n" +
                $"Source member registered={member.IsRegistered}, affiliation={member.Affiliation}, suspended={member.IsSuspended}\n" +
                $"Projected paths={string.Join(';', access.Select(edge => $"{edge.TeamId}:{edge.RoleId}:{string.Join(',', edge.Permissions)}"))}\n" +
                $"Tenant source={string.Join(',', source)}");
        }
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.ForTenant(tenantId).PutAsJsonAsync($"/v1/programs/{Uuid.CreateVersion4()}", new
            {
                name = "Recovery program",
                plan = Plan("Recovery source advisor"),
            });
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadObjectAsync(response);
                var programId = Assert.IsType<string>(body["program_id"]?.GetValue<string>());
                return programId;
            }

            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                await response.Content.ReadAsStringAsync());
            await Task.Delay(250);
        }

        throw new TimeoutException("The program was not created before authorization projected.");
    }

    static async Task ReviseProgramAsync(TenantHttpClient client, string programId)
    {
        using var response = await client.PutAsJsonAsync(
            $"/v1/revisions/{Uuid.CreateVersion4()}", new
            {
                program_id = programId,
                expected_revision = 1,
                name = "Recovered program",
                plan = Plan("Recovery restored advisor"),
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    static async Task<BoundaryRegistrationSnapshot> CreateBoundaryAsync(TenantHttpClient client,
        string programId)
    {
        using var response = await client.PutAsJsonAsync($"/v1/programs/{programId}/boundary", new
        {
            content = new
            {
                statement = "Recovery setup-work boundary",
                engagement_stage = "readiness",
                trust_services_categories = SecurityCategory,
                entries = Array.Empty<object>(),
            },
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadObjectAsync(response);
        return new BoundaryRegistrationSnapshot(
            Assert.IsType<string>(body["boundary_id"]?.GetValue<string>()),
            Assert.IsType<string>(body["draft_version_id"]?.GetValue<string>()));
    }

    static async Task<JsonObject> WaitForProgramAsync(TenantHttpClient client, string programId, long revision)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/v1/programs/{programId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadObjectAsync(response);
                if (body["revision"]?.GetValue<long>() == revision)
                    return body;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"The program projection did not reach revision {revision}.");
    }

    static async Task<JsonObject> WaitForHistoryAsync(TenantHttpClient client, string programId, int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/v1/revisions?program_id={programId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadObjectAsync(response);
                if (body["items"] is JsonArray { Count: var actual } && actual == count)
                    return body;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException($"The program history did not reach {count} revisions.");
    }

    static async Task<JsonObject> WaitForSetupWorkAsync(TenantHttpClient client, string programId,
        string boundaryId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/v1/setup-work?program_id={programId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var body = await ReadObjectAsync(response);
                if (body["items"] is JsonArray items && items.Any(item =>
                        item?["code"]?.GetValue<string>() == "approve_system_boundary" &&
                        item["source_id"]?.GetValue<string>() == boundaryId))
                    return body;
            }

            await Task.Delay(250);
        }

        throw new TimeoutException("The setup-work projection did not reach the boundary source.");
    }

    static async Task WaitForTenantAdministrationAsync(HttpClient client, string tenantId)
    {
        var parsedTenantId = Uuid.Parse(tenantId, CultureInfo.InvariantCulture);
        var administratorsTeamId = BuiltInRbac.AdministratorsTeamId(parsedTenantId);
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        string? lastResponse = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.ForTenant(tenantId).GetAsync($"/v1/teams/{administratorsTeamId}");
            if (response.StatusCode == HttpStatusCode.OK)
                return;

            lastResponse = $"{(int)response.StatusCode} " +
                           await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
                lastResponse);
            await Task.Delay(250);
        }

        throw new TimeoutException(
            $"The restored tenant administration was not readable: {lastResponse}");
    }

    static async Task<IReadOnlyList<DomainEventRecord>> ReadProgramEventsAsync(
        WebApplicationFactory<Program> factory, string tenantId, string programId)
    {
        var events = new List<DomainEventRecord>();
        var store = factory.Services.GetRequiredService<IEventStore>();
        await foreach (var record in store.ReadAsync(
                           new EventStreamAddress(tenantId, "programs", programId), 0,
                           CancellationToken.None))
        {
            events.Add(record);
        }

        return events;
    }

    static async Task<IReadOnlyList<DomainEventRecord>> ReadBoundaryEventsAsync(
        WebApplicationFactory<Program> factory, string tenantId, string boundaryId)
    {
        var events = new List<DomainEventRecord>();
        var store = factory.Services.GetRequiredService<IEventStore>();
        await foreach (var record in store.ReadAsync(
                           new EventStreamAddress(tenantId, "boundaries", boundaryId), 0,
                           CancellationToken.None))
        {
            events.Add(record);
        }

        return events;
    }

    static async Task AssertReplayedProjectionAsync(IServiceProvider sourceServices, string tenantId,
        string programId, ProgramProjectionSnapshot expected,
        BoundaryRegistrationSnapshot expectedBoundary)
    {
        var tenant = Uuid.Parse(tenantId, CultureInfo.InvariantCulture);
        var program = Uuid.Parse(programId, CultureInfo.InvariantCulture);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            [.. CassieProgramSchema.Statements, .. CassieBoundarySchema.Statements]);
        await using var sourceScope = sourceServices.CreateAsyncScope();
        using var replay = BuildReplayWorker(sourceScope.ServiceProvider, database.Database, tenant);
        await replay.StartAsync();
        try
        {
            var (current, revisions, boundary) = await WaitForReplayedProgramAsync(replay.Services,
                tenant, program, expected.Revisions.Count,
                Uuid.Parse(expectedBoundary.BoundaryId, CultureInfo.InvariantCulture));
            Assert.Equal(expected.Name, current.Name);
            Assert.Equal(expected.Revision, current.Revision);
            Assert.Equal(expected.Plan, Snapshot(current.Plan));
            Assert.Equal(expected.Revisions,
                revisions.Select(static revision => new ProgramRevisionSnapshot(revision.Revision,
                    revision.Name, Snapshot(revision.Plan))).ToArray());
            Assert.Equal(program, boundary.ProgramId);
            Assert.Equal(1, boundary.Revision);
            Assert.NotNull(boundary.Draft);
            Assert.Equal(Uuid.Parse(expectedBoundary.DraftVersionId, CultureInfo.InvariantCulture),
                boundary.Draft.VersionId);
        }
        finally
        {
            await replay.StopAsync();
        }
    }

    static IHost BuildReplayWorker(IServiceProvider sourceServices, CassieProjectionDatabase database, Uuid tenant)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Services.AddSingleton(sourceServices.GetRequiredService<IDomainEventReader>());
        builder.Services.AddSingleton(sourceServices.GetRequiredService<IImmutableContentStore>());
        builder.Services.AddSingleton(sourceServices.GetRequiredService<BoundaryReader>());
        builder.Services.AddSingleton(database);
        builder.Services.AddSingleton<IKvClient, InMemoryKvClient>();
        builder.Services.AddSingleton<ITenantDirectory>(new StaticTenantDirectory(
            new TenantId(tenant.ToString())));
        builder.Services.AddScoped<CassieProgramDirectory>();
        builder.Services.AddScoped<IProgramDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddScoped<IProgramDirectoryReader>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddScoped<CassieBoundaryDirectory>();
        builder.Services.AddScoped<IBoundaryDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieBoundaryDirectory>());
        builder.Services.AddScoped<IBoundaryDirectoryReader>(provider =>
            provider.GetRequiredService<CassieBoundaryDirectory>());
        builder.Services.AddPortia()
            .AddProjector<ProgramDirectoryProjector, IProgramDirectoryProjection>(
                new CheckpointIdentity("ProgramDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<BoundaryDirectoryProjector, IBoundaryDirectoryProjection>(
                new CheckpointIdentity("BoundaryDirectoryV3", EventStreamPattern.ForTenant()))
            .UseSingleProcessWorkloads()
            .AddWorkers();
        return builder.Build();
    }

    static async Task<(ProgramView Current, IReadOnlyList<ProgramRevisionView> Revisions,
        BoundaryView Boundary)>
        WaitForReplayedProgramAsync(IServiceProvider services, Uuid tenantId, Uuid programId,
            int expectedRevisionCount, Uuid boundaryId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(120);
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var scope = services.CreateScope();
            var directory = scope.ServiceProvider.GetRequiredService<IProgramDirectoryReader>();
            var boundaries = scope.ServiceProvider.GetRequiredService<IBoundaryDirectoryReader>();
            var current = await directory.GetAsync(tenantId, programId);
            var history = await directory.ListRevisionsAsync(tenantId, programId, 200, null);
            var boundary = await boundaries.GetAsync(tenantId, boundaryId);
            if (current is not null && history is { } page && page.Items.Length == expectedRevisionCount &&
                boundary is not null)
                return (current, page.Items, boundary);

            await Task.Delay(250);
        }

        throw new TimeoutException("The isolated replay projection did not reach the restored source.");
    }

    static HttpClient CreateClient(WebApplicationFactory<Program> factory, bool splitHosts)
    {
        if (!splitHosts)
            return factory.CreateClient();

        var priorMode = TestHostMode.Current;
        try
        {
            TestHostMode.Set("api");
            return factory.CreateClient();
        }
        finally
        {
            TestHostMode.Set(priorMode);
        }
    }

    static async Task StopAndDisposeAsync(IHost? worker)
    {
        if (worker is null)
            return;

        await worker.StopAsync();
        worker.Dispose();
    }

    static string EventReaderVersion() => typeof(ProgramDirectoryProjector).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? throw new InvalidOperationException("The program event-reader has no version.");

    static async Task<JsonObject> ReadObjectAsync(HttpResponseMessage response) => Assert.IsType<JsonObject>(
        JsonNode.Parse(await response.Content.ReadAsStringAsync()));

    static object Plan(string readinessAdvisor) => new
    {
        target_readiness_date = "2027-01-31",
        target_type_i_as_of_date = "2027-03-31",
        target_type_ii_start_date = "2027-04-01",
        target_type_ii_end_date = "2028-03-31",
        readiness_advisor = readinessAdvisor,
        audit_firm = "Recovery audit firm",
    };

    static ProgramProjectionSnapshot Snapshot(JsonObject current, JsonObject history) => new(
        Assert.IsType<string>(current["name"]?.GetValue<string>()),
        Assert.IsType<long>(current["revision"]?.GetValue<long>()),
        Snapshot(current["plan"]?.AsObject()),
        history["items"]?.AsArray().Select(static item => new ProgramRevisionSnapshot(
            Assert.IsType<long>(item?["revision"]?.GetValue<long>()),
            Assert.IsType<string>(item?["name"]?.GetValue<string>()),
            Snapshot(item?["plan"]?.AsObject()))).ToArray() ?? []);

    static ProgramPlanSnapshot Snapshot(ProgramPlan plan) => new(
        Date(plan.TargetReadinessDate),
        Date(plan.TargetTypeIAsOfDate),
        Date(plan.TargetTypeIIStartDate),
        Date(plan.TargetTypeIIEndDate),
        plan.ReadinessAdvisor,
        plan.AuditFirm);

    static ProgramPlanSnapshot Snapshot(JsonObject? plan) => new(
        Text(plan?["target_readiness_date"]),
        Text(plan?["target_type_i_as_of_date"]),
        Text(plan?["target_type_ii_start_date"]),
        Text(plan?["target_type_ii_end_date"]),
        Text(plan?["readiness_advisor"]),
        Text(plan?["audit_firm"]));

    static string? Date(DateOnly? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    static string? Text(JsonNode? value) => value?.GetValue<string>();

    sealed class StaticTenantDirectory(TenantId tenant) : ITenantDirectory
    {
        public async IAsyncEnumerable<TenantId> GetActiveTenantsAsync(
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            yield return tenant;
            await Task.CompletedTask;
        }

        public async IAsyncEnumerable<TenantLifecycleChange> WatchAsync(
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            yield break;
        }
    }

    sealed record ProgramProjectionSnapshot(string Name, long Revision, ProgramPlanSnapshot Plan,
        IReadOnlyList<ProgramRevisionSnapshot> Revisions);

    sealed record ProgramRevisionSnapshot(long Revision, string Name, ProgramPlanSnapshot Plan);

    sealed record ProgramPlanSnapshot(string? TargetReadinessDate, string? TargetTypeIAsOfDate,
        string? TargetTypeIIStartDate, string? TargetTypeIIEndDate, string? ReadinessAdvisor,
        string? AuditFirm);

    sealed record BoundaryRegistrationSnapshot(string BoundaryId, string DraftVersionId);
}
