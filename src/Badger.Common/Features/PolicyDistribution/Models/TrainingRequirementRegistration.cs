using Cntryl.Portia;
namespace Badger.Features.PolicyDistribution.Models;

public sealed record TrainingRequirementRegistration(Uuid RequirementId, string Identifier,
    long Version);
