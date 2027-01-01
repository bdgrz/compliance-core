using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Readers;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Readiness.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ReadinessNativeHttpTests
{
    [Fact]
    public async Task ShouldReplayOriginal200PlanBytesAndRequireCurrentPermissionGivenLaterPlan()
    {
        // Arrange
        await using var source = ReadinessTestServices.Build();
        await using var scope = source.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var events = services.GetRequiredService<IEventStore>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var reader = services.GetRequiredService<IAggregateReader>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var assessment = Uuid.CreateVersion4();
        var gap = new ReadinessGapView(Uuid.CreateVersion4(), "missing_input", "risks", "risk_reviewed", "Review risks.", []);
        await SeedProgramAsync(source, tenant, program);
        await ReadinessSeed.AdoptAsync(reader, services.GetRequiredService<IAggregateExecutor>(), content, tenant,
            program, assessment, new ReadinessEvaluation([], [], [gap], new string('a', 64)), DateTimeOffset.UtcNow,
            Uuid.CreateVersion4(), DateTimeOffset.UtcNow);
        var permissions = new MutablePermissions();
        await using var factory = Factory(events, content, permissions);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "readiness-plan-native@example.test"), CultureInfo.InvariantCulture);
        await ProgramManagementServices.SeedAsync(source, new Member(tenant, user), member => member.Register());
        var request = new PlanReadinessGap(Uuid.CreateVersion4(), tenant, program, gap.GapId, 0,
            RbacIds.Member(tenant, user), DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), "Original plan.");
        var prefix = $"/api/v1/tenants/{tenant}/programs/{program}/readiness/gaps/{gap.GapId}/plan-readiness-gap";
        var route = $"{prefix}/{request.CommandId}";
        using var first = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.PlanReadinessGap));
        var original = await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        var later = request with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 1, Action = "Later plan." };
        using var advanced = await PutAsync(client, $"{prefix}/{later.CommandId}", JsonSerializer.Serialize(later, ComplianceCoreJsonContext.Default.PlanReadinessGap));

        // Act
        using var replay = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.PlanReadinessGap));
        using var changed = await PutAsync(client, route, JsonSerializer.Serialize(request with { Action = "Changed intent." }, ComplianceCoreJsonContext.Default.PlanReadinessGap));
        permissions.Allowed = false;
        using var denied = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.PlanReadinessGap));
        using var anonymous = factory.CreateClient();
        using var unauthenticated = await PutAsync(anonymous, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.PlanReadinessGap));
        var owner = await reader.HydrateAsync(new ReadinessGapPlan(tenant, program, gap.GapId, request.CommandId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, advanced.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(2, owner.Revision);
        var descriptor = await FirstResponses.ReplayAsync(content, tenant.ToString(), owner.Acceptance.SelectedOperation!.FirstResponse!,
            TestContext.Current.CancellationToken);
        var stored = await content.ReadVerifiedAsync(tenant.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content,
            TestContext.Current.CancellationToken);
        Assert.Equal(stored.ToArray(), original);
        Assert.Equal(200, descriptor.HttpStatus);
    }

    [Fact]
    public async Task ShouldReplayOriginal202BytesGivenCompletedRunAndLaterAdoption()
    {
        // Arrange
        await using var source = ReadinessTestServices.Build();
        await using var scope = source.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var events = services.GetRequiredService<IEventStore>();
        var content = services.GetRequiredService<IImmutableContentStore>();
        var reader = services.GetRequiredService<IAggregateReader>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        await SeedProgramAsync(source, tenant, program);
        var permissions = new MutablePermissions();
        await using var factory = Factory(events, content, permissions);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "readiness-run-native@example.test"), CultureInfo.InvariantCulture);
        await ProgramManagementServices.SeedAsync(source, new Member(tenant, user), member => member.Register());
        var request = new RunReadinessAssessment(Uuid.CreateVersion4(), tenant, program, 0);
        var route = $"/api/v1/tenants/{tenant}/programs/{program}/readiness/assessments/{request.AssessmentId}";
        using var first = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.RunReadinessAssessment));
        var original = await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var completed = await ReadinessProcesses.RunRunAsync(source, tenant, program, request.AssessmentId,
            TestContext.Current.CancellationToken);
        Assert.Equal(Badger.Features.Processes.Processes.ProcessState.Completed, completed.State);
        await ReadinessSeed.AdoptAsync(reader, services.GetRequiredService<IAggregateExecutor>(), content, tenant,
            program, Uuid.CreateVersion4(), new ReadinessEvaluation([], [], [], new string('a', 64)), DateTimeOffset.UtcNow,
            Uuid.CreateVersion4(), DateTimeOffset.UtcNow);
        var before = await reader.HydrateAsync(new ProgramReadiness(tenant, program, request.AssessmentId), TestContext.Current.CancellationToken);

        // Act
        using var replay = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.RunReadinessAssessment));
        permissions.Allowed = false;
        using var denied = await PutAsync(client, route, JsonSerializer.Serialize(request, ComplianceCoreJsonContext.Default.RunReadinessAssessment));
        var after = await reader.HydrateAsync(new ProgramReadiness(tenant, program, request.AssessmentId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(first.Headers.Location, replay.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        var descriptor = await FirstResponses.ReplayAsync(content, tenant.ToString(), after.Acceptance.SelectedOperation!.FirstResponse!,
            TestContext.Current.CancellationToken);
        var stored = await content.ReadVerifiedAsync(tenant.ToString(), Assert.IsType<StandardResponseBody>(descriptor.Body).Content,
            TestContext.Current.CancellationToken);
        Assert.Equal(stored.ToArray(), original);
        Assert.Equal(202, descriptor.HttpStatus);
    }

    static Task SeedProgramAsync(IServiceProvider provider, Uuid tenant, Uuid program) =>
        ProgramManagementServices.SeedAsync(provider, new ProgramRules(tenant, program), owner =>
        {
            Assert.Null(owner.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
                Uuid.CreateVersion4(), "Program author", DateTimeOffset.UtcNow));
            return Result.Success;
        });

    static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<global::Program> Factory(IEventStore events,
        IImmutableContentStore content, MutablePermissions permissions) => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEventStore>();
            services.RemoveAll<IDomainEventReader>();
            services.RemoveAll<IImmutableContentStore>();
            services.AddSingleton(events);
            services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            services.AddSingleton(content);
            services.AddSingleton<IReadinessSourceReader>(new EmptySources());
            services.RemoveAll<IPermissionAuthorizer>();
            services.AddSingleton<IPermissionAuthorizer>(permissions);
            services.RemoveAll<IAccessGrantPermissionAuthorizer>();
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(permissions));
        }));

    static async Task<HttpResponseMessage> PutAsync(HttpClient client, string route, string json)
    {
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PutAsync(route, body);
    }

    sealed class EmptySources : IReadinessSourceReader
    {
        public ValueTask<Result<ReadinessSourceSet>> ReadAsync(Uuid tenantId, Uuid programId, DateTimeOffset asOf,
            CancellationToken ct = default) => ValueTask.FromResult(Result<ReadinessSourceSet>.Success(ReadinessSourceSet.Empty));
    }

    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}
