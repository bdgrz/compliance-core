using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Readers;

/// <summary>Reads exact, effective subservice responsibilities captured for a Type I baseline.</summary>
public interface IProviderCsocBaselineReader
{
    ValueTask<Result<IReadOnlySet<Uuid>>> ReadEffectiveProviderCsocsAsync(
        ExaminationEngagementView engagement, TypeIBaselineSourceReadContext context,
        CancellationToken ct);
}
