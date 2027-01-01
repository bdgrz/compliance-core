using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Snapshots.Contracts;

public interface ISnapshotProgramResourceRequest : IProgramResourceRequest
{
    Cntryl.Portia.Uuid SnapshotId { get; }
    Cntryl.Portia.Uuid IProgramResourceRequest.ResourceId => SnapshotId;
    ProgramResourceKind IProgramResourceRequest.ResourceKind => ProgramResourceKind.Snapshot;
}

public interface ISnapshotProgramReadRequest : ISnapshotProgramResourceRequest,
    IProgramReadResourceRequest;
