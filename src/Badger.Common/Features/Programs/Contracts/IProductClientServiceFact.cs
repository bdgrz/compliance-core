using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Programs.Contracts;

public interface IProductClientServiceFact : INativeOperationFact
{
    Uuid TenantId { get; }
    Uuid ServiceId { get; }
    Uuid ProgramId { get; }
    long Revision { get; }
    ImmutableContentRef Content { get; }
    ImmutableContentRef? OperationResult { get; }
    DateTimeOffset ChangedAt { get; }
    ulong NativeSequence { get; }
}
