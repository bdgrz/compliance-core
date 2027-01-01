using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Models;

/// <summary>One complete immutable business snapshot; no lifetime history is embedded.</summary>
public sealed record ExaminationEngagementState(ExaminationEngagementView Engagement, TypeIBaselineView? Baseline)
{
    public const string Schema = "examination-engagement-state.v1";
}
