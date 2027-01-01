using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Readers;
namespace Badger.Features.Risks.Services;

/// <summary>Exact scoped first-owner resolution and native preparation shared by the three assertion commands.</summary>
static class RiskTreatmentAssertionOperations
{
    public static async ValueTask<Result<TOut>> ExecuteAsync<TRequest, TOut>(NativeOperationExecutor operations,
        IAggregateReader reader, RiskGovernanceReader history, IImmutableContentStore content, TimeProvider clock,
        IRequestContext<TRequest> context, Uuid tenant, Uuid program, Uuid risk, Uuid command, long expected,
        Uuid? control, Uuid treatment, string kind,
        Func<RiskTreatmentAssertion, OperationProvenance, CancellationToken, ValueTask<Result<PreparedRiskAssertion>>> prepare,
        Func<RiskTreatmentAssertion, OperationProvenance, ImmutableContentRef, PreparedRiskAssertion, Result> apply,
        CancellationToken ct) where TRequest : IRequestBase where TOut : notnull
    {
        if (tenant == Uuid.Empty || program == Uuid.Empty || risk == Uuid.Empty || command == Uuid.Empty || treatment == Uuid.Empty || expected < 0)
            return Result<TOut>.Failure(new RequestError(RequestErrorKind.Validation,
                "An assertion operation requires its typed identity and original non-negative revision."));
        var actor = RiskActor.From(context.Actor, tenant);
        try
        {
            EventStreamAddress? admission = null;
            if (control is null)
            {
                admission = await history.LocateAssertionAdmissionAsync(tenant, program, risk, command, ct).ConfigureAwait(false);
                if (admission is null)
                {
                    control = await history.LocateControlAsync(tenant, program, risk, treatment, ct).ConfigureAwait(false);
                    if (control is null)
                        return Result<TOut>.Failure(new RequestError(RequestErrorKind.NotFound, "The risk control treatment was not found."));
                }
            }
            RiskTreatmentAssertion Open() => admission is { } source
                ? RiskTreatmentAssertion.ForAcceptedReplay(tenant, program, risk, source, command)
                : new RiskTreatmentAssertion(tenant, program, risk, control!.Value, command);
            var ownerStream = Open().Stream;
            var operation = FindingContent.Provenance(command, kind, ownerStream,
                ActorReference.ForMember(actor.MemberId, actor.Display), (ulong)expected, FindingCommands.Digest(context.Request!),
                clock.GetUtcNow()) with
            { FirstOwner = ownerStream };
            PreparedRiskAssertion? prepared = null;
            var accepted = await operations.ExecuteAsync(new NativeOperation<RiskTreatmentAssertion>(AcceptedOperationBinding.Of(operation),
                Open, owner => owner.Acceptance,
                async (owner, token) =>
                {
                    if (admission is not null)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The scoped admission cannot be matched to its original native binding."));
                    var found = await RiskOwnerResolution.RequireRiskAsync(reader, tenant, program, risk, token).ConfigureAwait(false);
                    if (!found.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(found.Error!);
                    var next = await prepare(owner, operation, token).ConfigureAwait(false);
                    if (!next.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(next.Error!);
                    prepared = next.Value!;
                    return Result<FirstResponseDescriptor>.Success(prepared.Response);
                }, (owner, first) => apply(owner, operation, first, prepared!)), context, ct).ConfigureAwait(false);
            return await NativeContent.ResponseAsync<TOut>(content, tenant, accepted, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<TOut>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact scoped assertion source cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
