using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Readers;
using Badger.Tests.E2E;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "WebIntegration")]
public sealed class ProfessionalDutyTransportTests
{
    const string Duty = FirmProfessionalDuty.RuleRatifier;

    [Fact]
    public async Task ShouldAcknowledgeWith202AndReplayExactBodyGivenRecordRoute()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var (user, staff, designation) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await LoginAndSeedAsync(factory, client);
        await FirmStaffFacts.RegisterAsync(factory.Services, staff, user);
        var assertion = Active(designation, user);
        var path = RecordPath(assertion);

        // Act
        using var first = await client.PutAsync(path, Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var retried = await client.PutAsync(path, Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        var retryText = await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var changed = await client.PutAsync(path, Body(assertion, 1), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(firstText, retryText);
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);
        using var document = JsonDocument.Parse(firstText);
        var operation = assertion.Evidence.AssertionId.ToString();
        Assert.Equal(operation, document.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal($"/api/v1/platform/operations/{operation}", document.RootElement.GetProperty("status_url").GetString());
        Assert.Equal($"/api/v1/platform/operations/{operation}", first.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task ShouldAcknowledgeWith202AndReplayExactBodyGivenRevokeRouteAfterLaterChange()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var (user, staff, designation) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await LoginAndSeedAsync(factory, client);
        await FirmStaffFacts.RegisterAsync(factory.Services, staff, user);
        var active = Active(designation, user);
        using var recorded = await client.PutAsync(RecordPath(active), Body(active, 0), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, recorded.StatusCode);
        await ProfessionalDutyFacts.RunProcessAsync(factory.Services, user, Duty, null, active.Evidence.AssertionId);
        var revocation = ProfessionalDutyAssertionTestIssuer.Issue(designation, user, Duty, null, 2, "revoked",
            active.Evidence.AssertionId, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(30));
        var path = $"/api/v1/platform/firm-professional-duties/{designation}/assertion-revocations/{revocation.Evidence.AssertionId}";

        // Act
        using var first = await client.PutAsync(path, Body(revocation, 1), cancellationToken: TestContext.Current.CancellationToken);
        var firstText = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        await ProfessionalDutyFacts.RunProcessAsync(factory.Services, user, Duty, null, revocation.Evidence.AssertionId);
        using var retried = await client.PutAsync(path, Body(revocation, 1), cancellationToken: TestContext.Current.CancellationToken);
        using var stale = await client.PutAsync(path, Body(revocation, 2), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, retried.StatusCode);
        Assert.Equal(firstText, await retried.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal($"/api/v1/platform/operations/{revocation.Evidence.AssertionId}",
            first.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task ShouldRejectGivenRouteIdentityThatDiffersFromSignedAssertionOrOldRoutes()
    {
        // Arrange
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var (user, staff, designation) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await LoginAndSeedAsync(factory, client);
        await FirmStaffFacts.RegisterAsync(factory.Services, staff, user);
        var assertion = Active(designation, user);

        // Act
        using var otherAssertion = await client.PutAsync(
            $"/api/v1/platform/firm-professional-duties/{designation}/assertions/{Uuid.CreateVersion4()}",
            Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        using var otherDesignation = await client.PutAsync(
            $"/api/v1/platform/firm-professional-duties/{Uuid.CreateVersion4()}/assertions/{assertion.Evidence.AssertionId}",
            Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        using var malformed = await client.PutAsync(
            $"/api/v1/platform/firm-professional-duties/{designation}/assertions/malformed", Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        using var oldRecord = await client.PutAsync($"/api/v1/platform/firm-professional-duties/{designation}",
            Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);
        using var oldRevoke = await client.PostAsync(
            $"/api/v1/platform/firm-professional-duties/{designation}/revocation", Body(assertion, 0), cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, otherAssertion.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherDesignation.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, oldRecord.StatusCode);
        Assert.True(oldRevoke.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
    }

    static string RecordPath(ProfessionalDutyAssertionTestIssuer.SignedAssertion assertion) =>
        $"/api/v1/platform/firm-professional-duties/{assertion.Evidence.DesignationId}/assertions/{assertion.Evidence.AssertionId}";

    static ProfessionalDutyAssertionTestIssuer.SignedAssertion Active(Uuid designation, Uuid user) =>
        ProfessionalDutyAssertionTestIssuer.Issue(designation, user, Duty, null, 1, "active", null,
            DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(30));

    static StringContent Body(ProfessionalDutyAssertionTestIssuer.SignedAssertion assertion, int revision) =>
        new("{\"signed_assertion\":\"" + assertion.Token + "\",\"expected_revision\":" +
            revision.ToString(CultureInfo.InvariantCulture) + "}", Encoding.UTF8, "application/json");

    static WebApplicationFactory<Program> Factory() => ProviderHttpMcpTests.CreateFactory()
        .WithWebHostBuilder(builder =>
        {
            var values = new Dictionary<string, string?>();
            ProfessionalDutyAssertionTestIssuer.AddConfiguration(values);
            foreach (var (key, value) in values)
                builder.UseSetting(key, value);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPlatformUserDirectoryReader>();
                services.AddSingleton<IPlatformUserDirectoryReader, ExistingUsers>();
            });
        });

    static async Task LoginAndSeedAsync(WebApplicationFactory<Program> factory, HttpClient client)
    {
        var actor = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(client, "professional-duty-transport@example.com"),
            CultureInfo.InvariantCulture);
        await using var scope = factory.Services.CreateAsyncScope();
        var operation = Uuid.CreateVersion4();
        var context = new RequestDispatchContext(RequestActor.System);
        Assert.True((await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(
            new PlatformOperator(actor, operation), owner => AggregateOutcome.CommitOnSuccess(owner.GrantBootstrap(
                operation, 0, Uuid.CreateVersion4(), new ActorAttribution("portia:system", "Portia"))), context)).IsSuccess);
    }

    sealed class ExistingUsers : IPlatformUserDirectoryReader
    {
        public ValueTask<bool> ExistsAsync(Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(true);
    }
}
