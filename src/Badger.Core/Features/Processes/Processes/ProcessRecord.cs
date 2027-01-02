using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>
/// The durable CAS record of one ordered process. It freezes the accepted source fact, the immutable intent and the
/// canonical target list, and tracks the stage, receiver and target cursor, attempts, due time, lease and state.
/// <see cref="Version"/> is assigned by the store and must match on every replace.
/// </summary>
public sealed record ProcessRecord(ProcessKey Key, NativeFactReference Source, string Episode,
    ImmutableContentRef Intent, IReadOnlyList<string> Targets, int StageIndex, int ReceiverIndex, int TargetIndex,
    int AbortIndex, ProcessState State, int Attempts, DateTimeOffset NextDueAt, ProcessLease? Lease, string? Note,
    long Version)
{
    /// <summary>
    ///     The native fact each receiver of this record committed or replayed, by receiver name. A later receiver
    ///     builds its source proof from them, so a crash between receivers never loses what an earlier one produced.
    /// </summary>
    public IReadOnlyDictionary<string, NativeFactReference> Facts { get; init; } =
        new Dictionary<string, NativeFactReference>(StringComparer.Ordinal);

    /// <summary>When and from which state the record entered quarantine; null outside quarantine.</summary>
    public ProcessQuarantineEntry? Quarantine { get; init; }

    /// <summary>
    ///     The key under which <see cref="Facts"/> keeps the fact a step produced: the receiver name, and for a step that
    ///     dispatched against one canonical target the receiver and that target, so each target keeps its own fact.
    /// </summary>
    public static string FactKey(string receiver, string? target) =>
        target is null ? receiver : $"{receiver}:{target}";

    /// <summary>A new pending record at the first stage, due immediately.</summary>
    public static ProcessRecord Start(ProcessKey key, NativeFactReference source, string episode,
        ImmutableContentRef intent, IEnumerable<string> targets, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(targets);
        // Keys are acquired in canonical unsigned UTF-8 order regardless of authored input order.
        var canonical = targets.Distinct(StringComparer.Ordinal).Order(Badger.Features.Kernel.Services.StreamKeyOrder.Instance).ToArray();
        return new ProcessRecord(key, source, episode, intent, canonical, 0, 0, 0, 0, ProcessState.Pending, 0, now,
            null, null, 0);
    }

    /// <summary>True once no further dispatch is possible.</summary>
    public bool IsTerminal => State is ProcessState.Completed or ProcessState.Aborted or ProcessState.Quarantined;

    /// <summary>Value equality; the target list compares by sequence so a stored record equals its round trip.</summary>
    public bool Equals(ProcessRecord? other) =>
        other is not null && Key == other.Key && Source == other.Source && Episode == other.Episode &&
        Intent == other.Intent && Targets.SequenceEqual(other.Targets, StringComparer.Ordinal) &&
        StageIndex == other.StageIndex && ReceiverIndex == other.ReceiverIndex && TargetIndex == other.TargetIndex &&
        AbortIndex == other.AbortIndex && State == other.State && Attempts == other.Attempts &&
        NextDueAt == other.NextDueAt && Lease == other.Lease && Note == other.Note && Version == other.Version &&
        Quarantine == other.Quarantine &&
        Facts.Count == other.Facts.Count && Facts.All(pair => other.Facts.TryGetValue(pair.Key, out var fact) &&
                                                              fact == pair.Value);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Key, Source, State, Version);
}
