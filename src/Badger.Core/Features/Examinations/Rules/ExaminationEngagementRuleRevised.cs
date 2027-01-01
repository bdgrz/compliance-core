using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.NamedRecords.Processes;
namespace Badger.Features.Examinations.Rules;

/// <summary>One complete transient rules change, outside native command authority.</summary>
public sealed record ExaminationEngagementRuleRevised(Uuid TenantId, ExaminationEngagementView Engagement,
    DateTimeOffset OccurredAt) : ExaminationEngagementRuleChange(TenantId, Engagement, OccurredAt);
