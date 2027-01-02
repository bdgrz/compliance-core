using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Handlers;

/// <summary>Resolves original acceptance before mutable risk/person selection and freezes one exact owner assignment.</summary>
public sealed class AssignRiskOwnerHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<AssignRiskOwner>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<AssignRiskOwner> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.RiskId == Uuid.Empty ||
            request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An owner assignment requires a command id and a non-negative expected revision."));
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var stream = new RiskGovernance(request.TenantId, request.ProgramId, request.RiskId).Stream;
        var provenance = FindingContent.Provenance(request.CommandId, nameof(AssignRiskOwner), stream,
            ActorReference.ForMember(actor.MemberId, actor.Display), (ulong)request.ExpectedRevision,
            FindingCommands.Digest(request), clock.GetUtcNow()) with
        { FirstOwner = stream };
        ImmutableContentRef? ownerContent = null;
        ImmutableContentRef? result = null;
        try
        {
            var outcome = await operations.ExecuteAsync(new NativeOperation<RiskGovernance>(AcceptedOperationBinding.Of(provenance),
                () => new RiskGovernance(request.TenantId, request.ProgramId, request.RiskId, request.CommandId), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    try
                    {
                        var gate = owner.PrepareAssignOwner(request.ExpectedRevision);
                        if (!gate.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(gate.Error!);
                        var risk = await RiskOwnerResolution.RequireRiskAsync(reader, request.TenantId, request.ProgramId, request.RiskId, token).ConfigureAwait(false);
                        if (!risk.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(risk.Error!);
                        if (request.PersonId == Uuid.Empty || RiskCommands.InvalidText(request.Rationale))
                            return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                                "A risk owner requires a workforce person and a rationale of at most 4000 characters."));
                        var (exists, members) = await RiskOwnerResolution.ResolveAsync(reader, request.TenantId, request.PersonId, token).ConfigureAwait(false);
                        if (!exists)
                            return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                                "The risk owner must be a recorded workforce person in this organization."));
                        if (owner.Owner is { } current)
                        {
                            var existing = await FindingContent.ReadAsync<RiskOwnerView>(content, request.TenantId, current.OwnerContent, token).ConfigureAwait(false);
                            if (existing.PersonId == request.PersonId && existing.LinkedMemberIds.SequenceEqual(members))
                                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict, "The person already owns the risk."));
                        }
                        ownerContent = await FindingContent.WriteAsync(content, request.TenantId, RiskContent.OwnerSchema,
                            new RiskOwnerView(request.PersonId, members, request.Rationale.Trim(), provenance.Actor, provenance.AcceptedAt), token).ConfigureAwait(false);
                        var frozen = await RiskCommands.FreezeUnitAsync(content, request.TenantId, token).ConfigureAwait(false);
                        result = frozen.Result;
                        return Result<FirstResponseDescriptor>.Success(frozen.Response);
                    }
                    catch (ImmutableContentIntegrityException error)
                    {
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The exact risk owner source cannot be verified.", error is ImmutableContentUnavailableException));
                    }
                }, (owner, first) => owner.AssignOwner(provenance, ownerContent!, first, result!)), context, ct).ConfigureAwait(false);
            return await RiskCommands.UnitAsync(content, request.TenantId, outcome, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact risk owner content cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
