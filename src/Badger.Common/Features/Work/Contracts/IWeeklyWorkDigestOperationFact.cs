using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Work.Contracts;

/// <summary>One identified receiver admission; NoChange receipts never authorize another delivery effect.</summary>
public interface IWeeklyWorkDigestOperationFact : INativeOperationFact
{
    long Revision { get; }
    ActorAttribution OriginalActor { get; }
    bool NoChange { get; }
    ImmutableContentRef Change { get; }
    ImmutableContentRef ResponseContent { get; }
    ImmutableContentRef? OperationResult { get; }
}
