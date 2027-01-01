using Cntryl.Portia;
namespace Badger.Features.Controls.Models;

public sealed record ControlRetirementRegistration(Uuid ControlId, Uuid RetirementId,
    Uuid VersionId, long Revision);
