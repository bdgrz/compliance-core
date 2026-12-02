using Cntryl.Fitz.Testing;
using System.Security.Claims;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.Boundaries.Services;
using Bdgrz.Compliance.Features.Commitments.Services;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.Content.Persistence;
using Bdgrz.Compliance.Features.Controls.Services;
using Bdgrz.Compliance.Features.Independence.Services;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Responsibilities.Readers;
using Bdgrz.Compliance.Features.Responsibilities.Rules;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Commitments.Readers;
using Bdgrz.Compliance.Features.Controls.Readers;
using Bdgrz.Compliance.Features.Responsibilities.Commands;
using Bdgrz.Compliance.Features.Responsibilities.Handlers;
using Bdgrz.Compliance.Features.Responsibilities.Queries;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Work.Commands;
using Bdgrz.Compliance.Tests;
using Bdgrz.Compliance.Features.Boundaries.Readers;
namespace Bdgrz.Compliance.Tests.Features.Responsibilities.Tests;

public sealed class MemberAssignmentLagTests
{
    [Fact]
    public async Task ShouldRejectNewAssignmentGivenSuspensionHasNotReachedMembershipProjection()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var administratorId = Uuid.CreateVersion4();
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var now = DateTimeOffset.UtcNow;
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton<IDomainEventReader>(provider =>
            (IDomainEventReader)provider.GetRequiredService<IEventStore>());
        services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(new InMemoryKvClient()));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<NativeOperationExecutor>();
        services.AddScoped<ControlReader>();
        services.AddScoped<ControlOperations>();
        services.AddScoped<CommitmentReader>();
        services.AddScoped<CommitmentOperations>();
        services.AddScoped<BoundaryReader>();
        services.AddScoped<BoundaryOperations>();
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scopeServices = provider.CreateAsyncScope();
        var reader = scopeServices.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scopeServices.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var member = new Member(tenantId, userId);
        Assert.True(member.Register().IsSuccess);
        Assert.True(member.Suspend(RbacIds.Member(tenantId, administratorId),
            "Administrator", now, "Access review failed.").IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var boundary = new BoundaryRules(tenantId, boundaryId);
        Assert.True(boundary.Create(Uuid.CreateVersion4(), versionId,
            new BoundaryContent("Member work", "readiness", ["security"], []),
            RbacIds.Member(tenantId, administratorId), "Administrator", now).IsSuccess);
        await BoundarySeeds.AppendAsync(scopeServices.ServiceProvider.GetRequiredService<IAggregateReader>(), writer,
            scopeServices.ServiceProvider.GetRequiredService<IImmutableContentStore>(), boundary, TestContext.Current.CancellationToken);
        var membershipProjection = new FixedMembershipDirectory(true);
        Assert.True((await reader.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken)).IsSuspended);
        Assert.False((await membershipProjection.GetAsync(tenantId.ToString(), userId, TestContext.Current.CancellationToken))!.IsSuspended);
        var handler = new AssignResponsibilityHandler(
            membershipProjection, new AllowScope(),
            scopeServices.ServiceProvider.GetRequiredService<ControlOperations>(),
            scopeServices.ServiceProvider.GetRequiredService<CommitmentOperations>(),
            scopeServices.ServiceProvider.GetRequiredService<BoundaryOperations>());
        var request = new AssignResponsibility(Uuid.CreateVersion4(), tenantId, userId,
            ResponsibilityType.ControlOwner, "boundary", boundaryId, versionId, 1,
            now, null, []);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", administratorId.ToString())],
            "BdgrzSession"));

        // Act
        var result = await handler.HandleAsync(
            new RequestContext<AssignResponsibility>(request, actor), CancellationToken.None);
        var previewRequest = new PreviewResponsibilityConflicts(tenantId, userId,
            "control_owner", "boundary", boundaryId, versionId, 1, now, null);
        var preview = new PreviewResponsibilityConflictsHandler(new EmptyResponsibilitySets(),
            membershipProjection, new AllowScope(), reader);
        var previewResult = await preview.HandleAsync(
            new RequestContext<PreviewResponsibilityConflicts>(previewRequest, actor),
            CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
        Assert.False(previewResult.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, previewResult.Error.Kind);
        var unchanged = await scopeServices.ServiceProvider.GetRequiredService<BoundaryReader>().ReadAsync(tenantId, boundaryId, TestContext.Current.CancellationToken);
        Assert.Empty(unchanged.GetResponsibilitySet(request.Scope).ReadAssignments());
    }

    [Fact]
    public async Task ShouldRejectAssignmentGivenSuspensionCommitsDuringWaiverHydration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var administratorId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var administratorMemberId = RbacIds.Member(tenantId, administratorId);
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var waiverId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var responsibilityScope = new ResponsibilityScope("boundary", boundaryId, versionId, 1);
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton<IDomainEventReader>(provider =>
            (IDomainEventReader)provider.GetRequiredService<IEventStore>());
        services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(new InMemoryKvClient()));
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<NativeOperationExecutor>();
        services.AddScoped<ControlReader>();
        services.AddScoped<ControlOperations>();
        services.AddScoped<CommitmentReader>();
        services.AddScoped<CommitmentOperations>();
        services.AddScoped<BoundaryReader>();
        services.AddScoped<BoundaryOperations>();
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scopeServices = provider.CreateAsyncScope();
        var source = scopeServices.ServiceProvider.GetRequiredService<IAggregateReader>();
        var writer = scopeServices.ServiceProvider.GetRequiredService<IAggregateWriter>();
        var member = new Member(tenantId, userId);
        Assert.True(member.Register().IsSuccess);
        await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var boundary = new BoundaryRules(tenantId, boundaryId);
        Assert.True(boundary.Create(Uuid.CreateVersion4(), versionId,
            new BoundaryContent("Member work", "readiness", ["security"], []),
            administratorMemberId, "Administrator", now).IsSuccess);
        Assert.Null(boundary.AssignResponsibility(responsibilityScope, Uuid.CreateVersion4(),
            memberId, ResponsibilityType.ControlOwner, administratorMemberId,
            "Administrator", now.AddMinutes(-2), now.AddMinutes(-2), null, []));
        await BoundarySeeds.AppendAsync(scopeServices.ServiceProvider.GetRequiredService<IAggregateReader>(), writer,
            scopeServices.ServiceProvider.GetRequiredService<IImmutableContentStore>(), boundary, TestContext.Current.CancellationToken);
        var waiver = new SeparationOfDutiesWaiver(tenantId, waiverId);
        var waiverScope = new SeparationOfDutiesWaiverScope("boundary", boundaryId,
            versionId, 1, SeparationOfDutiesActions.Review);
        Assert.Null(waiver.Record(waiverScope, memberId, administratorMemberId,
            "Administrator", "Small team exception", now.AddDays(-2), now.AddDays(2)));
        Assert.Null(waiver.Approve(RbacIds.Member(tenantId, Uuid.CreateVersion4()),
            "Second administrator", now.AddDays(-1)));
        await writer.SaveAsync(waiver, new RequestDispatchContext(RequestActor.System), TestContext.Current.CancellationToken);
        var interleavingReader = new SuspendingWaiverReader(source, writer, tenantId, userId,
            administratorMemberId, now);
        var contentStore = scopeServices.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var events = scopeServices.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var boundaryOperations = new BoundaryOperations(interleavingReader,
            new BoundaryReader(interleavingReader, events, contentStore),
            scopeServices.ServiceProvider.GetRequiredService<NativeOperationExecutor>(), contentStore, TimeProvider.System,
            new SeparationOfDutiesWaiverProofResolver(interleavingReader,
                new EventStoreSourceFactResolver(events)));
        var handler = new AssignResponsibilityHandler(new FixedMembershipDirectory(true), new AllowScope(),
            scopeServices.ServiceProvider.GetRequiredService<ControlOperations>(),
            scopeServices.ServiceProvider.GetRequiredService<CommitmentOperations>(), boundaryOperations);
        var request = new AssignResponsibility(Uuid.CreateVersion4(), tenantId, userId,
            ResponsibilityType.AssignedReviewer, "boundary", boundaryId, versionId, 1,
            now, null, [waiverId]);
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", administratorId.ToString())],
            "BdgrzSession"));

        // Act
        var result = await handler.HandleAsync(
            new RequestContext<AssignResponsibility>(request, actor), CancellationToken.None);

        // Assert
        Assert.True(interleavingReader.SuspensionCommitted);
        Assert.True((await source.HydrateAsync(new Member(tenantId, userId), TestContext.Current.CancellationToken)).IsSuspended);
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error.Kind);
        var unchanged = await scopeServices.ServiceProvider.GetRequiredService<BoundaryReader>().ReadAsync(tenantId, boundaryId, TestContext.Current.CancellationToken);
        Assert.Single(unchanged.GetResponsibilitySet(responsibilityScope).ReadAssignments());
    }

    sealed class SuspendingWaiverReader(IAggregateReader inner, IAggregateWriter writer,
        Uuid tenantId, Uuid userId, Uuid actorMemberId, DateTimeOffset now) : IAggregateReader
    {
        public bool SuspensionCommitted { get; private set; }

        public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            var hydrated = await inner.HydrateAsync(aggregate, ct);
            if (hydrated is SeparationOfDutiesWaiver && !SuspensionCommitted)
            {
                var member = await inner.HydrateAsync(new Member(tenantId, userId), ct);
                Assert.True(member.Suspend(actorMemberId, "Administrator", now,
                    "Access review failed.").IsSuccess);
                await writer.SaveAsync(member, new RequestDispatchContext(RequestActor.System), ct);
                SuspensionCommitted = true;
            }
            return hydrated;
        }
    }

    sealed class AllowScope : IResponsibilityScopeValidator
    {
        public ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
            CancellationToken ct = default) => ValueTask.FromResult(Result.Success);
    }

    sealed class EmptyResponsibilitySets : IResponsibilitySetDirectory
    {
        public ValueTask<ResponsibilitySetView?> GetAsync(Uuid tenantId, ResponsibilityScope scope,
            CancellationToken ct = default) => ValueTask.FromResult<ResponsibilitySetView?>(null);
    }
}
