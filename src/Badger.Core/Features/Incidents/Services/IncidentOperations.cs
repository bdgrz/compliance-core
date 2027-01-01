using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Persistence;
using Badger.Features.Incidents.Projections;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Incidents.Services;

/// <summary>Exact native acceptance; source guards and immutable publication stay inside recovery-aware preparation.</summary>
public sealed class IncidentOperations(NativeOperationExecutor operations, ComplianceIncidentReader incidents,
    IImmutableContentStore content, TimeProvider clock)
{
    public async ValueTask<Result> ExecuteAsync<TRequest>(IRequestContext<TRequest> context, Uuid tenant, Uuid program,
        Uuid incident, Uuid command, string kind, long? expected, ActorReference actor,
        Func<ComplianceIncidentReadSnapshot, OperationProvenance, CancellationToken, ValueTask<Result>> prepare,
        CancellationToken ct) where TRequest : IRequestBase
    {
        if (tenant == Uuid.Empty || program == Uuid.Empty || incident == Uuid.Empty || command == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "An incident operation requires exact identities and its positive original revision when required."));
        if (expected is < 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The expected revision must not be negative."));
        var target = new ComplianceIncident(tenant, program, incident);
        var operation = OwnerProvenance.For(target, command, kind,
            actor, incident.ToString(), expected is { } revision ? unchecked((ulong)revision) : null,
            AuthoredIntentDigest.Compute(context.Request), clock.GetUtcNow()) with
        { FirstOwner = target.Stream };
        FrozenComplianceIncidentMutation? frozen = null;
        ImmutableContentRef? result = null;
        var sequence = 0L;
        var position = 0UL;
        try
        {
            var accepted = await operations.ExecuteAsync(new NativeOperation<ComplianceIncident>(AcceptedOperationBinding.Of(operation),
                () => new ComplianceIncident(tenant, program, incident, command), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    try
                    {
                        if (kind == nameof(RecordComplianceIncident) ? owner.Header is not null : owner.Header is null || owner.ProgramId != program)
                            return Result<FirstResponseDescriptor>.Failure(new RequestError(kind == nameof(RecordComplianceIncident) ? RequestErrorKind.Conflict : RequestErrorKind.NotFound,
                                "The incident is not available for this operation."));
                        if (expected is { } original && owner.Revision != original)
                            return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict, "The incident requires its original expected logical revision."));
                        var snapshot = await incidents.ReadCurrentAsync(owner, program, token).ConfigureAwait(false);
                        var before = snapshot.View;
                        var ready = await prepare(snapshot, operation, token).ConfigureAwait(false);
                        if (!ready.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(ready.Error!);
                        frozen = await ComplianceIncidentContentStore.FreezeAsync(content, before, snapshot.Authority, owner.Header, snapshot.Rules, kind, token).ConfigureAwait(false);
                        var response = await NativeContent.FreezeUnitAsync(content, tenant, token).ConfigureAwait(false);
                        result = response.Result;
                        sequence = owner.NativeSequence;
                        position = owner.CommittedStreamPosition;
                        return Result<FirstResponseDescriptor>.Success(response.Response);
                    }
                    catch (ImmutableContentIntegrityException exception)
                    {
                        return Result<FirstResponseDescriptor>.Failure(ContentFailure(exception));
                    }
                }, (owner, response) => owner.Append(ComplianceIncidentContentStore.Fact(frozen!, sequence + 1, operation, response, result!),
                    frozen!, sequence, position)), context, ct).ConfigureAwait(false);
            if (!accepted.IsSuccess)
                return Result.Failure(accepted.Error!);
            var descriptor = accepted.Value switch
            {
                AcceptedAppendResult.Committed committed => committed.Response,
                AcceptedAppendResult.Replayed replayed => replayed.Response,
                _ => null,
            };
            if (descriptor is null)
                return Result.Failure(AcceptedAppendResult.ConflictError);
            if (descriptor.HttpStatus != 200 || descriptor.ResultSchema != UnitResult.Schema ||
                descriptor.Body is not StandardResponseBody body || body.Content.Schema != UnitResult.Schema)
                throw new ImmutableContentIntegrityException("The original incident response has another result contract.");
            await content.ReadJsonAsync<UnitResult>(tenant.ToString(), body.Content, ct).ConfigureAwait(false);
            return Result.Success;
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(ContentFailure(exception));
        }
    }
    public static RequestError ContentFailure(ImmutableContentIntegrityException exception) => new(RequestErrorKind.Conflict,
        "The incident's exact immutable source cannot be verified.", exception is ImmutableContentUnavailableException);
    public static Result Outcome(CommandFailure? failure) => failure is null ? Result.Success : Result.Failure(failure.ToRequestError());
}
