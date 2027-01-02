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
using Badger.Features.AuditorRequests.Processes;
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
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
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
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Remediation.Processes;

/// <summary>
///     The ordered finding closure process: hold every admitted action in canonical stream-key order, append the
///     closure once all are held, then settle every use as closed. The root is the closure acceptance, so the complete
///     intent exists on the finding before any action is touched; an action that is not materialized yet is a wait, not
///     a failure. A permanent proof mismatch cancels the closure through <see cref="FindingClosureFences" />, which also
///     settles every use as canceled; the abort receiver is therefore dispatched by the receivers that prove the
///     mismatch and the factory builds no command for it.
/// </summary>
static class FindingClosureProcess
{
    public const string Acquire = "acquire";
    public const string Complete = "complete";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(FindingClosureEffects.ProcessName,
        [nameof(FindingClosureAccepted)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AuthorizeCorrectiveActionFindingClosureUse)],
                "Action stream keys in canonical unsigned UTF-8 order from the frozen manifest."),
            new ProcessStageDefinition(Complete, [nameof(CompleteFindingClosure)]),
            new ProcessStageDefinition(Settle, [nameof(SettleCorrectiveActionFindingClosureUse)]),
        ], [nameof(AbortFindingClosure)], Receiver);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        var reader = services.GetRequiredService<IAggregateReader>();
        ClosureIntent intent;
        ClosureDecision decision;
        IReadOnlyList<AdmittedChild> children;
        try
        {
            intent = await FindingContent.ReadAsync<ClosureIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            decision = await FindingContent.ReadAsync<ClosureDecision>(content, tenant, intent.AuthoredDecision, ct)
                .ConfigureAwait(false);
            children = await ImmutableSelectionManifests.ReadAsync<AdmittedChild>(content, record.Key.Realm,
                intent.AdmittedChildren, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new SourceFactVerificationException($"The frozen closure cannot be verified yet: {exception.Message}");
        }

        // A finding without planned actions has no use to hold or settle, so its per-action steps are skipped.
        if (step.Target is null && step.Receiver is nameof(AuthorizeCorrectiveActionFindingClosureUse)
                or nameof(SettleCorrectiveActionFindingClosureUse))
            return null;

        var finding = new FindingAggregate(tenant, decision.ProgramId, intent.ParentId);
        var root = record.Key.RootOperationId;
        var generation = (long)intent.ParentGeneration;
        switch (step.Receiver)
        {
            case nameof(AuthorizeCorrectiveActionFindingClosureUse):
                {
                    var actionId = ActionOf(step, tenant, decision, intent, children);
                    var action = await reader.HydrateAsync(new CorrectiveAction(tenant, decision.ProgramId, intent.ParentId,
                        actionId), ct).ConfigureAwait(false);
                    // An accepted action that is not materialized yet blocks the closure until it is.
                    if (action.Latest is not { } latest)
                        throw new SourceFactVerificationException("The corrective action is not materialized yet.");
                    return new AuthorizeCorrectiveActionFindingClosureUse(step.CommandId, record.Source, action.Stream, root,
                        generation, null, record.Intent, actionId, latest.Metadata.EventId, action.Revision,
                        intent.ParentId, decision.ProgramId);
                }
            case nameof(CompleteFindingClosure):
                {
                    var held = await FindingClosureProofs.HeldAsync(reader, content, finding, intent, decision, tenant,
                        step.CommandId, ct).ConfigureAwait(false);
                    if (!held.IsSuccess)
                        throw new SourceFactVerificationException(held.Error!.Message);
                    var proofs = await FindingContent.WriteDeterministicAsync(content, tenant, step.CommandId,
                        FindingContent.ProofsSchema, held.Value!, ct).ConfigureAwait(false);
                    return new CompleteFindingClosure(step.CommandId, record.Source, finding.Stream, root, generation, null,
                        record.Intent, intent.ParentId, proofs);
                }
            case nameof(SettleCorrectiveActionFindingClosureUse):
                {
                    var closed = record.Facts.GetValueOrDefault(nameof(CompleteFindingClosure))
                        ?? throw new SourceFactVerificationException("The closed fact is not recorded on the process yet.");
                    var actionId = ActionOf(step, tenant, decision, intent, children);
                    return new SettleCorrectiveActionFindingClosureUse(step.CommandId, closed,
                        new CorrectiveAction(tenant, decision.ProgramId, intent.ParentId, actionId).Stream, root, generation,
                        null, record.Intent, actionId, intent.ParentId, decision.ProgramId,
                        Badger.Features.SourceUse.Models.SourceUseSettlementDisposition.ParentClosed);
                }
            case nameof(AbortFindingClosure):
                return null;
            default:
                throw new InvalidOperationException($"{step.Receiver} is not a finding closure receiver.");
        }
    }

    static Uuid ActionOf(ProcessStep step, Uuid tenant, ClosureDecision decision, ClosureIntent intent,
        IReadOnlyList<AdmittedChild> children) =>
        children.FirstOrDefault(child => FindingClosureEffects.ActionKey(tenant, decision.ProgramId, intent.ParentId,
            child.ChildId) == step.Target)?.ChildId
        ?? throw new InvalidOperationException($"{step.Target} is not an action of the frozen closure.");
}
