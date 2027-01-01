using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.PolicyDistribution.Models;
namespace Badger.Features.Examinations.Models;

sealed record TrainingRequirementSourceContent(Uuid TenantId, Uuid ProgramId,
    Uuid RequirementId, string Identifier, long Version, TrainingRequirementContent Content,
    string ContentSha256, string Cadence, ActorReference ChangedBy, DateTimeOffset ChangedAt);
