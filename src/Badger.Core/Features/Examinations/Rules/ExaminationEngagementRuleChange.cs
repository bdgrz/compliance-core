using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Examinations.Rules;

/// <summary>Transient complete validation input; never persisted or retained by an Aggregate.</summary>
public abstract record ExaminationEngagementRuleChange(Uuid TenantId, ExaminationEngagementView Engagement,
    DateTimeOffset OccurredAt);
