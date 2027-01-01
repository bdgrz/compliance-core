using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>One item a launch froze: its stable id and the reference to its frozen creation intent.</summary>
public sealed record AccessReviewItemSelection(Uuid ItemId, ImmutableContentRef Intent);
