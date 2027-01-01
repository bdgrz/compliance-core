using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record NonattestServiceContent(Uuid ServiceEngagementId, string ServiceType,
    DateOnly StartedOn, DateOnly? EndedOn, IReadOnlyList<Uuid> FirmStaffMemberIds,
    bool InvolvedManagementFunctions, string SourceReference);
