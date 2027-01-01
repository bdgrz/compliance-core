using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Models;

/// <summary>Mutable Type I engagement setup terms, before its baseline is frozen.</summary>
public sealed record ExaminationEngagementContent(
    string EngagementType,
    string AuditFirm,
    DateOnly PeriodStart,
    DateOnly? PeriodEnd,
    IReadOnlyList<string> TrustServicesCategories,
    Uuid BoundaryId,
    IReadOnlyList<Uuid> ManagementContactMemberIds);
