using System.Security.Claims;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Services;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Tests.Features.Tenants.Tests;

public sealed class PlatformPrimaryExpectedRevisionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseWithoutFactGivenNegativeExpectedRevision(bool release)
    {
        // Arrange
        var events = new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        services.AddSingleton(new PlatformOperatorAuthority([], developerAuthentication: false));
        services.AddScoped<PlatformPrimaryOperations>();
        TestHostEnvironment.AddTo(services);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var operations = scope.ServiceProvider.GetRequiredService<PlatformPrimaryOperations>();
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"),
            new Claim("sub", Uuid.CreateVersion4().ToString(), ClaimValueTypes.String, "bdgrz")], "BdgrzSession"));
        var target = Uuid.CreateVersion4();

        // Act
        var result = release
            ? await operations.ReleaseAsync(new RequestContext<ReleasePlatformPrimary>(
                new ReleasePlatformPrimary(target, 1, Uuid.CreateVersion4(), -1, "Coverage"), actor),
                TestContext.Current.CancellationToken)
            : await operations.DesignateAsync(new RequestContext<DesignatePlatformPrimary>(
                new DesignatePlatformPrimary(target, Uuid.CreateVersion4(), -1), actor),
                TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error!.Kind);
        var facts = 0;
        await foreach (var _ in events.ReadAsync(EventStreamPattern.ForPattern("bdgrz"), EventCursor.Start,
            TestContext.Current.CancellationToken))
            facts++;
        Assert.Equal(0, facts);
    }
}
