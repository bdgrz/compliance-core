using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Boundaries.Contracts;

public interface IBoundaryProgramResourceRequest : IProgramResourceRequest
{
    Cntryl.Portia.Uuid BoundaryId { get; }
    Cntryl.Portia.Uuid IProgramResourceRequest.ResourceId => BoundaryId;
    ProgramResourceKind IProgramResourceRequest.ResourceKind => ProgramResourceKind.Boundary;
}

public interface IBoundaryProgramReadRequest : IBoundaryProgramResourceRequest, IProgramReadResourceRequest;
