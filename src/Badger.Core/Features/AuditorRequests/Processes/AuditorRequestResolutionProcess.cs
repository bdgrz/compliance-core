using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     The ordered request resolution process: drain every admitted comment and sample selection, hold every admitted
///     response in canonical stream-key order, append the resolution once all are held, then settle every use as resolved.
///     The root is the resolution acceptance, so the complete intent exists on the request before any response is
///     touched; a response that is not materialized yet is a wait, not a failure. A receiver that proves the
///     resolution can never complete rejects it: the abort receiver cancels the resolution, which opens the request
///     again, and the settle stage then settles every use as canceled, each in its own command.
/// </summary>
static class AuditorRequestResolutionProcess
{
    public const string Acquire = "acquire";
    public const string Complete = "complete";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(AuditorRequestResolutionEffects.ProcessName,
        [nameof(AuditorRequestResolutionAccepted)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AuthorizeAuditorResponseRequestResolutionUse)],
                "Response stream keys in canonical unsigned UTF-8 order from the frozen manifest."),
            new ProcessStageDefinition(Complete, [nameof(CompleteAuditorRequestResolution)]),
            new ProcessStageDefinition(Settle, [nameof(SettleAuditorResponseRequestResolutionUse)]),
        ], [nameof(AbortAuditorRequestResolution)], Receiver);

    /// <summary>The canonical response keys of a frozen resolution: the targets of its acquire and settle stages.</summary>
    public static IEnumerable<string> ResponseKeys(Uuid tenant, Uuid programId, Uuid requestId,
        IEnumerable<AdmittedRequestChild> children) =>
        children.Where(static child => child.Kind == AdmittedRequestChildKind.Response).Select(child =>
            AuditorRequestResolutionEffects.ResponseKey(tenant, programId, requestId, child.ChildId));

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        var reader = services.GetRequiredService<IAggregateReader>();
        ClosureIntent intent;
        AuditorResolutionDecision decision;
        IReadOnlyList<AdmittedRequestChild> children;
        try
        {
            intent = await AuditorContent.ReadAsync<ClosureIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            decision = await AuditorContent.ReadAsync<AuditorResolutionDecision>(content, tenant, intent.AuthoredDecision,
                ct).ConfigureAwait(false);
            children = await AuditorRequestResolutionProofs.ChildrenAsync(content, tenant, intent, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen resolution cannot be verified yet: {exception.Message}");
        }

        var request = new AuditorRequest(tenant, decision.ProgramId, intent.ParentId);
        var root = record.Key.RootOperationId;
        var generation = (long)intent.ParentGeneration;
        switch (step.Receiver)
        {
            case nameof(AuthorizeAuditorResponseRequestResolutionUse):
                {
                    // Resolution drains the admitted comments and selections before the final response use collection.
                    var drained = await AuditorRequestResolutionProofs.DrainedAsync(reader, children, tenant,
                        decision.ProgramId, intent.ParentId, ct).ConfigureAwait(false);
                    if (!drained.IsSuccess)
                        throw new SourceFactVerificationException(drained.Error!.Message);
                    var responseId = ResponseOf(step.Target, tenant, decision, intent, children);
                    var response = await reader.HydrateAsync(new AuditorResponse(tenant, decision.ProgramId,
                        intent.ParentId, responseId), ct).ConfigureAwait(false);
                    // An accepted response that is not materialized yet blocks the resolution until it is.
                    if (response.Latest is not { } latest)
                        throw new SourceFactVerificationException("The auditor response is not materialized yet.");
                    return new AuthorizeAuditorResponseRequestResolutionUse(step.CommandId, record.Source,
                        response.Stream, root, generation, null, record.Intent, responseId, latest.Metadata.EventId,
                        (ulong)response.Revision, intent.ParentId, decision.ProgramId);
                }
            case nameof(CompleteAuditorRequestResolution):
                {
                    var drained = await AuditorRequestResolutionProofs.DrainedAsync(reader, children, tenant,
                        decision.ProgramId, intent.ParentId, ct).ConfigureAwait(false);
                    if (!drained.IsSuccess)
                        throw new SourceFactVerificationException(drained.Error!.Message);
                    var held = await AuditorRequestResolutionProofs.HeldAsync(reader, children, intent, decision, tenant,
                        intent.ParentId, step.CommandId, ct).ConfigureAwait(false);
                    if (!held.IsSuccess)
                        throw new SourceFactVerificationException(held.Error!.Message);
                    var proofs = await AuditorContent.WriteDeterministicAsync(content, tenant, step.CommandId,
                        AuditorContent.ProofsSchema, held.Value!, ct).ConfigureAwait(false);
                    return new CompleteAuditorRequestResolution(step.CommandId, record.Source, request.Stream, root,
                        generation, null, record.Intent, intent.ParentId, proofs);
                }
            case nameof(SettleAuditorResponseRequestResolutionUse):
                {
                    var owner = await reader.HydrateAsync(new AuditorRequest(tenant, decision.ProgramId, intent.ParentId,
                        step.CommandId, root), ct).ConfigureAwait(false);
                    var terminal = owner.TerminalResolution(root)
                        ?? throw new SourceFactVerificationException("The resolution has not ended yet.");
                    var responseId = ResponseOf(step.Target, tenant, decision, intent, children);
                    return new SettleAuditorResponseRequestResolutionUse(step.CommandId,
                        NativeFactReference.Of(owner.Stream, terminal),
                        new AuditorResponse(tenant, decision.ProgramId, intent.ParentId, responseId).Stream, root,
                        generation, null, record.Intent, responseId, intent.ParentId, decision.ProgramId,
                        terminal is AuditorRequestResolved ? SourceUseSettlementDisposition.ParentClosed
                            : SourceUseSettlementDisposition.Canceled);
                }
            case nameof(AbortAuditorRequestResolution):
                {
                    var owner = await reader.HydrateAsync(new AuditorRequest(tenant, decision.ProgramId, intent.ParentId,
                        step.CommandId, root), ct).ConfigureAwait(false);
                    if (owner.AcceptedResolution(root) is not { } accepted)
                        throw new SourceFactVerificationException("The accepted resolution is not visible yet.");
                    var terminal = owner.TerminalResolution(root);
                    // A resolution that already resolved the request recovers forward: only its settlements remain.
                    if (terminal is AuditorRequestResolved)
                        return null;
                    var refused = record.StageIndex == 0 && record.TargetIndex < record.Targets.Count
                        ? ResponseOf(record.Targets[record.TargetIndex], tenant, decision, intent, children)
                        : (Uuid?)null;
                    // A cancellation that committed before the process recorded it keeps its original proof.
                    var proof = terminal is AuditorRequestResolutionCanceled canceled
                        ? canceled.SourceProofs ?? throw new ImmutableContentIntegrityException(
                            "The original cancellation has no failure proof.")
                        : await AuditorContent.WriteAsync(content, tenant, AuditorContent.FailureSchema,
                            new AuditorRequestFailureProof(decision.ProgramId, intent.ParentId,
                                record.Note ?? "The resolution cannot hold every response it names.", refused, root,
                                generation, NativeFactReference.Of(owner.Stream, accepted), record.Intent), ct)
                            .ConfigureAwait(false);
                    return new AbortAuditorRequestResolution(step.CommandId, root, request.Stream, generation, 0, proof);
                }
            default:
                throw new InvalidOperationException($"{step.Receiver} is not a request resolution receiver.");
        }
    }

    static Uuid ResponseOf(string? target, Uuid tenant, AuditorResolutionDecision decision, ClosureIntent intent,
        IReadOnlyList<AdmittedRequestChild> children) =>
        children.FirstOrDefault(child => child.Kind == AdmittedRequestChildKind.Response &&
            AuditorRequestResolutionEffects.ResponseKey(tenant, decision.ProgramId, intent.ParentId, child.ChildId) ==
            target)?.ChildId
        ?? throw new InvalidOperationException($"{target} is not a response of the frozen resolution.");
}
