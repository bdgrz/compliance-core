using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Reactors;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Handlers;

/// <summary>
///     Accepts a cancellation as the root native fact of its command on the batch. The batch fact is the local
///     fence: a later commit of the batch is refused atomically with it, and a batch that already published is
///     irreversible and conflicts. <see cref="ImportCancellationReactor" /> then fences every target and releases the
///     holds. The cancellation freezes the sealed plan's manifests (empty when the batch was never sealed) under its
///     own header and reason, so every later step reads one complete intent.
/// </summary>
public sealed class CancelApplicationImportHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<CancelApplicationImport, OperationAcceptedResponse>
{
    const string CommandKind = "CancelApplicationImport";
    const string InitialEpisode = "initial";

    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<CancelApplicationImport> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            ct.ThrowIfCancellationRequested();
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact import batch source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(IRequestContext<CancelApplicationImport> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _) || RequestActor.IsSystem(context.Actor))
            return Failure(RequestErrorKind.Forbidden, "Cancellation requires a personal Bdgrz user over HTTP.");
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || request.BatchId == Uuid.Empty ||
            request.ExpectedRevision < 0)
            return Failure(RequestErrorKind.Validation,
                "A command id, tenant, batch and non-negative expected revision are required.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 2000)
            return Failure(RequestErrorKind.Validation, "Cancellation requires a reason of at most 2000 characters.");
        var (memberId, display) = ApplicationActor.From(context);
        var now = clock.GetUtcNow();
        var snapshot = await reader.HydrateAsync(new ApplicationImportBatch(request.TenantId, request.BatchId,
            request.CommandId), ct).ConfigureAwait(false);
        var provenance = new OperationProvenance(request.CommandId, request.CommandId, null, CommandKind,
            ActorReference.ForMember(memberId, display), snapshot.Stream, InitialEpisode,
            (ulong)request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now, snapshot.Stream,
            snapshot.Stream, snapshot.Stream);
        var binding = AcceptedOperationBinding.Of(provenance);

        FirstResponseDescriptor? response = null;
        ImmutableContentRef? intent = null;
        ApplicationImportBatchPreparedCut? preparedCut = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<ApplicationImportBatch>(binding,
            () => new ApplicationImportBatch(request.TenantId, request.BatchId, request.CommandId),
            batch => batch.Acceptance,
            async (batch, prepareCt) =>
            {
                var prepared = batch.PrepareCancellation(request.ExpectedRevision);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                var frozen = await FreezeAsync(request, batch, provenance, memberId, display, now, prepareCt)
                    .ConfigureAwait(false);
                if (!frozen.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(frozen.Error!);
                intent = frozen.Value;
                response = await ApplicationImportContent.AcceptedResponseAsync(content, request.TenantId,
                    request.CommandId, now, prepareCt).ConfigureAwait(false);

                preparedCut = ApplicationImportBatchPreparedCut.Capture(batch);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (ApplicationImportBatch batch, ImmutableContentRef acknowledgment) =>
            {
                if (preparedCut?.Matches(batch) != true)
                    return ApplicationImportBatchPreparedCut.Changed();
                return batch.AcceptCancellation(provenance,
                intent!, acknowledgment);
            }), context, ct).ConfigureAwait(false);
        return await ApplicationImportContent.AcknowledgmentAsync(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    async ValueTask<Result<ImmutableContentRef>> FreezeAsync(CancelApplicationImport request,
        ApplicationImportBatch batch, OperationProvenance provenance, Uuid memberId, string display,
        DateTimeOffset now, CancellationToken ct)
    {
        var header = new DurableIntentHeader(request.CommandId, batch.Stream, batch.Stream, batch.Stream,
            provenance.Actor, InitialEpisode, provenance.OriginalExpectedRevision, provenance.AuthoredIntentSha256, now);
        try
        {
            ImportFrozenPlanIntent intent;
            if (batch.Plan is { } sealedPlan)
            {
                var plan = await ApplicationImportContent.ReadAsync<ImportFrozenPlanIntent>(content, request.TenantId,
                    sealedPlan.FrozenPlan, ct).ConfigureAwait(false);
                intent = plan with { Header = header, CancellationReason = request.Reason.Trim() };
            }
            else
            {
                var empty = await ApplicationImportContent.WriteSelectionAsync<ApplicationImportPlannedRow>(content,
                    request.TenantId, "import-planned-row.v1", [], SelectionOrder.Authored, ct).ConfigureAwait(false);
                var groups = await ApplicationImportContent.WriteSelectionAsync<ImportTargetGroupIntent>(content,
                    request.TenantId, ImportTargetGroupIntent.Schema, [], SelectionOrder.CanonicalKey, ct).ConfigureAwait(false);
                var claims = await ApplicationImportContent.WriteSelectionAsync<ApplicationImportSourceClaimRecord>(content,
                    request.TenantId, ApplicationImportSourceClaimRecord.ItemSchema, [], SelectionOrder.CanonicalKey, ct).ConfigureAwait(false);
                intent = new ImportFrozenPlanIntent(header, batch.Id, batch.SourceKey!, batch.SourceNamespace!,
                    batch.Coverage!, batch.ContentDigest!, batch.SubmitterMemberId, memberId, empty, groups, claims,
                    batch.Proposal?.Proposal, new AuthoritativeReadCut($"stream://{batch.Stream.Realm}/{batch.Stream.Area}/{batch.Stream.Resource}",
                        batch.CommittedStreamPosition, now), batch.SubmitterDisplay!, display, 0, request.Reason.Trim());
            }

            return Result<ImmutableContentRef>.Success(await ApplicationImportContent.WriteAsync(content,
                request.TenantId, ImportFrozenPlanIntent.Schema, intent, ct).ConfigureAwait(false));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ImmutableContentRef>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The sealed plan cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }
    }

    static Result<OperationAcceptedResponse> Failure(RequestErrorKind kind, string message) =>
        Result<OperationAcceptedResponse>.Failure(new RequestError(kind, message));
}
