using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Controls.Models;

/// <summary>One local independence constraint retained only for the current pending scope.</summary>
public sealed record ControlDecisionConstraint(Uuid MemberId, ResponsibilityType Type, DateTimeOffset At, Uuid? WaiverId);
