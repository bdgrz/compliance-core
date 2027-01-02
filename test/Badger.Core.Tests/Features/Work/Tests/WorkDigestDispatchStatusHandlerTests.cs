using System.Security.Claims;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Work.Models;
using Badger.Features.Work.Aggregates;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.Queries;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkDigestDispatchStatusHandlerTests
{
    [Fact]
    public async Task ShouldReadDurableDispatchStatusGivenPlatformOperator()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var operatorId = Uuid.CreateVersion4();
        var weekOf = new DateOnly(2026, 10, 5);
        var scheduledAt = new DateTimeOffset(2026, 10, 5, 13, 0, 0, TimeSpan.Zero);
        await using var provider = BuildProvider(operatorId);
        await SeedDispatchAsync(provider, tenantId, memberId, weekOf, scheduledAt);
        var request = new GetWorkDigestDispatchStatus(tenantId, memberId, weekOf);

        // Act
        var result = await RequestScenario.For(provider).GivenActor(Actor(operatorId))
            .When(request, TestContext.Current.CancellationToken).ExpectAuthorized().ExpectHandled().ExpectSuccess();

        // Assert
        Assert.IsAssignableFrom<IPlatformOperatorRequest>(request);
        Assert.Equal(tenantId, result.Value.TenantId);
        Assert.Equal(memberId, result.Value.MemberId);
        Assert.Equal(weekOf, result.Value.WeekOf);
        Assert.Equal("America/New_York", result.Value.TimeZoneId);
        Assert.Equal(scheduledAt, result.Value.ScheduledAt);
        Assert.Equal("retry_pending", result.Value.Status);
        Assert.Equal(1, result.Value.Attempts);
        Assert.Equal(scheduledAt.AddMinutes(1), result.Value.LastAttemptAt);
        Assert.NotEqual(Uuid.Empty, result.Value.MessageId);
        Assert.Equal(3, result.Value.Revision);
        Assert.Equal(scheduledAt.AddMinutes(7), result.Value.NextAttemptAt);
        Assert.Equal("transient_rejection", result.Value.FailureCode);

        var serializedRequest = JsonSerializer.Serialize(request,
            ComplianceCoreJsonContext.Default.GetWorkDigestDispatchStatus);
        Assert.NotEmpty(serializedRequest);
        var serialized = JsonSerializer.Serialize(result.Value,
            ComplianceCoreJsonContext.Default.WorkDigestDispatchStatusView);
        Assert.DoesNotContain("recipient", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("provider", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("body", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("source", serialized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ShouldDenyDispatchStatusGivenNonOperator()
    {
        // Arrange
        await using var provider = BuildProvider(Uuid.CreateVersion4());
        var request = new GetWorkDigestDispatchStatus(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            new DateOnly(2026, 10, 5));

        // Act
        await RequestScenario.For(provider).GivenActor(Actor(Uuid.CreateVersion4()))
            .When(request, TestContext.Current.CancellationToken).ExpectDenied(RequestErrorKind.Forbidden).ExpectNotHandled();

        // Assert
    }

    [Fact]
    public async Task ShouldReturnNotScheduledStatusGivenUnknownWeek()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var operatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(operatorId);
        await SeedDispatchAsync(provider, tenantId, memberId, new DateOnly(2026, 10, 5),
            new DateTimeOffset(2026, 10, 5, 13, 0, 0, TimeSpan.Zero));
        var request = new GetWorkDigestDispatchStatus(tenantId, memberId,
            new DateOnly(2026, 10, 12));

        // Act
        var result = await RequestScenario.For(provider).GivenActor(Actor(operatorId))
            .When(request, TestContext.Current.CancellationToken).ExpectAuthorized().ExpectHandled().ExpectSuccess();

        // Assert
        Assert.Equal("not_scheduled", result.Value.Status);
        Assert.Equal(request.WeekOf, result.Value.WeekOf);
    }

    [Fact]
    public async Task ShouldRefuseStatusGivenWeekThatDoesNotStartOnMonday()
    {
        // Arrange
        var operatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(operatorId);
        var request = new GetWorkDigestDispatchStatus(Uuid.CreateVersion4(), Uuid.CreateVersion4(), new DateOnly(2026, 10, 6));

        // Act
        var result = await RequestScenario.For(provider).GivenActor(Actor(operatorId))
            .When(request, TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    static ServiceProvider BuildProvider(Uuid operatorId) => ProgramManagementServices.Build(
        new DigestStatusPermissions(), portia => portia
            .AddRequestHandler<GetWorkDigestDispatchStatusHandler>()
            .AddRequestAuthorizer<PlatformOperatorAuthorizer>(),
        services => services.AddSingleton<IPlatformOperatorAccess>(
            new DigestStatusOperatorAccess(operatorId)));

    static async Task SeedDispatchAsync(IServiceProvider provider, Uuid tenantId, Uuid memberId,
        DateOnly weekOf, DateTimeOffset scheduledAt)
    {
        await using var scope = provider.CreateAsyncScope();
        var digest = new WeeklyWorkDigest(tenantId, memberId, weekOf);
        Assert.True(digest.Schedule(new WorkDigestScheduleWindow(weekOf, "America/New_York", scheduledAt),
            TimeSpan.FromHours(24), scheduledAt));
        Assert.True(digest.StartAttempt(scheduledAt.AddMinutes(1)));
        Assert.True(digest.RecordTransientRejection(scheduledAt.AddMinutes(2), 3, TimeSpan.FromMinutes(5)));
        await scope.ServiceProvider.GetRequiredService<IAggregateWriter>().SaveAsync(digest,
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

    sealed class DigestStatusPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(true);
    }

    sealed class DigestStatusOperatorAccess(Uuid operatorId) : IPlatformOperatorAccess
    {
        public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(operatorId == userId);
    }
}
