using System.Text.Json.Serialization;
using Badger.Features.Exports.Commands;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>The kind of personal engagement decision; it selects the required source uses and the child owner.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EngagementPersonalDecisionKind>))]
public enum EngagementPersonalDecisionKind
{
    /// <summary>The owning client's personal management acknowledgement.</summary>
    [JsonStringEnumMemberName("management_acknowledgement")]
    ManagementAcknowledgement,

    /// <summary>The designated partner's personal independence evaluation.</summary>
    [JsonStringEnumMemberName("partner_evaluation")]
    PartnerEvaluation,
}
