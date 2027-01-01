using Cntryl.Portia;
namespace Badger.Features.FirmServices.Models;

/// <summary>The current corrected facts of one advisory service.</summary>
public sealed record NonattestServiceTerms(string ServiceKind, DateOnly StartedOn, DateOnly? EndedOn,
    Uuid? EngagementId = null);
