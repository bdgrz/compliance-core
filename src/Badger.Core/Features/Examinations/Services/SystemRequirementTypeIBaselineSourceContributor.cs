using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Examinations.Readers;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Services;

/// <summary>Captures effective, separately approved system requirements for a Type I baseline.</summary>
public sealed class SystemRequirementTypeIBaselineSourceContributor(
    CommitmentTypeIBaselineSourceReader reader) : ITypeIBaselineSourceContributor
{
    static readonly IReadOnlySet<string> Kinds = new HashSet<string>(StringComparer.Ordinal)
    {
        "system_requirement",
    };

    public string Family => "system_requirements";

    public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, CancellationToken ct) =>
        reader.ReadAsync(Family, Kinds, engagement, ct);

    public ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, TypeIBaselineSourceReadContext context,
        CancellationToken ct) => reader.ReadAsync(Family, Kinds, engagement, context, ct);
}
