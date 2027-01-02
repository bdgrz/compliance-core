using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text;
using Badger.Tests.E2E;
using Badger.Tests.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Risks.Services;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.Risks.Tests;

[Trait("Category", "WebIntegration")]
public sealed class RiskTreatmentActionHttpTests
{
    [Fact]
    public async Task ShouldReturnOriginal200BytesAndRequireCurrentGrantGivenActionRetryAfterLaterRevision()
    {
        // Arrange
        var source = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = source.Provider;
        await SeedProgramAsync(source);
        await using var scope = provider.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<IEventStore>();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var permissions = new MutablePermissions();
        await using var factory = Factory(events, content, permissions);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "action-native-http@example.test"), CultureInfo.InvariantCulture);
        await ProgramManagementServices.SeedAsync(provider, new Member(source.TenantId, user), member => member.Register());
        var worker = await source.SeedMemberAsync();
        var creation = source.AddAction(worker, [], 0);
        var creationRoute = $"/v1/risks/{source.RiskId}/treatment-actions/{creation.ActionId}";
        using var first = await PutAsync(client, source.TenantId, creationRoute, JsonSerializer.Serialize(creation,
            ComplianceCoreJsonContext.Default.AddRiskTreatmentAction));
        var firstBytes = await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        var revision = new ReviseRiskTreatmentAction(Uuid.CreateVersion4(), source.TenantId, source.ProgramId,
            source.RiskId, creation.ActionId, 1, "First revision", "Hardware keys", "Provider export",
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60), worker.MemberId, []);
        var route = $"/v1/risk-treatment-action-revisions/{revision.CommandId}";
        using var revised = await PutAsync(client, source.TenantId, route, JsonSerializer.Serialize(revision,
            ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));
        var later = revision with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 2, Title = "Later revision" };
        using var advanced = await PutAsync(client, source.TenantId, $"/v1/risk-treatment-action-revisions/{later.CommandId}",
            JsonSerializer.Serialize(later, ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));

        // Act
        using var creationRetry = await PutAsync(client, source.TenantId, creationRoute, JsonSerializer.Serialize(creation,
            ComplianceCoreJsonContext.Default.AddRiskTreatmentAction));
        using var revisionRetry = await PutAsync(client, source.TenantId, route, JsonSerializer.Serialize(revision,
            ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));
        using var changed = await PutAsync(client, source.TenantId, route, JsonSerializer.Serialize(revision with { Title = "Changed intent" },
            ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));
        permissions.Allowed = false;
        using var denied = await PutAsync(client, source.TenantId, route, JsonSerializer.Serialize(revision,
            ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));
        using var anonymous = factory.CreateClient();
        using var unauthenticated = await PutAsync(anonymous, source.TenantId, route, JsonSerializer.Serialize(revision,
            ComplianceCoreJsonContext.Default.ReviseRiskTreatmentAction));

        // Assert
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        Assert.Equal(HttpStatusCode.OK, advanced.StatusCode);
        Assert.Equal(HttpStatusCode.OK, creationRetry.StatusCode);
        Assert.Equal(firstBytes, await creationRetry.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, revisionRetry.StatusCode);
        Assert.Equal("{}", await revised.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{}", await revisionRetry.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(3, (await source.ActionAsync(creation.ActionId)).Revision);
    }

    [Fact]
    public async Task ShouldReplayOriginal202BytesGivenHistoricalReviewAfterDecisionAndNewSubmission()
    {
        // Arrange
        var source = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        await using var provider = source.Provider;
        await SeedProgramAsync(source);
        await using var scope = provider.CreateAsyncScope();
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var permissions = new MutablePermissions();
        await using var factory = Factory(scope.ServiceProvider.GetRequiredService<IEventStore>(), content, permissions);
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "action-review-http@example.test"), CultureInfo.InvariantCulture);
        await ProgramManagementServices.SeedAsync(provider, new Member(source.TenantId, user), member => member.Register());
        var worker = await source.SeedMemberAsync();
        var evidence = await source.SeedEvidenceAsync(true, worker);
        var added = await source.Scenario(source.AssessorUserId).When(source.AddAction(worker, [evidence], 0), TestContext.Current.CancellationToken).ExpectSuccess();
        var submitted = await PersonalRiskSignoffTransportTests.HttpAsync(provider, source.AssessorUserId,
            source.Submit(added.Value.ActionId, 1, [evidence]));
        await source.AssignReviewAsync(submitted.Value.SubmissionId, user);
        var review = source.ReviewAction(added.Value.ActionId, 2, RiskStates.Reject);
        var route = $"/v1/risks/{source.RiskId}/treatment-actions/{review.ActionId}/completion-reviews/{review.CommandId}";
        var json = JsonSerializer.Serialize(review, ComplianceCoreJsonContext.Default.ReviewRiskTreatmentActionCompletion);
        using var accepted = await PutAsync(client, source.TenantId, route, json);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var bytes = await accepted.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken);
        var admitted = (await source.ActionAsync(review.ActionId)).PendingReview!;
        var frozen = await FirstResponses.ReplayAsync(content, source.TenantId.ToString(), admitted.FirstResponse!, TestContext.Current.CancellationToken);
        var storedBytes = await content.ReadVerifiedAsync(source.TenantId.ToString(), Assert.IsType<StandardResponseBody>(frozen.Body).Content, TestContext.Current.CancellationToken);
        Assert.Equal(ProcessState.Completed, (await RiskActionProcesses.RunAsync(provider, source.TenantId, review.CommandId, TestContext.Current.CancellationToken)).State);
        await PersonalRiskSignoffTransportTests.HttpAsync(provider, source.AssessorUserId,
            source.Submit(review.ActionId, 4, [evidence]));
        var before = await source.ActionAsync(review.ActionId);

        // Act
        using var replay = await PutAsync(client, source.TenantId, route, json);
        permissions.Allowed = false;
        using var denied = await PutAsync(client, source.TenantId, route, json);

        // Assert
        Assert.Equal(202, frozen.HttpStatus);
        Assert.Equal(HttpStatusCode.Accepted, replay.StatusCode);
        Assert.Equal(bytes, storedBytes.ToArray());
        Assert.Equal(bytes, await replay.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(frozen.ContentType, replay.Content.Headers.ContentType?.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(before.CommittedStreamPosition, (await source.ActionAsync(review.ActionId)).CommittedStreamPosition);
    }

    static Task SeedProgramAsync(RiskGovernanceHandlerTests.Fixture fixture) =>
        ProgramManagementServices.SeedAsync(fixture.Provider, new ProgramRules(fixture.TenantId, fixture.ProgramId),
            program =>
            {
                Assert.Null(program.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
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
            services.RemoveAll<IPermissionAuthorizer>();
            services.AddSingleton<IPermissionAuthorizer>(permissions);
            services.RemoveAll<IAccessGrantPermissionAuthorizer>();
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(permissions));
        }));

    static async Task<HttpResponseMessage> PutAsync(HttpClient client, Uuid tenant, string route, string json)
    {
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.ForTenant(tenant).PutAsync(route, body);
    }

    sealed class MutablePermissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}
