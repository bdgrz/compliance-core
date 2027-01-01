using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Reports the governed applications and system instances named by the current approved
///     version and the pending successor. Applicability is owned by the Control record itself, so
///     the aggregate stream is the authoritative, lag-free source.
/// </summary>
public sealed class ApplicabilityControlImpactContributor : IControlImpactContributor
{
    public string Context => "applicability";

    public ValueTask<Result<ControlImpactContribution>> ContributeAsync(ControlReadSnapshot subject,
        IReadOnlyList<ControlChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var current = Governed(subject.ApprovedVersion?.Content);
        var proposed = subject.HasOpenDraft ? Governed(subject.CurrentContent) : null;
        var records = new Dictionary<Uuid, ControlAffectedRecord>();
        foreach (var reference in current)
        {
            var reason = proposed is null
                ? "Retirement ends this Control's future applicability to the record."
                : proposed.Any(item => item.GovernedRecordId == reference.GovernedRecordId)
                    ? "The successor keeps applicability to the record."
                    : "The successor removes applicability to the record.";
            records.TryAdd(reference.GovernedRecordId!.Value, Record(subject, reference, reason,
                subject.ApprovedVersion?.VersionId));
        }
        foreach (var reference in proposed ?? [])
            records.TryAdd(reference.GovernedRecordId!.Value, Record(subject, reference,
                "The successor adds applicability to the record.", subject.DraftVersionId));
        return ValueTask.FromResult(Result<ControlImpactContribution>.Success(
            new ControlImpactContribution(Context, "complete", "authoritative_source",
                [.. records.Values], true)));
    }

    ControlAffectedRecord Record(ControlReadSnapshot subject, ControlApplicabilityReference reference,
        string reason, Uuid? versionId) => new(subject.TenantId, Context,
        reference.SubjectType, reference.GovernedRecordId!.Value, versionId, reason);

    static ControlApplicabilityReference[] Governed(ControlDraftContent? content) =>
        [.. (content?.Applicability ?? []).Where(static reference =>
            reference is { Unresolved: false, GovernedRecordId: { } id } && id != Uuid.Empty)];
}
