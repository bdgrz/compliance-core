using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>One gap frozen into a Type I entry decision with its plan at decision time.</summary>
public sealed record TypeIEntryUnresolvedItemView(Uuid GapId, string Kind, string Subject,
    string RuleId, string Explanation, Uuid? OwnerMemberId, DateOnly? TargetDate,
    bool Acknowledged);
