using Cntryl.Portia;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryRegistration(Uuid BoundaryId, Uuid DraftVersionId);
