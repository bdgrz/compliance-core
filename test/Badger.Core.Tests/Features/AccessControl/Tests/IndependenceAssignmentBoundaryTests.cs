using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class IndependenceAssignmentBoundaryTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid ClientUser = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("http")]
    [InlineData("mcp")]
    public async Task ShouldMapPersonPracticeConflictToPortiaConflictGivenAssignmentBoundary(string transport)
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test",
        }).Build();
        services.AddCompliance(configuration, developerAuthentication: true);
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(true));
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var actor = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("iss", "bdgrz"), new Claim("sub", ClientUser.ToString())], "BdgrzSession"));

        // The retained synthetic acceptance and current directory intentionally disagree on practice.
        // This exercises the defensive history wall without asserting any firm rule-set values.
        var (conflictingStaff, priorEngagementId) = await AttestAssignmentHistoryFixture.SeedAcceptedAsync(provider,
            Tenant, Uuid.CreateVersion4());
        var operatorActor = ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Synthetic operator");
        var newLead = new FirmStaffMemberView(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "advisory",
            "Synthetic current directory source", true, 1, operatorActor, Now);
        await FirmStaffFacts.RegisterAsync(provider, conflictingStaff.StaffMemberId, conflictingStaff.UserId,
            "advisory", "Synthetic current directory source", operatorActor, Now);
        await FirmStaffFacts.RegisterAsync(provider, newLead.StaffMemberId, newLead.UserId, "advisory",
            "Synthetic current directory source", operatorActor, Now);

        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var engagementId = Uuid.CreateVersion4();
        var engagementPath = $"/api/v1/tenants/{Tenant}/service-engagements/{engagementId}";
        var created = await bus.DispatchAsync(new CreateServiceEngagement(Tenant, engagementId, 0,
            new ServiceEngagementDraftContent("advisory", "Synthetic scope", new DateOnly(2026, 1, 1), null,
                newLead.StaffMemberId)), new RequestDispatchContext(actor,
            new HttpInvocation("PUT", $"{engagementPath}/create-service-engagement",
                $"{engagementPath}/create-service-engagement", "synthetic")), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);

        var command = Uuid.CreateVersion4();
        RequestInvocation invocation = transport == "http"
            ? new HttpInvocation("PUT", $"{engagementPath}/propose-service-engagement-staff/{command}",
                $"{engagementPath}/propose-service-engagement-staff/{command}", "synthetic")
            : new McpInvocation("bdgrz.service-engagement.staff.propose");

        // Act
        var result = await bus.DispatchAsync(new ProposeServiceEngagementStaff(command, Tenant, engagementId,
            conflictingStaff.StaffMemberId, 1), new RequestDispatchContext(actor, invocation), CancellationToken.None);
        var retained = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(Tenant, engagementId), CancellationToken.None);
        var draft = await scope.ServiceProvider.GetRequiredService<ServiceEngagementViews>()
            .GetAsync(Tenant, engagementId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Contains(IndependenceCompartments.PersonExclusivityRuleId, result.Error!.Message,
            StringComparison.Ordinal);
        Assert.Contains(priorEngagementId.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Contains(conflictingStaff.StaffMemberId.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Contains(conflictingStaff.UserId.ToString(), result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(1UL, retained.Revision);
        Assert.Equal("draft", draft!.Status);
        Assert.Equal(newLead.StaffMemberId, Assert.Single(draft.Staff).StaffMemberId);
    }
}
