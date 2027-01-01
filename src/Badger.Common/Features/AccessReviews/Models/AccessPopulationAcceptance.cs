using Cntryl.Portia;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The immutable snapshot an accepted population was frozen as, and its effective-access calculation.</summary>
public sealed record AccessPopulationAcceptance(Uuid PopulationId, Uuid SnapshotId,
    string ContentSha256, Uuid CalculationId);
