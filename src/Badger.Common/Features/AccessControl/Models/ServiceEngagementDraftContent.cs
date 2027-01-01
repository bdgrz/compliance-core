using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record ServiceEngagementDraftContent(string Practice, string Scope,
    DateOnly PeriodStart, DateOnly? PeriodEnd, Uuid EngagementLeadStaffMemberId,
    ServiceEngagementBoundaryReference? ExaminationBoundary = null);
