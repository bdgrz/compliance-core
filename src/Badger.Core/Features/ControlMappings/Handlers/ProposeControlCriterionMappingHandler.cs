using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.Aggregates;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Models;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Criteria.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Cntryl.Portia;
namespace Badger.Features.ControlMappings.Handlers;

/// <summary>
///     Proposes a mapping on the line of one (control, edition, criterion) tuple after resolving the program's
///     selected edition, the catalog entry and the control's exact approved version. The proposal id is the logical
///     operation identity, so an exact retry returns the original registration even after the proposal was reviewed,
///     and the same id with a changed intent conflicts. Proposals on different tuples never touch one another.
/// </summary>
public sealed class ProposeControlCriterionMappingHandler(NativeOperationExecutor operations,
    ControlMappingReader mappings, IAggregateReader reader, ICriteriaEntryAuthority criteriaAuthority,
    ControlActivationSource controls, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<ProposeControlCriterionMapping, ControlCriterionMappingRegistration>
{
    const string CommandKind = "ProposeControlCriterionMapping";

    public ValueTask<Result<ControlCriterionMappingRegistration>> HandleAsync(
        IRequestContext<ProposeControlCriterionMapping> context, CancellationToken ct) =>
        MappingLineFailures.ExecuteAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<ControlCriterionMappingRegistration>> HandleCoreAsync(
        IRequestContext<ProposeControlCriterionMapping> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.MappingId == Uuid.Empty || request.ControlId == Uuid.Empty || request.EditionId == Uuid.Empty ||
            request.ExpectedRevision < 0 || string.IsNullOrWhiteSpace(request.CriterionIdentifier))
            return Failure(RequestErrorKind.Validation,
                "A mapping proposal requires a mapping id, control, edition, criterion and a non-negative expected revision.");

        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var now = clock.GetUtcNow();
        var line = await mappings.ReadLineAsync(request.TenantId, request.ProgramId, request.ControlId,
            request.EditionId, request.CriterionIdentifier, request.MappingId, ct).ConfigureAwait(false);
        var provenance = RootOperation.Provenance(request.MappingId, CommandKind, line.Stream,
            ActorReference.ForMember(actor.MemberId, actor.Display), request.ExpectedRevision,
            AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        MappingLinePrepared? prepared = null;
        var outcome = await operations.ExecuteAsync(new NativeOperation<ControlCriterionMapping>(binding,
            () => new ControlCriterionMapping(request.TenantId, request.ProgramId, request.ControlId, request.EditionId, request.CriterionIdentifier, request.MappingId), owner => owner.Acceptance,
            async (owner, token) =>
            {
                var rules = await mappings.ComposeAsync(owner, token).ConfigureAwait(false);
                FirstResponseDescriptor? response = null;
                ImmutableContentRef? result = null;
                var criterionKind = string.Empty;
                var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId, request.ProgramId), token)
                    .ConfigureAwait(false);
                if (!program.IsCreated)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound, "The program was not found."));
                if (program.CriteriaEditionId != request.EditionId)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "A mapping must target the criteria edition the program has selected."));
                var entry = await CriteriaEntryAuthorityGuard.RequireAsync(criteriaAuthority, request.EditionId,
                    request.CriterionIdentifier, token).ConfigureAwait(false);
                if (!entry.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(entry.Error!);
                var control = await controls.LoadAsync(request.TenantId, request.ProgramId, request.ControlId, token)
                    .ConfigureAwait(false);
                if (!control.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(control.Error);
                if (control.Value.ApprovedVersion?.VersionId != request.ControlVersionId)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "A mapping must reference an approved version of the control."));
                var guard = rules.PrepareProposal(request.ControlVersionId, request.ExpectedRevision, request.Rationale,
                    request.ApplicabilityExplanation);
                if (!guard.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(guard.Error!);
                criterionKind = entry.Value.Kind;
                (response, result) = await NativeContent.FreezeAsync(content, request.TenantId,
                    ControlCriterionMapping.RegistrationSchema, new ControlCriterionMappingRegistration(request.MappingId,
                        request.ExpectedRevision + 1, (rules.View?.Versions.Count ?? 0) + 1), token).ConfigureAwait(false);

                var applied = rules.Propose(provenance, request.ControlVersionId, criterionKind, request.Rationale, request.ApplicabilityExplanation, actor.MemberId, actor.Display, now);
                if (!applied.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(applied.Error!);
                prepared = await MappingLineContent.PrepareAsync(content, owner, request, rules.Changes[^1],
                    MappingLineContent.Current(rules), MappingLineContent.Header(rules), result!, token).ConfigureAwait(false);
                return Result<FirstResponseDescriptor>.Success(response!);
            }, (owner, frozen) => owner.Apply(prepared ?? throw new InvalidOperationException("The native line was not prepared."), frozen)),
            context, ct).ConfigureAwait(false);
        return await NativeContent.ResponseAsync<ControlCriterionMappingRegistration>(content, request.TenantId, outcome, ct).ConfigureAwait(false);
    }

    static Result<ControlCriterionMappingRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<ControlCriterionMappingRegistration>.Failure(new RequestError(kind, message));
}
