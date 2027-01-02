using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Events;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.Risks.Services;
/// <summary>Native first-owner acceptance; exact retries are resolved before mutable source selection.</summary>
public sealed class RiskEvaluationOperations(IAggregateReader reader, RiskEvaluationReader evaluations,
    NativeOperationExecutor operations, IImmutableContentStore content, TimeProvider clock, RiskMethodReader methodSources)
{
    /// <summary>
    ///     Records an inherent or target assessment. Both depend only on the evaluation and the named method version; a
    ///     later method change raises a reassessment trigger that blocks the residual assessment.
    /// </summary>
    public async ValueTask<Result<RiskAssessmentView>> RecordAssessmentAsync(IRequestContext<RecordRiskAssessment> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.Phase == RiskEvaluation.Residual)
            return Result<RiskAssessmentView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Request a residual assessment through the residual assessments of the risk."));
        var actor = RiskActor.From(context.Actor, request.TenantId);
        return await ExecuteAsync<RecordRiskAssessment, RiskAssessmentView>(context, request.TenantId, request.ProgramId, request.RiskId,
            request.CommandId, request.ExpectedRevision, nameof(RecordRiskAssessment), actor,
            async (snapshot, at, token) =>
            {
                var found = await RequireRiskAsync(request.TenantId, request.ProgramId, request.RiskId, token).ConfigureAwait(false);
                if (!found.IsSuccess)
                    return found;
                var methods = await methodSources.ReadAsync(request.TenantId, request.ProgramId, token).ConfigureAwait(false);
                if (methods.Current is not { } method || method.Version != request.MethodVersion)
                    return Result.Failure(new RequestError(RequestErrorKind.Conflict, "Assessments must name the current risk method version."));
                return Outcome(snapshot.Rules.RecordAssessment(request.ProgramId, request.ExpectedRevision, request.CommandId, method,
                    request.Phase, request.Likelihood, request.Impact, request.Rationale, actor.MemberId, actor.Display, at));
            }, ct).ConfigureAwait(false);
    }
    /// <summary>
    ///     Admits a residual assessment as a pending decision. <c>RiskDecisionProcess</c> records it once the risk method,
    ///     the risk governance and, under mitigate, the accepted control treatment are held unchanged by their owners.
    /// </summary>
    public async ValueTask<Result<OperationAcceptedResponse>> RecordResidualAssessmentAsync(
        IRequestContext<RecordResidualRiskAssessment> context, RiskGovernanceReader governanceReader, CancellationToken ct)
    {
        var request = context.Request;
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var authored = new RecordRiskAssessment(request.CommandId, request.TenantId, request.ProgramId, request.RiskId,
            request.ExpectedRevision, request.MethodVersion, RiskEvaluation.Residual, request.Likelihood, request.Impact, request.Rationale);
        return await RequestDecisionAsync(context, request.TenantId, request.ProgramId, request.RiskId, request.CommandId,
            request.ExpectedRevision, nameof(RecordResidualRiskAssessment), RiskDecision.ResidualAssessment,
            AuthoredIntentDigest.Compute(authored), actor, governanceReader, (snapshot, method, governance, at, _) =>
            {
                if (method.Version != request.MethodVersion)
                    return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "Assessments must name the current risk method version.")));
                var assessments = snapshot.ToView().Assessments;
                if (governance.OpenTriggers(request.RiskId, assessments)
                    .Any(trigger => !assessments.Any(assessment => assessment.Phase == RiskEvaluation.Inherent &&
                        assessment.AssessedAt > trigger.RaisedAt)))
                    return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "Record an inherent assessment after every outstanding reassessment requirement before residual scoring.")));
                return ValueTask.FromResult(Outcome(snapshot.Rules.RecordAssessment(request.ProgramId, request.ExpectedRevision,
                    request.CommandId, method, RiskEvaluation.Residual, request.Likelihood, request.Impact, request.Rationale,
                    actor.MemberId, actor.Display, at, governance.HasAcceptedControlTreatment(request.RiskId))));
            }, ct).ConfigureAwait(false);
    }
    public async ValueTask<Result> ChooseTreatmentAsync(IRequestContext<ChooseRiskTreatment> context, CancellationToken ct)
    {
        var request = context.Request;
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var result = await ExecuteAsync<ChooseRiskTreatment, UnitResult>(context, request.TenantId, request.ProgramId, request.RiskId,
            request.CommandId, request.ExpectedRevision, nameof(ChooseRiskTreatment), actor,
            async (snapshot, at, token) =>
            {
                var found = await RequireRiskAsync(request.TenantId, request.ProgramId, request.RiskId, token).ConfigureAwait(false);
                return !found.IsSuccess ? found : Outcome(snapshot.Rules.ChooseTreatment(request.ProgramId, request.ExpectedRevision,
                    request.Kind, request.Rationale, actor.MemberId, actor.Display, at, request.CommandId, AuthoredIntentDigest.Compute(request)));
            }, ct).ConfigureAwait(false);
        return result.IsSuccess ? Result.Success : Result.Failure(result.Error!);
    }
    /// <summary>
    ///     Admits an acceptance as a pending decision. <c>RiskDecisionProcess</c> records it once the risk method with its
    ///     appetite threshold and the risk governance with its owner are held unchanged by their owners.
    /// </summary>
    public async ValueTask<Result<OperationAcceptedResponse>> AcceptAsync(IRequestContext<AcceptRisk> context,
        IAccessGrantPermissionAuthorizer permissions, RiskGovernanceReader governanceReader,
        ISeparationOfDutiesWaiverProofResolver waivers, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Forbidden, "Risk acceptance requires a personal HTTP invocation."));
        var request = context.Request;
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var permission = request.ApproverAuthority == "above_appetite"
            ? "risks.accept_above_appetite" : RbacPermissions.RiskAcceptanceFor(request.ApproverAuthority);
        var held = permission is not null && await permissions.IsAllowedAsync(request.TenantId, actor.UserId, actor.MemberId,
            request.ProgramId, permission, ct).ConfigureAwait(false);
        if (!held)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Forbidden,
                "The current actor does not hold the requested risk acceptance authority."));
        return await RequestDecisionAsync(context, request.TenantId, request.ProgramId, request.RiskId, request.CommandId,
            request.ExpectedRevision, nameof(AcceptRisk), RiskDecision.Acceptance, AuthoredIntentDigest.Compute(request), actor,
            governanceReader, async (snapshot, method, governance, at, token) =>
            {
                if (snapshot.FindAssessment(request.ResidualAssessmentId) is not { Phase: RiskEvaluation.Residual })
                    return Result.Failure(new RequestError(RequestErrorKind.Conflict, "Accept the current residual assessment."));
                Uuid? ownerMemberId = null;
                if (governance.OwnerOf(request.RiskId) is { } owner)
                {
                    var (_, currentMemberIds) = await RiskOwnerResolution.ResolveAsync(reader, request.TenantId, owner.PersonId, token).ConfigureAwait(false);
                    // Any member recorded at assignment or linked now is the same person as the risk owner. The
                    // acceptance names the owner's member only when exactly one is known.
                    var ownerMemberIds = owner.LinkedMemberIds.Union(currentMemberIds).ToArray();
                    ownerMemberId = ownerMemberIds.Contains(actor.MemberId) ? actor.MemberId
                        : ownerMemberIds is [var only] ? only : null;
                }
                SeparationOfDutiesWaiverProof? waiver = null;
                if (request.SeparationOfDutiesWaiverId is { } waiverId)
                {
                    var scope = new SeparationOfDutiesWaiverProofScope(request.TenantId, waiverId, actor.MemberId, actor.MemberId,
                        SeparationOfDutiesActions.Approve, SeparationOfDutiesRecordTypes.Risk, request.RiskId, request.ResidualAssessmentId, request.ExpectedRevision);
                    var resolved = await waivers.ResolveAsync(scope, at, token).ConfigureAwait(false);
                    if (!resolved.IsSuccess)
                        return Result.Failure(resolved.Error!);
                    waiver = resolved.Value;
                }
                return Outcome(snapshot.Rules.Accept(request.ProgramId, request.ExpectedRevision, request.CommandId, request.ResidualAssessmentId,
                    method, request.ApproverAuthority, held, request.ExpiresAt, request.Rationale, actor.MemberId, actor.Display, at, ownerMemberId, waiver));
            }, ct).ConfigureAwait(false);
    }
    async ValueTask<Result<TOut>> ExecuteAsync<TRequest, TOut>(IRequestContext<TRequest> context, Uuid tenant, Uuid program, Uuid risk,
        Uuid command, long expected, string kind, RiskActor actor, Func<RiskEvaluationReadSnapshot, DateTimeOffset, CancellationToken, ValueTask<Result>> prepare,
        CancellationToken ct) where TRequest : IRequestBase where TOut : notnull
    {
        if (tenant == Uuid.Empty || program == Uuid.Empty || risk == Uuid.Empty || command == Uuid.Empty || expected < 0 || actor.MemberId == Uuid.Empty)
            return Result<TOut>.Failure(new RequestError(RequestErrorKind.Validation, "An evaluation operation requires its typed identity and exact non-negative revision."));
        var provenance = OwnerProvenance.For(new RiskEvaluation(tenant, risk), command, kind,
            ActorReference.ForMember(actor.MemberId, actor.Display), risk.ToString(), unchecked((ulong)expected), AuthoredIntentDigest.Compute(context.Request), clock.GetUtcNow())
            with
        { FirstOwner = new RiskEvaluation(tenant, risk).Stream };
        try
        {
            FrozenRiskEvaluationMutation? frozen = null;
            Badger.Features.Proofs.Models.ImmutableContentRef? result = null;
            long sequence = 0;
            ulong physical = 0;
            var accepted = await operations.ExecuteAsync(new NativeOperation<RiskEvaluation>(AcceptedOperationBinding.Of(provenance),
                () => new RiskEvaluation(tenant, risk, command), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    if (owner.Revision != expected || owner.Header is not null && owner.ProgramId != program)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict, "The evaluation requires its original expected revision and exact program."));
                    var open = owner.PrepareChange();
                    if (!open.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(open.Error!);
                    var snapshot = await evaluations.ReadAsync(owner, program, token).ConfigureAwait(false);
                    var before = snapshot.ToView();
                    var valid = await prepare(snapshot, provenance.AcceptedAt, token).ConfigureAwait(false);
                    if (!valid.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(valid.Error!);
                    frozen = await RiskEvaluationContent.FreezeAsync(content, before, snapshot.Rules, kind, token).ConfigureAwait(false);
                    var response = frozen.Mutation switch
                    {
                        RiskAssessmentRecordedBody assessment => await NativeContent.FreezeAsync(content, tenant, RiskEvaluationContent.AssessmentResultSchema, assessment.Assessment, token).ConfigureAwait(false),
                        _ => await NativeContent.FreezeUnitAsync(content, tenant, token).ConfigureAwait(false),
                    };
                    result = response.Result;
                    sequence = owner.NativeSequence;
                    physical = owner.CommittedStreamPosition;
                    return Result<FirstResponseDescriptor>.Success(response.Response);
                }, (owner, first) => owner.Append(RiskEvaluationContent.Fact(frozen!, sequence + 1, provenance, first, result!), frozen!, sequence, physical)), context, ct).ConfigureAwait(false);
            if (accepted.IsSuccess)
            {
                var descriptor = accepted.Value switch
                {
                    AcceptedAppendResult.Committed committed => committed.Response,
                    AcceptedAppendResult.Replayed replayed => replayed.Response,
                    _ => null,
                };
                var schema = kind == nameof(RecordRiskAssessment) ? RiskEvaluationContent.AssessmentResultSchema : UnitResult.Schema;
                if (descriptor is not null && (descriptor.HttpStatus != 200 || descriptor.ContentType != ImmutableContentStoreExtensions.JsonMediaType ||
                    descriptor.ResultSchema != schema || descriptor.Body is not StandardResponseBody body || body.Content.Schema != schema))
                    throw new ImmutableContentIntegrityException("The evaluation original response has another exact result schema or HTTP representation.");
            }
            return await NativeContent.ResponseAsync<TOut>(content, tenant, accepted, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<TOut>.Failure(RiskEvaluationReadFailure.Of(error));
        }
    }
    async ValueTask<Result<OperationAcceptedResponse>> RequestDecisionAsync<TRequest>(IRequestContext<TRequest> context,
        Uuid tenant, Uuid program, Uuid risk, Uuid command, long expected, string kind, string decision, string authoredIntent,
        RiskActor actor, RiskGovernanceReader governanceReader,
        Func<RiskEvaluationReadSnapshot, RiskMethodVersionView, RiskGovernanceSnapshot, DateTimeOffset, CancellationToken, ValueTask<Result>> decide,
        CancellationToken ct) where TRequest : IRequestBase
    {
        if (tenant == Uuid.Empty || program == Uuid.Empty || risk == Uuid.Empty || command == Uuid.Empty || expected < 0 || actor.MemberId == Uuid.Empty)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "A risk decision requires its typed identity and exact non-negative revision."));
        var stream = new RiskEvaluation(tenant, risk).Stream;
        var provenance = OwnerProvenance.For(new RiskEvaluation(tenant, risk), command, kind,
            ActorReference.ForMember(actor.MemberId, actor.Display), risk.ToString(), (ulong)expected, authoredIntent,
            clock.GetUtcNow()) with
        { FirstOwner = stream };
        try
        {
            ImmutableContentRef? intent = null;
            var accepted = await operations.ExecuteAsync(new NativeOperation<RiskEvaluation>(AcceptedOperationBinding.Of(provenance),
                () => new RiskEvaluation(tenant, risk, command), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    var found = await RequireRiskAsync(tenant, program, risk, token).ConfigureAwait(false);
                    if (!found.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(found.Error!);
                    if (owner.Revision != expected || owner.Header is not null && owner.ProgramId != program)
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The evaluation requires its original expected revision and exact program."));
                    var open = owner.PrepareChange();
                    if (!open.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(open.Error!);
                    var frozen = await FreezeDecisionAsync(owner, program, provenance, governanceReader, decide, token).ConfigureAwait(false);
                    if (!frozen.IsSuccess)
                        return Result<FirstResponseDescriptor>.Failure(frozen.Error!);
                    intent = frozen.Value;
                    return Result<FirstResponseDescriptor>.Success(await FindingContent.AcceptedResponseAsync(content, tenant, command,
                        RegisterFirmStaffHandler.StatusUrlTemplate, provenance.AcceptedAt, token).ConfigureAwait(false));
                }, (owner, first) => owner.RequestDecision(provenance, decision, intent!, first)), context, ct).ConfigureAwait(false);
            return await FindingContent.ResponseAsync<OperationAcceptedResponse>(content, tenant, accepted, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<OperationAcceptedResponse>.Failure(RiskEvaluationReadFailure.Of(error));
        }
    }
    /// <summary>
    ///     Decides against the current facts and freezes the result with the exact facts it relied on. A risk without an
    ///     owner or trigger has no governance fact yet: its revision zero is still held, and the evaluation's own latest
    ///     fact stands in as the content event.
    /// </summary>
    async ValueTask<Result<ImmutableContentRef>> FreezeDecisionAsync(RiskEvaluation owner, Uuid program, OperationProvenance provenance,
        RiskGovernanceReader governanceReader,
        Func<RiskEvaluationReadSnapshot, RiskMethodVersionView, RiskGovernanceSnapshot, DateTimeOffset, CancellationToken, ValueTask<Result>> decide,
        CancellationToken ct)
    {
        var (tenant, risk) = (owner.TenantId, owner.Id);
        var snapshot = await evaluations.ReadAsync(owner, program, ct).ConfigureAwait(false);
        var methods = await methodSources.ReadAsync(tenant, program, ct).ConfigureAwait(false);
        if (methods.Current is not { } method)
            return Fail("Publish the risk method before deciding on a risk.");
        var governance = await governanceReader.ReadRiskAsync(tenant, program, risk, ct).ConfigureAwait(false);
        var governanceOwner = await reader.HydrateAsync(new RiskGovernance(tenant, program, risk), ct).ConfigureAwait(false);
        if (governanceOwner.Revision != governance.RevisionOf(risk))
            return Fail("The risk governance changed while the decision was prepared; retry.", true);
        var decided = await decide(snapshot, method, governance, provenance.AcceptedAt, ct).ConfigureAwait(false);
        if (!decided.IsSuccess)
            return Result<ImmutableContentRef>.Failure(decided.Error!);
        var mutation = snapshot.Rules.PendingChanges.Single();
        var published = methods.Facts[^1];
        var methodStream = new RiskMethod(tenant, program).Stream;
        var (held, heldStream, heldContent) = governanceOwner.Latest switch
        {
            RiskOwnerAssigned assigned => ((DomainEvent)assigned, governanceOwner.Stream, assigned.OwnerContent),
            RiskReassessmentTriggered triggered => (triggered, governanceOwner.Stream, triggered.TriggerContent),
            _ => (snapshot.Facts[^1], owner.Stream, ((IRiskEvaluationFact)snapshot.Facts[^1]).ChangeContent),
        };
        var uses = new List<SourceUseRequirement>
        {
            new(methodStream, NativeFactReference.Of(methodStream, published), (ulong)published.PublishedVersion,
                SourceUsePurpose.RiskDecision, published.Content),
            new(governanceOwner.Stream, NativeFactReference.Of(heldStream, held), (ulong)governanceOwner.Revision,
                SourceUsePurpose.RiskDecision, heldContent),
        };
        Uuid? controlId = null;
        if (mutation is RiskAssessmentRecordedBody && snapshot.Treatment is { Kind: "mitigate" })
        {
            controlId = governance.AcceptedControlTreatment(risk)!.ControlId;
            var line = await reader.HydrateAsync(new RiskTreatmentAssertion(tenant, program, risk, controlId.Value), ct).ConfigureAwait(false);
            if (line.Accepted is not { Reviewed: { } reviewed } treatment)
                return Fail("The accepted control treatment changed while the decision was prepared; retry.", true);
            uses.Add(new SourceUseRequirement(line.Stream, NativeFactReference.Of(line.Stream, reviewed), (ulong)reviewed.Revision,
                SourceUsePurpose.RiskDecision, treatment.Proposed.TreatmentContent));
        }
        var manifest = await content.WriteSelectionAsync(NativeContent.Realm(tenant), Uuid.CreateVersion4(), SourceUseRequirement.Schema,
            uses, SelectionOrder.CanonicalKey, ct).ConfigureAwait(false);
        return Result<ImmutableContentRef>.Success(await NativeContent.WriteAsync(content, tenant, RiskDecisionIntent.Schema,
            new RiskDecisionIntent(FindingContent.Header(provenance, provenance.AcceptedAt), program, risk, controlId,
                mutation as RiskAssessmentRecordedBody, mutation as RiskAcceptedBody, manifest), ct).ConfigureAwait(false));
        static Result<ImmutableContentRef> Fail(string message, bool transient = false) =>
            Result<ImmutableContentRef>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
    }
    async ValueTask<Result> RequireRiskAsync(Uuid tenant, Uuid program, Uuid risk, CancellationToken ct)
    {
        var draft = await reader.HydrateAsync(new RiskDraft(tenant, risk), ct).ConfigureAwait(false);
        return draft.IsCreated && draft.ProgramId == program ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The risk was not found."));
    }
    static Result Outcome(Badger.Features.Versioning.Models.CommandFailure? failure) => failure is null ? Result.Success : Result.Failure(failure.ToRequestError());
}
