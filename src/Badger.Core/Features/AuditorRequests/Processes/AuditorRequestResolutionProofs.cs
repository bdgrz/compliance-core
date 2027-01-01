using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>Derives the held disposition proofs and drain checks of a resolution from the authoritative child owners.</summary>
static class AuditorRequestResolutionProofs
{
    /// <summary>The frozen admitted-child manifest of a resolution.</summary>
    public static async ValueTask<IReadOnlyList<AdmittedRequestChild>> ChildrenAsync(IImmutableContentStore content,
        Uuid tenant, ClosureIntent intent, CancellationToken ct) =>
        await ImmutableSelectionManifests.ReadAsync<AdmittedRequestChild>(content, tenant.ToString(),
            intent.AdmittedChildren, ct).ConfigureAwait(false);

    /// <summary>
    ///     Confirms that every admitted comment and sample selection of the frozen manifest is materialized: a resolution
    ///     drains these before it acquires its responses, and a later close never discards them. An unmaterialized child
    ///     is a wait, not a failure.
    /// </summary>
    public static async ValueTask<Result> DrainedAsync(IAggregateReader reader, IReadOnlyList<AdmittedRequestChild> children,
        Uuid tenant, Uuid programId, Uuid requestId, CancellationToken ct)
    {
        foreach (var child in children)
        {
            switch (child.Kind)
            {
                case AdmittedRequestChildKind.Comment:
                    var thread = await reader.HydrateAsync(new AuditorFeedbackThread(tenant, programId, requestId,
                        child.ChildId), ct).ConfigureAwait(false);
                    if (!thread.IsMaterialized)
                        return Waiting("An admitted comment is not materialized yet.");
                    break;
                case AdmittedRequestChildKind.SampleSelection:
                    var selection = await reader.HydrateAsync(new AuditorSampleSelection(tenant, programId, requestId,
                        child.ChildId), ct).ConfigureAwait(false);
                    if (!selection.IsMaterialized)
                        return Waiting("An admitted sample selection is not materialized yet.");
                    break;
            }
        }

        return Result.Success;
    }

    /// <summary>
    ///     The held accepted disposition of every admitted response in canonical key order, or the reason one is not held.
    ///     A grant that is not visible yet is transient; a response that is held without an accepted disposition for its
    ///     delivered version is permanent.
    /// </summary>
    public static async ValueTask<Result<IReadOnlyList<ResponseDispositionProof>>> HeldAsync(IAggregateReader reader,
        IReadOnlyList<AdmittedRequestChild> children, ClosureIntent intent, AuditorResolutionDecision decision,
        Uuid tenant, Uuid requestId, Uuid commandId, CancellationToken ct)
    {
        var proofs = new List<ResponseDispositionProof>();
        foreach (var child in children.Where(static child => child.Kind == AdmittedRequestChildKind.Response)
                     .OrderBy(child => AuditorRequestResolutionEffects.ResponseKey(tenant, decision.ProgramId, requestId,
                         child.ChildId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var response = await reader.HydrateAsync(new AuditorResponse(tenant, decision.ProgramId, requestId,
                child.ChildId, commandId).ForSourceUse(candidate => AuditorRequestResolutionEffects.UseKey(intent, candidate.Stream)), ct).ConfigureAwait(false);
            if (response.Uses.Find(AuditorRequestResolutionEffects.UseKey(intent, response.Stream)) is not
                { GrantFact: { } grant, IsActive: true })
                return Failure("A response is not held by this resolution yet.", true);
            if (response.Disposition is not { Outcome: "accepted" } disposition || response.Delivery is null)
                return Failure("A held response has no accepted external disposition.", false);
            proofs.Add(new ResponseDispositionProof(child.ChildId, (int)disposition.Version,
                NativeFactReference.Of(response.Stream, disposition), NativeFactReference.Of(response.Stream, grant)));
        }

        return Result<IReadOnlyList<ResponseDispositionProof>>.Success(proofs);
    }

    static Result Waiting(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Conflict, message, true));

    static Result<IReadOnlyList<ResponseDispositionProof>> Failure(string message, bool transient) =>
        Result<IReadOnlyList<ResponseDispositionProof>>.Failure(
            new RequestError(RequestErrorKind.Conflict, message, transient));
}
