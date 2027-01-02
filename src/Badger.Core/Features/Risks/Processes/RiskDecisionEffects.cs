using Cntryl.Portia;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
namespace Badger.Features.Risks.Processes;

/// <summary>Deterministic identities and keys of the risk decision process.</summary>
static class RiskDecisionEffects
{
    public const string ProcessName = "RiskDecisionProcess";

    /// <summary>The only generation of a decision; a canceled decision is never retried under its identity.</summary>
    public const long Generation = 0;

    /// <summary>The reservation key of the use a decision holds on one source owner.</summary>
    public static ReservationKey UseKey(Uuid decisionId, EventStreamAddress evaluation, EventStreamAddress source) =>
        new(decisionId, evaluation, (ulong)Generation, source,
            SourceUseReservations.PurposeName(SourceUsePurpose.RiskDecision));

    /// <summary>The tenant a risk stream belongs to.</summary>
    public static Uuid TenantOf(EventStreamAddress stream) =>
        Uuid.Parse(stream.Realm, System.Globalization.CultureInfo.InvariantCulture);

    public static RequestError Permanent(string message) => new(RequestErrorKind.Conflict, message, false);

    public static RequestError Transient(string message) => new(RequestErrorKind.Conflict, message, true);
}
