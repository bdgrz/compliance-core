using Cntryl.Portia;
using Badger.Features.Retention.Models;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Independent review decision for one immutable template draft snapshot.</summary>
public sealed record MethodologyTemplateReviewView(
    Uuid ReviewId,
    string Outcome,
    string Comments,
    Uuid ReviewedByMemberId,
    string ReviewedByDisplay,
    DateTimeOffset ReviewedAt);
