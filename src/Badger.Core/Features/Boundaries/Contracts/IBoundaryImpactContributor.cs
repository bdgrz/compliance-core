using Badger.Features.Versioning.Contracts;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Contracts;

public interface IBoundaryImpactContributor :
    IImpactContributor<BoundaryView, BoundaryChange, BoundaryImpactContribution>;
