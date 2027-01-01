using Badger.Features.AccessControl.Models;
namespace Badger.Features.Policies.Models;

public sealed record PolicyRetirementProposalView(long Version, DateOnly EffectiveUntil,
    string Rationale, ActorReference ProposedBy, DateTimeOffset ProposedAt);
