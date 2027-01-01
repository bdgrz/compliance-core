using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Controls.Contracts;

public interface IControlFact : INativeOperationFact
{
    Uuid TenantId { get; }
    ControlAuthorityHeader Header { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef Authority { get; }
    long NativeSequence { get; }
    int ChangeCount { get; }
    ImmutableContentRef? OperationResult { get; }
}
