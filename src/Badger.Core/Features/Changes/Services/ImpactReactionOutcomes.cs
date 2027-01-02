using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.Changes.Services;

/// <summary>
///     The non-fatal answers a compliance-impact receiver gives a reactor: the source event is superseded, the source
///     decision is not independent of the assessment, or a dependency has not caught up and the reaction must be retried
///     with its checkpoint kept. Every other failure is a real conflict and stops the reactor.
/// </summary>
public static class ImpactReactionOutcomes
{
    /// <summary>
    ///     The exact source event is proven obsolete: a newer content version, an already recorded decision or a
    ///     later assessment owns the outcome it would have produced. Retrying cannot change the answer.
    /// </summary>
    public static RequestError Superseded { get; } = new(RequestErrorKind.Conflict,
        "The source event is superseded; nothing remains to apply for it.", false);

    /// <summary>
    ///     The member who assessed the impact also made the description decision. That never becomes valid, so the decision
    ///     is not copied and the record keeps its "needs review" status until another member decides.
    /// </summary>
    public static RequestError NotIndependent { get; } = new(RequestErrorKind.Forbidden,
        "The impact assessor cannot also decide the description review; another member must decide it.", false);

    /// <summary>
    ///     Sends the effect of a reaction. A superseded or not independent answer ends the reaction for its exact source event and lets the
    ///     checkpoint advance; a transient answer or any other failure throws so the checkpoint is kept and the event is
    ///     replayed.
    /// </summary>
    public static async ValueTask SendAsync(IRequestBus bus, IRequest command, IReactorContext context,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(context);
        var result = await bus.SendAsync(command, context, ct).ConfigureAwait(false);
        if (!result.IsSuccess && !IsTerminal(result.Error!))
            throw new ReactionCommandFailedException(result.Error!);
    }

    public static async ValueTask SendAsync(IRequestBus bus, IRequest<UnitResult> command, IReactorContext context, CancellationToken ct)
    {
        var result = await bus.SendAsync(command, context, ct).ConfigureAwait(false);
        if (!result.IsSuccess && !IsTerminal(result.Error!))
            throw new ReactionCommandFailedException(result.Error!);
    }

    /// <summary>Whether an error is the superseded answer; compared by value so it survives any transport.</summary>
    public static bool IsSuperseded(RequestError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Kind == Superseded.Kind && !error.IsTransient &&
               string.Equals(error.Message, Superseded.Message, StringComparison.Ordinal);
    }

    /// <summary>Whether an error ends the reaction for its source event without an effect.</summary>
    static bool IsTerminal(RequestError error) => IsSuperseded(error) ||
        error.Kind == NotIndependent.Kind && !error.IsTransient &&
        string.Equals(error.Message, NotIndependent.Message, StringComparison.Ordinal);

    /// <summary>A dependency of the effect is not visible yet; retrying later can succeed.</summary>
    public static RequestError NotReady(string reason) => new(RequestErrorKind.Conflict, reason, true);

    /// <summary>
    ///     Classifies a description decision against the owner's retained assessments. Returns null when the decision
    ///     decides the current assessment and may be applied.
    /// </summary>
    /// <param name="requestedVersion">Content version the decision was derived for.</param>
    /// <param name="currentVersion">Current content version of the owner.</param>
    /// <param name="requestedAssessmentRetained">Whether the owner retains the exact assessment the decision names.</param>
    /// <param name="alreadyDecided">Whether the current version already has a recorded description decision.</param>
    /// <param name="decidedAt">When the source decision was made.</param>
    /// <param name="assessedAt">When the named assessment was made.</param>
    public static RequestError? ClassifyDecision(int requestedVersion, int currentVersion,
        bool requestedAssessmentRetained, bool alreadyDecided, DateTimeOffset decidedAt, DateTimeOffset assessedAt)
    {
        if (requestedVersion > currentVersion)
            return NotReady("The assessment the decision names is not visible on its owner yet.");
        if (!requestedAssessmentRetained)
            return null;
        if (requestedVersion < currentVersion || alreadyDecided || decidedAt < assessedAt)
            return Superseded;
        return null;
    }
}
