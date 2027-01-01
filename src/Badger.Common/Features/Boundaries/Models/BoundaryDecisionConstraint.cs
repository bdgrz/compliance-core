using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryDecisionConstraint(Uuid MemberId, ResponsibilityType Type, DateTimeOffset At, Uuid? WaiverId);
