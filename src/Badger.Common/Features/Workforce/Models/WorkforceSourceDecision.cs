using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>A reconciliation decision bound to one checked canonical revision.</summary>
public sealed record WorkforceSourceDecision(string Outcome, string Note, long TargetRevision,
    ActorReference Actor, DateTimeOffset DecidedAt);
