using Cntryl.Portia;
using Badger.Features.ControlMappings.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.ControlMappings.Contracts;

/// <summary>A native line transition with complete immutable authored/current content.</summary>
public interface IMappingLineFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid ProgramId { get; }
    long Revision { get; }
    int VersionNumber { get; }
    ImmutableContentRef Content { get; }
    MappingLineHeader Header { get; }
    ImmutableContentRef? OperationResult { get; }
}
