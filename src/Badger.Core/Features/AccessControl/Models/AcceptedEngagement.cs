using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     One accepted engagement as authority reads it: its current view, its current accepted snapshot and the staff
///     members a directory receipt denies. Whether it still grants professional access is decided against the
///     current service history, rules and directory by <see cref="EngagementProfessionalAccess" />.
/// </summary>
public sealed record AcceptedEngagement(ServiceEngagementView Engagement, ServiceEngagementAcceptanceView Acceptance,
    IReadOnlyList<(Uuid StaffMemberId, Uuid UserId)> DeniedByReceipt);
