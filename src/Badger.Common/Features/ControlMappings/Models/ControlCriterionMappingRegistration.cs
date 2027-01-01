using Cntryl.Portia;
namespace Badger.Features.ControlMappings.Models;

public sealed record ControlCriterionMappingRegistration(Uuid MappingId, long Revision,
    int VersionNumber);
