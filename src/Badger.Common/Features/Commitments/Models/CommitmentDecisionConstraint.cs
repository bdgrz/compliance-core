using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentDecisionConstraint(Uuid MemberId, ResponsibilityType Type, DateTimeOffset At, Uuid? WaiverId);
