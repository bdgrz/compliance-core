using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Handlers;
using Badger.Execution;
namespace Badger.Features.Evaluations.Handlers;

/// <summary>Accepts an immutable plan version; exact retries resolve before mutable control guards and retain the original result.</summary>
public sealed class DefineControlEvaluationPlanHandler(NativeOperationExecutor operations,
    ControlReader controlSources, OperatingAuthority authority, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<DefineControlEvaluationPlan, PortiaCreateOutcome<ControlEvaluationPlanVersionView>>
{
    public ValueTask<Result<PortiaCreateOutcome<ControlEvaluationPlanVersionView>>> HandleAsync(
        IRequestContext<DefineControlEvaluationPlan> context, CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<PortiaCreateOutcome<ControlEvaluationPlanVersionView>>> HandleCoreAsync(
        IRequestContext<DefineControlEvaluationPlan> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.ExpectedVersion < 0 || request.ControlId == Uuid.Empty || request.ProgramId == Uuid.Empty)
            return Result<PortiaCreateOutcome<ControlEvaluationPlanVersionView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "A plan definition requires its owner and a non-negative original version."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        if (!await authority.ManagesProgramAsync(request.TenantId, actor, request.ProgramId, ct).ConfigureAwait(false))
            return Result<PortiaCreateOutcome<ControlEvaluationPlanVersionView>>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only a program manager may define a control evaluation plan."));
        var now = clock.GetUtcNow();
        var logicalId = ControlEvaluationPlan.OperationId(request.TenantId, request.ProgramId, request.ControlId,
            request.ExpectedVersion);
        var stream = new ControlEvaluationPlan(request.TenantId, request.ProgramId, request.ControlId).Stream;
        var provenance = RootOperation.Provenance(logicalId, nameof(DefineControlEvaluationPlan), stream,
            ActorReference.ForMember(actor.MemberId, actor.Display), request.ExpectedVersion,
            AuthoredIntentDigest.Compute(request), now) with
        { FirstOwner = stream };
        ImmutableContentRef? body = null;
        ImmutableContentRef? result = null;

        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(ControlEvaluationPlan owner, CancellationToken token)
        {
            try
            {
                return await PrepareCoreAsync(owner, token).ConfigureAwait(false);
            }
            catch (ImmutableContentIntegrityException error)
            {
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The exact native preparation content cannot be verified.", error is ImmutableContentUnavailableException));
            }
        }

        async ValueTask<Result<FirstResponseDescriptor>> PrepareCoreAsync(ControlEvaluationPlan owner, CancellationToken token)
        {
            var prepared = owner.PrepareDefine(request.ExpectedVersion);
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            var control = await ControlOperationsSource.LoadControlAsync(controlSources, request.TenantId,
                request.ProgramId, request.ControlId, token).ConfigureAwait(false);
            if (control is null)
                return Result<FirstResponseDescriptor>.Failure(ControlOperationsSource.ControlNotFound());
            if (!control.IsApproved || control.IsRetired)
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "An evaluation plan requires a non-retired control with an approved version."));
            if (!control.ReadVersions().Any(version => version.VersionId == request.ControlVersionId))
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The approved control version was not found."));
            var rules = new ControlEvaluationPlanRules(request.TenantId, request.ProgramId, request.ControlId);
            if (rules.Define(0, request.ControlVersionId, logicalId, request.Objective, request.Steps,
                    request.TesterIndependenceRequired, actor.MemberId, provenance.Actor, now) is { } invalid)
                return Result<FirstResponseDescriptor>.Failure(invalid.ToRequestError());
            var version = rules.CurrentVersion! with { Version = owner.Revision + 1 };
            body = await NativeContent.WriteAsync(content, request.TenantId, ControlEvaluationPlanReader.VersionSchema,
                version, token).ConfigureAwait(false);
            var frozen = await NativeContent.FreezeAsync(content, request.TenantId,
                ControlEvaluationPlanReader.VersionSchema, version, token).ConfigureAwait(false);
            result = frozen.Result;
            return Result<FirstResponseDescriptor>.Success(frozen.Response);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<ControlEvaluationPlan>(AcceptedOperationBinding.Of(provenance),
            () => new ControlEvaluationPlan(request.TenantId, request.ProgramId, request.ControlId, logicalId),
            owner => owner.Acceptance, PrepareAsync,
            (ControlEvaluationPlan owner, ImmutableContentRef first) => owner.Define(provenance, request.ControlVersionId,
                body!, first, result!)), context, ct).ConfigureAwait(false);
        var response = await NativeContent.ResponseAsync<ControlEvaluationPlanVersionView>(content,
            request.TenantId, outcome, ct).ConfigureAwait(false);
        return PortiaCreateOutcomes.From(response,
            outcome.IsSuccess && outcome.Value is AcceptedAppendResult.Committed);
    }
}
