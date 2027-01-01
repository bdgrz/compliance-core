using Cntryl.Portia;
namespace Badger.Features.ControlMappings.Models;

public sealed record CriterionApplicabilityRegistration(Uuid DecisionId, long Revision,
    int VersionNumber);
