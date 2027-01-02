using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Badger.Tests.E2E;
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
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Work.Tests;

[Trait("Category", "WebIntegration")]
public sealed class WorkDigestAuthorizationHttpTests
{
    [Fact]
    public async Task ShouldReadUnknownOutcomeOfTheMemberWeekGivenOperator()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();

        // Act
        using var read = await fixture.Client.GetAsync(fixture.StatusRoute, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using var status = JsonDocument.Parse(await read.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(fixture.Tenant.ToString(), status.RootElement.GetProperty("tenant_id").GetString());
        Assert.Equal(fixture.Member.ToString(), status.RootElement.GetProperty("member_id").GetString());
        Assert.Equal("2026-10-12", status.RootElement.GetProperty("week_of").GetString());
        Assert.Equal("unknown", status.RootElement.GetProperty("status").GetString());
        Assert.Equal(1, status.RootElement.GetProperty("attempts").GetInt32());
        Assert.Equal(3, status.RootElement.GetProperty("revision").GetInt64());
    }

    [Fact]
    public async Task ShouldRefuseStatusGivenDeniedOrAnonymousCaller()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.LoginAndSeedAsync();
        fixture.Operators.Allowed = false;

        // Act
        using var denied = await fixture.Client.GetAsync(fixture.StatusRoute, TestContext.Current.CancellationToken);
        using var anonymous = fixture.Factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync(fixture.StatusRoute, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    [Fact]
    public async Task ShouldOfferNoWayToSendADigestAgainGivenOpenApiContract()
    {
        // Arrange
        await using var fixture = new Fixture();

        // Act
        using var document = JsonDocument.Parse(await fixture.Client.GetStringAsync("/openapi/v1.json", TestContext.Current.CancellationToken));

        // Assert
        var digestPaths = document.RootElement.GetProperty("paths").EnumerateObject()
            .Where(static path => path.Name.Contains("work-digest-dispatches", StringComparison.Ordinal)).ToArray();
        var status = Assert.Single(digestPaths);
        Assert.Equal(["get"], status.Value.EnumerateObject().Select(static operation => operation.Name));
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly InMemoryEventStore _events = new();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Member { get; } = Uuid.CreateVersion4();
        public DateOnly Week { get; } = new(2026, 10, 12);
        public DateTimeOffset At { get; } = new(2026, 10, 12, 9, 0, 0, TimeSpan.Zero);
        public OperatorAccess Operators { get; } = new();
        public WebApplicationFactory<global::Program> Factory { get; }
        public HttpClient Client { get; }
        public string StatusRoute => $"/v1/system/members/{Member}/work-digest-dispatches?week_of=2026-10-12";
        public Fixture()
        {
            Factory = ProviderHttpMcpTests.CreateFactory().WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEventStore>();
                services.RemoveAll<IDomainEventReader>();
                services.AddSingleton<IEventStore>(_events);
                services.AddSingleton<IDomainEventReader>(_events);
                services.RemoveAll<IPlatformOperatorAccess>();
                services.AddSingleton<IPlatformOperatorAccess>(Operators);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(new Clock(At.AddMinutes(3)));
            }));
            Client = Factory.CreateClient();
        }
        public async Task LoginAndSeedAsync()
        {
            _ = Uuid.Parse(await TenantInvitationTestSupport.LoginAsync(Client, "digest-operator@example.test"), CultureInfo.InvariantCulture);
            Client.DefaultRequestHeaders.Add("Tenant-Id", Tenant.ToString());
            await MutateAsync(owner => owner.Schedule(new WorkDigestScheduleWindow(Week, "UTC", At), TimeSpan.FromDays(1), At));
            await MutateAsync(owner => owner.StartAttempt(At.AddMinutes(1)));
            await MutateAsync(owner => owner.RecordUnknown(At.AddMinutes(2), "ambiguous"));
        }
        public async Task MutateAsync(Func<WeeklyWorkDigest, bool> mutation)
        {
            await using var scope = Factory.Services.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(new WeeklyWorkDigest(Tenant, Member, Week), owner =>
            {
                Assert.True(mutation(owner));
                return AggregateOutcome.Commit(Result.Success);
            }, new Cntryl.Portia.RequestContext<Mutation>(new Mutation(), RequestActor.System));
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
        }
    }
    sealed record Mutation : IRequest;
    sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
    sealed class OperatorAccess : IPlatformOperatorAccess
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }
}
