using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.Remediation.Handlers;

/// <summary>
///     The corrective-action pair of the generic settle receiver. The terminal fact is resolved from the finding: a
///     closed finding requires <c>parent_closed</c>, which installs the closed-generation fence, and a canceled closure
///     requires <c>canceled</c>. A missing terminal fact is a transient wait, never an inferred cancellation. The
///     settled requirement is the one the closure froze for this action at admission.
/// </summary>
sealed class SettleCorrectiveActionFindingClosureUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, FindingClosureVerifier verifier)
    : SettleSourceUseHandler<CorrectiveAction, SettleCorrectiveActionFindingClosureUse>(reader, executor, content, clock)
{
    protected override CorrectiveAction Open(SettleCorrectiveActionFindingClosureUse request, Uuid selectedCommandId) =>
        new(Uuid.Parse(request.Target.Realm, System.Globalization.CultureInfo.InvariantCulture), request.ProgramId,
            request.ReceivingOwnerId, request.SourceOwnerId, selectedCommandId);

    protected override async ValueTask<Result<SourceUseSource>> VerifyAsync(
        SettleCorrectiveActionFindingClosureUse request, CancellationToken ct)
    {
        var closure = await verifier.VerifyTerminalAsync(request.Source, request.Intent, request.OperationId,
            request.CommandId, ct).ConfigureAwait(false);
        if (closure.Error is not null)
            return Result<SourceUseSource>.Failure(closure.Error);
        var (finding, intent, decision, tenant) = (closure.Finding!, closure.Intent!, closure.Decision!, closure.TenantId);
        if (request.ReceivingOwnerId != intent.ParentId || request.ProgramId != decision.ProgramId ||
            request.Generation != (long)intent.ParentGeneration)
            return Fail("The settlement differs from the frozen closure intent.");
        IReadOnlyList<SourceUseRequirement> uses;
        try
        {
            uses = await ImmutableSelectionManifests.ReadAsync<SourceUseRequirement>(Content, tenant.ToString(),
                intent.SourceUses, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<SourceUseSource>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The frozen closure source uses cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        var action = Open(request, request.CommandId);
        if (uses.FirstOrDefault(use => use.SourceOwner == action.Stream) is not { } requirement)
            return Fail("The action is not a frozen source use of this closure.");
        var disposition = finding.TerminalClosure(request.OperationId) switch
        {
            FindingClosedV2 => SourceUseSettlementDisposition.ParentClosed,
            FindingClosureCanceled => SourceUseSettlementDisposition.Canceled,
            FindingClosureWithdrawn => SourceUseSettlementDisposition.Canceled,
            _ => (SourceUseSettlementDisposition?)null,
        };
        return Result<SourceUseSource>.Success(new SourceUseSource(intent.Header, request.Intent,
            FindingClosureEffects.UseKey(intent, action.Stream), requirement,
            nameof(SettleCorrectiveActionFindingClosureUse), disposition, null));
    }

    protected override Func<CorrectiveAction, OperationProvenance, ImmutableContentRef, long,
        SourceUseSettlementDisposition, Result> SettleOperationWithDisposition() =>
        (CorrectiveAction action, OperationProvenance provenance, ImmutableContentRef intent, long generation,
            SourceUseSettlementDisposition disposition) =>
            action.SettleFindingClosureUse(provenance, intent, generation, disposition);

    static Result<SourceUseSource> Fail(string message) =>
        Result<SourceUseSource>.Failure(new RequestError(RequestErrorKind.Conflict, message, false));
}
