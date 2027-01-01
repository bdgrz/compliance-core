using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>
///     Seeds well-formed engagement lifecycle facts straight onto the engagement owner, exactly as the lifecycle
///     handlers leave them: the change, the complete resulting view and the frozen first response.
/// </summary>
static class ServiceEngagementFacts
{
    static readonly ImmutableContentRef Placeholder = new(Uuid.Parse("00000000-0000-4000-8000-0000000000f3",
        System.Globalization.CultureInfo.InvariantCulture), new string('e', 64), 2, "application/json",
        "first-response-descriptor.v1");

    /// <summary>Creates the draft of an engagement led by an active staff member.</summary>
    public static Task<ServiceEngagementView> CreateAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId,
        ServiceEngagementDraftContent content, FirmStaffMemberView lead, ActorReference actor, DateTimeOffset at) =>
        ApplyAsync(provider, tenantId, engagementId, engagementId, ServiceEngagementIndependence.CreateKind,
            null, ServiceEngagementRules.Create(tenantId, engagementId, content, lead, actor, at), content, lead,
            null, null, actor, at);

    /// <summary>Closes the open draft of an engagement whose current view is <paramref name="current" />.</summary>
    public static Task<ServiceEngagementView> CloseAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId,
        ServiceEngagementView current, ActorReference actor, DateTimeOffset at,
        string reason = "Synthetic client closure") => ApplyAsync(provider, tenantId, engagementId, Uuid.CreateVersion4(),
        ServiceEngagementIndependence.CloseKind, (ulong)current.Revision,
        Result<ServiceEngagementView>.Success(ServiceEngagementRules.Close(current, actor, at)), null, null, null, reason,
        actor, at);

    /// <summary>
    ///     Accepts the open draft with the snapshot <paramref name="acceptance" />: the root admission, the irreversible
    ///     authorization and the recorded acceptance, exactly as the ordered process leaves them on the owner. Returns
    ///     the identity of the acceptance operation, which the practice walls are committed under.
    /// </summary>
    public static async Task<Uuid> AcceptAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId,
        ServiceEngagementAcceptanceView acceptance, ActorReference actor, DateTimeOffset at)
    {
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var store = scope.ServiceProvider.GetService<IImmutableContentStore>() ??
            new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var realm = IndependenceContent.Realm(tenantId);
        var stream = new ServiceEngagementIndependence(tenantId, engagementId).Stream;
        var operationId = Uuid.CreateVersion4();
        var view = await IndependenceContent.WriteAsync(store, realm, EngagementAcceptanceEffects.AcceptanceSchema,
            acceptance, CancellationToken.None);
        var result = await IndependenceContent.WriteResultAsync(store, realm, EngagementAcceptanceEffects.ResultSchema,
            view, CancellationToken.None);
        var context = new RequestDispatchContext(RequestActor.System);
        var current = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId));
        var rootRevision = current.Revision;
        Uuid? cause = null;
        OperationProvenance Provenance(Uuid logicalId, string kind, ulong? expected) => new(logicalId, operationId, cause,
            kind, actor, stream, "initial", expected ?? rootRevision, new string('a', 64), at, stream, stream, FirstOwner: stream);
        var admitted = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, operationId),
            owner => AggregateOutcome.Commit(owner.AdmitOperation(Provenance(operationId,
                ServiceEngagementIndependence.AcceptKind, current.Revision), Placeholder, current.Revision, Placeholder,
                EngagementIndependenceOperationKind.Acceptance)), context, CancellationToken.None);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        var admittedOwner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId, selectedRootId: operationId));
        cause = admittedOwner.OperationOf(operationId)!.Requested.Metadata.EventId;
        var authorizationId = Uuid.CreateVersion4();
        var authorized = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, authorizationId, operationId),
            owner => AggregateOutcome.Commit(owner.AuthorizeOperation(Provenance(authorizationId,
                nameof(AuthorizeEngagementPracticeCommitments), null), at, Placeholder)), context,
            CancellationToken.None);
        Assert.True(authorized.IsSuccess, authorized.Error?.Message);
        var authorizedOwner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId, selectedRootId: operationId));
        cause = authorizedOwner.OperationOf(operationId)!.Authorized!.Metadata.EventId;
        var completionId = Uuid.CreateVersion4();
        var recorded = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, completionId, operationId),
            owner => AggregateOutcome.Commit(owner.RecordAcceptance(Provenance(completionId,
                nameof(CompleteServiceEngagementAcceptance), null), view, result)), context, CancellationToken.None);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        return operationId;
    }

    /// <summary>
    ///     Records one actual staff assignment on the accepted engagement: the root admission, the irreversible
    ///     authorization and the recorded assignment, exactly as the ordered process leaves them on the owner.
    /// </summary>
    public static async Task<(Uuid Operation, ServiceEngagementAcceptanceView View)> AssignAsync(IServiceProvider provider,
        Uuid tenantId, Uuid engagementId, ServiceEngagementAcceptanceView current, FirmStaffMemberView staff,
        ActorReference actor, DateTimeOffset at)
    {
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var store = scope.ServiceProvider.GetService<IImmutableContentStore>() ??
            new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var realm = IndependenceContent.Realm(tenantId);
        var stream = new ServiceEngagementIndependence(tenantId, engagementId).Stream;
        var operationId = Uuid.CreateVersion4();
        var effectiveFrom = DateOnly.FromDateTime(at.UtcDateTime);
        var revised = EngagementAcceptanceViews.Assigned(current, staff, effectiveFrom, actor, at);
        var staffReference = await FirmStaffContent.WriteStaffAsync(store, Uuid.CreateVersion4(), staff,
            CancellationToken.None);
        var view = await IndependenceContent.WriteAsync(store, realm, EngagementAcceptanceEffects.AcceptanceSchema,
            revised, CancellationToken.None);
        var result = await IndependenceContent.WriteResultAsync(store, realm, EngagementAcceptanceEffects.ResultSchema,
            view, CancellationToken.None);
        var context = new RequestDispatchContext(RequestActor.System);
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId));
        var rootRevision = owner.Revision;
        Uuid? cause = null;
        OperationProvenance Provenance(Uuid logicalId, string kind, ulong? expected) => new(logicalId, operationId, cause,
            kind, actor, stream, "initial", expected ?? rootRevision, new string('a', 64), at, stream, stream, FirstOwner: stream);
        var admitted = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, operationId),
            item => AggregateOutcome.Commit(item.AdmitOperation(Provenance(operationId,
                ServiceEngagementIndependence.AssignKind, owner.Revision), Placeholder, owner.Revision, Placeholder,
                EngagementIndependenceOperationKind.StaffAssignment)), context, CancellationToken.None);
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        var admittedOwner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId, selectedRootId: operationId));
        cause = admittedOwner.OperationOf(operationId)!.Requested.Metadata.EventId;
        var authorizationId = Uuid.CreateVersion4();
        var authorized = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, authorizationId, operationId),
            item => AggregateOutcome.Commit(item.AuthorizeOperation(Provenance(authorizationId,
                nameof(AuthorizeEngagementPracticeCommitments), null), at, Placeholder)), context,
            CancellationToken.None);
        Assert.True(authorized.IsSuccess, authorized.Error?.Message);
        var authorizedOwner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId, selectedRootId: operationId));
        cause = authorizedOwner.OperationOf(operationId)!.Authorized!.Metadata.EventId;
        var completionId = Uuid.CreateVersion4();
        var recorded = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, completionId, operationId),
            item => AggregateOutcome.Commit(item.RecordStaffAssignment(Provenance(completionId,
                nameof(CompleteServiceEngagementStaffAssignment), null), staffReference, effectiveFrom, Placeholder,
                Placeholder, 1, actor, at, result)), context, CancellationToken.None);
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        return (operationId, revised);
    }

    /// <summary>Closes the accepted engagement; the practice walls it committed are not touched.</summary>
    public static async Task CloseAcceptedAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId,
        ServiceEngagementAcceptanceView acceptance, ActorReference actor, DateTimeOffset at,
        string reason = "Synthetic client closure")
    {
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var store = scope.ServiceProvider.GetService<IImmutableContentStore>() ??
            new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var realm = IndependenceContent.Realm(tenantId);
        var stream = new ServiceEngagementIndependence(tenantId, engagementId).Stream;
        var commandId = Uuid.CreateVersion4();
        var revised = ServiceEngagementRules.Revoke(acceptance, Uuid.Empty, null, reason, actor, at);
        var view = await IndependenceContent.WriteAsync(store, realm, IndependenceContent.RevocationSchema, revised,
            CancellationToken.None);
        var result = await IndependenceContent.WriteResultAsync(store, realm, IndependenceContent.RevocationSchema,
            view, CancellationToken.None);
        var current = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ServiceEngagementIndependence(tenantId, engagementId));
        var provenance = new OperationProvenance(commandId, commandId, null, "RevokeServiceEngagementActualStaff", actor,
            stream, "initial", current.Revision, new string('a', 64), at, stream, stream, FirstOwner: stream);
        var closed = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, commandId),
            owner => AggregateOutcome.Commit(owner.Revoke(provenance, null, reason, actor, at, Placeholder, result)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(closed.IsSuccess, closed.Error?.Message);
    }

    static async Task<ServiceEngagementView> ApplyAsync(IServiceProvider provider, Uuid tenantId, Uuid engagementId,
        Uuid commandId, string kind, ulong? expectedRevision, Result<ServiceEngagementView> built,
        ServiceEngagementDraftContent? draft, FirmStaffMemberView? staff, Uuid? staffMemberId, string? reason,
        ActorReference actor, DateTimeOffset at)
    {
        Assert.True(built.IsSuccess, built.Error?.Message);
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var store = scope.ServiceProvider.GetService<IImmutableContentStore>() ??
            new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var realm = IndependenceContent.Realm(tenantId);
        var view = built.Value!;
        var viewRef = await IndependenceContent.WriteAsync(store, realm, IndependenceContent.EngagementSchema, view,
            CancellationToken.None);
        var change = await IndependenceContent.WriteAsync(store, realm, IndependenceContent.EngagementChangeSchema,
            new ServiceEngagementChange(kind, draft, staff, staffMemberId ?? staff?.StaffMemberId, reason, actor, at),
            CancellationToken.None);
        var result = await IndependenceContent.WriteResultAsync(store, realm, IndependenceContent.EngagementSchema,
            viewRef, CancellationToken.None);
        var stream = new ServiceEngagementIndependence(tenantId, engagementId).Stream;
        var provenance = new OperationProvenance(commandId, commandId, null, kind, actor, stream, "initial",
            expectedRevision ?? 0, new string('a', 64), at, stream, stream, FirstOwner: stream);
        var applied = await executor.ExecuteAsync(new ServiceEngagementIndependence(tenantId, engagementId, commandId),
            owner => AggregateOutcome.Commit(owner.Change(kind, provenance, change, Placeholder, result)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(applied.IsSuccess, applied.Error?.Message);
        return view;
    }
}
