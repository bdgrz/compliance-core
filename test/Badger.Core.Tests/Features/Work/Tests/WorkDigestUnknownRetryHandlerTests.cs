using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Handlers;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkDigestUnknownRetryHandlerTests
{
    [Fact]
    public async Task ShouldRefuseRetryWithoutFactGivenUnknownDeliveryAndPlatformOperatorEvidence()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var operatorId = Uuid.CreateVersion4();
        var weekOf = new DateOnly(2026, 10, 5);
        var scheduledAt = new DateTimeOffset(2026, 10, 5, 13, 0, 0, TimeSpan.Zero);
        var authorizedAt = scheduledAt.AddHours(2);
        var messageId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(operatorId, authorizedAt);
        await SeedUnknownDispatchAsync(provider, tenantId, memberId, weekOf, scheduledAt,
            messageId);
        var request = new AuthorizeWorkDigestUnknownRetry(Uuid.CreateVersion4(), tenantId, memberId, weekOf,
            "smtp-record:INC-4201", "Relay logs confirm the message was not accepted.", 3);

        // Act
        var dispatchContext = HttpContext(Actor(operatorId));
        var authorizer = new PlatformOperatorAuthorizer(
            provider.GetRequiredService<IPlatformOperatorAccess>());
        var authorized = await authorizer.AuthorizeAsync(
            new Cntryl.Portia.RequestContext<IPlatformOperatorRequest>(request, dispatchContext),
            CancellationToken.None);
        Assert.True(authorized.IsSuccess);
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<AuthorizeWorkDigestUnknownRetryHandler>();
        var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<AuthorizeWorkDigestUnknownRetry>(
            request, dispatchContext), CancellationToken.None);
        var current = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new WorkDigestDispatch(tenantId, memberId), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error.Kind);
        Assert.Contains("never sent again", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal(3UL, current.Version);
        Assert.Equal(WorkDigestDispatch.Unknown, current.Read(weekOf).Status);
        Assert.Equal(messageId, current.Read(weekOf).MessageId);
    }

    [Fact]
    public async Task ShouldDenyUnknownRetryGivenNonOperator()
    {
        // Arrange
        await using var provider = BuildProvider(Uuid.CreateVersion4(),
            new DateTimeOffset(2026, 10, 5, 15, 0, 0, TimeSpan.Zero));
        var request = new AuthorizeWorkDigestUnknownRetry(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), new DateOnly(2026, 10, 5), "smtp-record:INC-4201",
            "Relay logs confirm the message was not accepted.", 3);

        // Act
        var authorizer = new PlatformOperatorAuthorizer(
            provider.GetRequiredService<IPlatformOperatorAccess>());
        var result = await authorizer.AuthorizeAsync(
            new Cntryl.Portia.RequestContext<IPlatformOperatorRequest>(request,
                HttpContext(Actor(Uuid.CreateVersion4()))),
            CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldRejectSystemRetryGivenHumanAuthorizationRequirement()
    {
        // Arrange
        await using var provider = BuildProvider(Uuid.CreateVersion4(),
            new DateTimeOffset(2026, 10, 5, 15, 0, 0, TimeSpan.Zero));
        var request = new AuthorizeWorkDigestUnknownRetry(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), new DateOnly(2026, 10, 5), "smtp-record:INC-4201",
            "Relay logs confirm the message was not accepted.", 3);
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<AuthorizeWorkDigestUnknownRetryHandler>();
        var context = new Cntryl.Portia.RequestContext<AuthorizeWorkDigestUnknownRetry>(request,
            new RequestDispatchContext(RequestActor.System,
                new HttpInvocation("POST", "/synthetic/digest/retry", "/synthetic/digest/retry",
                    "synthetic")));

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Unauthorized, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldRequireEvidenceGivenRetryAuthorizationRequest()
    {
        // Arrange
        var operatorId = Uuid.CreateVersion4();
        await using var provider = BuildProvider(operatorId,
            new DateTimeOffset(2026, 10, 5, 15, 0, 0, TimeSpan.Zero));
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<AuthorizeWorkDigestUnknownRetryHandler>();
        var request = new AuthorizeWorkDigestUnknownRetry(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), new DateOnly(2026, 10, 5), " ",
            "Relay logs confirm the message was not accepted.", 3);

        // Act
        var result = await handler.HandleAsync(
            new Cntryl.Portia.RequestContext<AuthorizeWorkDigestUnknownRetry>(request,
                HttpContext(Actor(operatorId))), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
    }

    static ServiceProvider BuildProvider(Uuid operatorId, DateTimeOffset now) =>
        ProgramManagementServices.Build(new DigestRetryPermissions(), portia => portia
                .AddRequestHandler<AuthorizeWorkDigestUnknownRetryHandler>()
                .AddRequestAuthorizer<PlatformOperatorAuthorizer>(),
            services =>
            {
                services.AddSingleton<IPlatformOperatorAccess>(
                    new DigestRetryOperatorAccess(operatorId));
                services.AddSingleton<TimeProvider>(new FixedTimeProvider(now));
                services.AddSingleton(new WorkDigestDeliverySettings("https://app.example",
                    "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work/{work_item_id}",
                    3, TimeSpan.FromMinutes(5), TimeSpan.FromHours(167),
                    TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(1)));
            });

    static Task SeedUnknownDispatchAsync(IServiceProvider provider, Uuid tenantId, Uuid memberId,
        DateOnly weekOf, DateTimeOffset scheduledAt, Uuid messageId) =>
        WorkDigestFacts.DispatchAsync(provider, new WorkDigestDispatchRules(tenantId, memberId),
            dispatch => dispatch.Schedule(new WorkDigestScheduleWindow(weekOf,
                        "America/New_York", scheduledAt), messageId,
                    TimeSpan.FromHours(167), scheduledAt) &&
                dispatch.StartAttempt(weekOf, scheduledAt) &&
                dispatch.RecordUnknown(weekOf, scheduledAt.AddMinutes(1), "transport_ambiguous")
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The test digest dispatch could not be seeded.")));

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "BdgrzSession"));

    static RequestDispatchContext HttpContext(ClaimsPrincipal actor) =>
        new(actor, new HttpInvocation("POST", "/synthetic/digest/retry",
            "/synthetic/digest/retry", "synthetic"));

    sealed class DigestRetryPermissions : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(true);
    }

    sealed class DigestRetryOperatorAccess(Uuid operatorId) : IPlatformOperatorAccess
    {
        public ValueTask<bool> IsOperatorAsync(Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(operatorId == userId);
    }

    sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
