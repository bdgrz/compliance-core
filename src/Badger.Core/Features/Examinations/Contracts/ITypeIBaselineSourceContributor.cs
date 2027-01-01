using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Contracts;

/// <summary>Contributes one authoritative source family to a Type I baseline preview.</summary>
public interface ITypeIBaselineSourceContributor
{
    string Family { get; }

    ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, CancellationToken ct);

    ValueTask<Result<TypeIBaselineSourceContribution>> ReadAsync(
        ExaminationEngagementView engagement, TypeIBaselineSourceReadContext context,
        CancellationToken ct) => ReadAsync(engagement, ct);
}
