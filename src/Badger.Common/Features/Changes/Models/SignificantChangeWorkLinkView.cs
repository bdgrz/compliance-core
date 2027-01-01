using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Changes.Models;

/// <summary>A created review-work identity linked to one assessed change version.</summary>
public sealed record SignificantChangeWorkLinkView(
    int ContentVersion,
    Uuid WorkId,
    Uuid LinkedByMemberId,
    string LinkedByDisplay,
    DateTimeOffset LinkedAt);
