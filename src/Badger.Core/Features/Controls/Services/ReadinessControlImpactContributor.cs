using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Projections;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Readiness.Readers;
namespace Badger.Features.Controls.Services;

/// <summary>
///     Reports whether the program's latest readiness assessment relied on any version of the
///     Control. Recorded assessments are immutable, so the decision never rewrites them; it makes
///     the latest result stale until readiness is reassessed. The program readiness owner is the
///     authoritative, lag-free source of the latest adopted assessment.
/// </summary>
public sealed class ReadinessControlImpactContributor(ReadinessReader readiness)
    : IControlImpactContributor
{
    public string Context => "readiness";

    public async ValueTask<Result<ControlImpactContribution>> ContributeAsync(
        ControlReadSnapshot subject, IReadOnlyList<ControlChange> changes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var records = new List<ControlAffectedRecord>();
        try
        {
            var program = await readiness.ReadProgramAsync(subject.TenantId, subject.ProgramId, ct)
                .ConfigureAwait(false);
            if (program.LatestAssessmentId is { } latest &&
                await readiness.ReadContentAsync(subject.TenantId, subject.ProgramId, latest, ct)
                    .ConfigureAwait(false) is { } assessment)
            {
                var versions = subject.ReadVersions().Select(static version => version.VersionId)
                    .ToHashSet();
                var relied = assessment.Findings.SelectMany(static finding => finding.Sources)
                    .Where(source => source.Kind == "control_version" && versions.Contains(source.Id))
                    .Select(static source => source.Id)
                    .Distinct()
                    .ToArray();
                if (relied.Length > 0)
                    records.Add(new ControlAffectedRecord(subject.TenantId, Context,
                        "readiness_assessment", latest, relied[0],
                        "The latest readiness assessment relied on this Control; reassess readiness after the decision."));
            }
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ControlImpactContribution>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The readiness content cannot be verified yet: {exception.Message}", true));
        }

        return ControlImpactRecords.Contribution(Context, records);
    }
}
