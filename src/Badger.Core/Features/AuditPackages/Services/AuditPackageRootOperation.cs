using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Projections;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditPackages.Services;

/// <summary>Resolves exact acceptance before source/currentness checks, then freezes and appends one owner delta.</summary>
public sealed class AuditPackageRootOperation(IAggregateReader reader, AuditPackageReader packages,
    NativeOperationExecutor operations, IImmutableContentStore content, TimeProvider clock)
{
    internal async ValueTask<Result<AcceptedAppendResult>> ExecuteAsync<TRequest>(IRequestContext<TRequest> context,
        Uuid tenant, Uuid program, Uuid packageId, Uuid logicalId, string kind, long? expectedRevision,
        Func<AuditPackageManifest, long> newVersion, Func<AuditPackageManifest, Result> guard,
        Func<AuditPackageSnapshot, OperationProvenance, CancellationToken, ValueTask<Result<PreparedPackageDelta>>> prepare,
        Func<AuditPackageManifest, OperationProvenance, PreparedPackageDelta, ImmutableContentRef,
            ImmutableContentRef, Result> apply, bool accepted, CancellationToken ct) where TRequest : IRequestBase
    {
        if (!AuditPackageCommandActor.TryGet(context.Actor, context.Invocation, tenant, out var member, out var display))
            return Fail(RequestErrorKind.Forbidden, "A package decision requires a personal HTTP actor.");
        if (tenant == Uuid.Empty || program == Uuid.Empty || packageId == Uuid.Empty || logicalId == Uuid.Empty ||
            expectedRevision is < 0)
            return Fail(RequestErrorKind.Validation, "A package command requires exact identities and a nonnegative revision.");
        try
        {
            var owner = await reader.HydrateAsync(new AuditPackageManifest(tenant, packageId, logicalId, kind), ct)
                .ConfigureAwait(false);
            if (owner.IsCreated && owner.ProgramId != program)
                return Fail(RequestErrorKind.NotFound, "The package was not found in this program.");
            var version = owner.Acceptance.SelectedFact is IAuditPackageManifestFact existing
                ? existing.PackageVersion : newVersion(owner);
            var now = clock.GetUtcNow();
            var operation = new OperationProvenance(logicalId, logicalId, null, kind,
                ActorReference.ForMember(member, display), owner.Stream, version.ToString(CultureInfo.InvariantCulture),
                expectedRevision is { } expected ? (ulong)expected : null, AuthoredIntentDigest.Compute(context.Request),
                now, owner.Stream, owner.Stream, owner.Stream);
            var binding = AcceptedOperationBinding.Of(operation);
            PreparedPackageDelta? delta = null;
            AuditPackagePreparedCut? cut = null;
            ImmutableContentRef? result = null;
            return await operations.ExecuteAsync(new NativeOperation<AuditPackageManifest>(binding,
                () => new AuditPackageManifest(tenant, packageId, logicalId, kind, version), aggregate => aggregate.Acceptance,
                async (aggregate, token) =>
                {
                    try
                    {
                        var valid = guard(aggregate);
                        if (!valid.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(valid.Error!);
                        var snapshot = await packages.ReadAsync(tenant, program, packageId, logicalId, kind, version, token)
                            .ConfigureAwait(false);
                        valid = guard(snapshot.Owner);
                        if (!valid.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(valid.Error!);
                        cut = AuditPackagePreparedCut.Capture(snapshot.Owner);
                        var prepared = await prepare(snapshot, operation, token).ConfigureAwait(false);
                        if (!prepared.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                        var body = accepted
                            ? await PackageContent.WriteAsync(content, tenant, "operation-accepted-response.v1",
                                new OperationAcceptedResponse(logicalId,
                                    $"/api/v1/tenants/{tenant}/programs/{program}/operations/{logicalId}", now), token)
                                .ConfigureAwait(false)
                            : await PackageContent.WriteAsync(content, tenant, UnitResult.Schema, new UnitResult(), token)
                                .ConfigureAwait(false);
                        var schema = accepted ? "operation-accepted-response.v1" : UnitResult.Schema;
                        var response = new FirstResponseDescriptor(accepted ? 202 : 200,
                            ImmutableContentStoreExtensions.JsonMediaType, schema, new StandardResponseBody(body));
                        var mutationResult = await PackageContent.WriteAsync(content, tenant, "mutation-result-content.v1",
                            new MutationResultContent(schema, new StandardResponseBody(body)), token).ConfigureAwait(false);
                        delta = prepared.Value;
                        result = mutationResult;
                        return Result<FirstResponseDescriptor>.Success(response);
                    }
                    catch (ImmutableContentUnavailableException exception)
                    {
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "Package content is not available yet: " + exception.Message, true));
                    }
                    catch (ImmutableContentIntegrityException exception)
                    {
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "Package content cannot be verified: " + exception.Message, false));
                    }
                },
                (aggregate, frozen) => guard(aggregate) is { IsSuccess: false } invalid
                    ? invalid : cut is null || !cut.Matches(aggregate)
                    ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The exact package source changed while its candidate was prepared; retry the operation.", true))
                    : apply(aggregate, operation, delta!, frozen, result!)), context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return Fail(RequestErrorKind.Conflict, "Package content is not available yet: " + exception.Message, true);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Fail(RequestErrorKind.Conflict, "Package content cannot be verified: " + exception.Message, false);
        }
    }

    internal static Result Unit(Result<AcceptedAppendResult> outcome) => !outcome.IsSuccess
        ? Result.Failure(outcome.Error!) : outcome.Value is AcceptedAppendResult.Conflict
            ? Result.Failure(AcceptedAppendResult.ConflictError) : Result.Success;

    internal async ValueTask<Result<OperationAcceptedResponse>> AcknowledgmentAsync(Uuid tenant,
        Result<AcceptedAppendResult> outcome, CancellationToken ct)
    {
        if (!outcome.IsSuccess)
            return Result<OperationAcceptedResponse>.Failure(outcome.Error!);
        var response = outcome.Value switch
        {
            AcceptedAppendResult.Committed committed => committed.Response,
            AcceptedAppendResult.Replayed replayed => replayed.Response,
            _ => null
        };
        if (response?.Body is not StandardResponseBody body)
            return Result<OperationAcceptedResponse>.Failure(AcceptedAppendResult.ConflictError);
        return Result<OperationAcceptedResponse>.Success(await PackageContent.ReadAsync<OperationAcceptedResponse>(content,
            tenant, body.Content, ct).ConfigureAwait(false));
    }

    static Result<AcceptedAppendResult> Fail(RequestErrorKind kind, string message, bool transient = false) =>
        Result<AcceptedAppendResult>.Failure(new RequestError(kind, message, transient));
}
