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
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AdvisorCollaboration.Tests;

[Trait("Category", "WebIntegration")]
public sealed class AdvisorNativeHttpTests
{
    [Fact]
    public async Task ShouldReplayOriginalUnitAndRequireCurrentPermissionGivenClosedHandoffHttpRetry()
    {
        // Arrange
        await using var source = new AdvisorHost();
        var (handoffId, _) = await source.SeedReadyAsync();
        var permissions = new CurrentPermission();
        await using var factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.RemoveAll<IImmutableContentStore>();
                services.AddSingleton(source.Services.GetRequiredService<IEventStore>());
                services.AddSingleton(source.Events);
                services.AddSingleton(source.Content);
                services.RemoveAll<IPermissionAuthorizer>();
                services.AddSingleton<IPermissionAuthorizer>(permissions);
                services.RemoveAll<IAccessGrantPermissionAuthorizer>();
                services.AddSingleton<IAccessGrantPermissionAuthorizer>(provider =>
                    new PermissionBackedAccessGrantPermissionAuthorizer(provider.GetRequiredService<IPermissionAuthorizer>()));
            }));
        using var client = factory.CreateClient();
        var user = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "advisor-http@example.test"), CultureInfo.InvariantCulture);
        var program = new ProgramRules(source.TenantId, source.ProgramId);
        Assert.Null(program.Create("Advisor HTTP", new ProgramPlan(null, null, null, null, null, null),
            RbacIds.Member(source.TenantId, user), "Program author", source.Clock.GetUtcNow()));
        await ProgramSeeds.WriteAsync(source.Reader, source.Writer, source.Events, source.Content, program);
        var request = new CloseAdvisorHandoff(Uuid.CreateVersion4(), source.TenantId, source.ProgramId,
            handoffId, "The review is complete", 2);
        var route = $"/api/v1/tenants/{source.TenantId}/programs/{source.ProgramId}/advisor-handoffs/{handoffId}/closures/{request.CommandId}";
        Task<HttpResponseMessage> SendAsync(CloseAdvisorHandoff value) => client.PutAsync(route,
            new StringContent(JsonSerializer.Serialize(value, ComplianceCoreJsonContext.Default.CloseAdvisorHandoff), Encoding.UTF8, "application/json"));

        // Act
        using var first = await SendAsync(request);
        using var retry = await SendAsync(request);
        using var changed = await SendAsync(request with { Rationale = "Another authored intent" });
        permissions.Allowed = false;
        using var denied = await SendAsync(request);
        var stream = new AdvisorHandoff(source.TenantId, source.ProgramId, handoffId).Stream;
        var closed = Assert.Single(await source.EventsAsync<AdvisorHandoffClosed>(stream));
        var original = await FirstResponses.ReplayAsync(source.Content, source.TenantId.ToString(), closed.FirstResponse!, TestContext.Current.CancellationToken);
        var bytes = await source.Content.ReadVerifiedAsync(source.TenantId.ToString(), Assert.IsType<StandardResponseBody>(original.Body).Content, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(first.StatusCode == HttpStatusCode.OK, await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(bytes.ToArray(), await first.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(bytes.ToArray(), await retry.Content.ReadAsByteArrayAsync(cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(3, (await source.Handoffs.ReadAsync(source.TenantId, source.ProgramId, handoffId, TestContext.Current.CancellationToken)).Revision);
    }

    sealed class CurrentPermission : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}
