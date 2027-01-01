using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>A use receiver of the engagement personal decision process; it names the engagement that owns the decision.</summary>
public interface IEngagementPersonalDecisionUse
{
    /// <summary>The engagement that admitted the personal decision.</summary>
    Uuid EngagementId { get; }
}
