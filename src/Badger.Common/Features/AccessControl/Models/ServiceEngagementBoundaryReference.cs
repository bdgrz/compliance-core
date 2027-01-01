using Cntryl.Portia;
namespace Badger.Features.AccessControl.Models;

public sealed record ServiceEngagementBoundaryReference(Uuid BoundaryId, Uuid VersionId, long Revision);
