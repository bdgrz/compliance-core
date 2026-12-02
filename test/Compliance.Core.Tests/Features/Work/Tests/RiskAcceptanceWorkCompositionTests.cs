using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.Risks.Commands;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Features.Work.Queries;
namespace Bdgrz.Compliance.Tests.Features.Work.Tests;

public sealed class RiskAcceptanceWorkCompositionTests
{
    [Fact]
    public async Task ShouldDispatchQueueAndAcceptanceThroughAuthorizationGivenProductionComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused",
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance"
        }).Build();
        _ = services.AddCompliance(configuration, developerAuthentication: true);
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var work = Uuid.CreateVersion4();

        // Act
        var list = await bus.SendAsync(new ListWork(tenant, program), RequestActor.Anonymous, TestContext.Current.CancellationToken);
        var get = await bus.SendAsync(new GetWorkItem(tenant, program, work), RequestActor.Anonymous, TestContext.Current.CancellationToken);
        var assign = await bus.SendAsync(new AssignWorkItem(Uuid.CreateVersion4(), tenant, program, work, 0, Uuid.CreateVersion4()),
            RequestActor.Anonymous, TestContext.Current.CancellationToken);
        var accept = await bus.SendAsync(new AcceptRisk(Uuid.CreateVersion4(), tenant, program, Uuid.CreateVersion4(), 3,
            Uuid.CreateVersion4(), "compliance_lead", DateTimeOffset.UtcNow.AddMonths(6), "Recorded rationale"),
            RequestActor.Anonymous, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Unauthorized, list.Error!.Kind);
        Assert.Equal(RequestErrorKind.Unauthorized, get.Error!.Kind);
        Assert.Equal(RequestErrorKind.Unauthorized, assign.Error!.Kind);
        Assert.Equal(RequestErrorKind.Unauthorized, accept.Error!.Kind);
    }
}
