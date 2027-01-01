using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditPopulations.Contracts;

/// <summary>A selected native local decision with complete authored input and actual predecessor source cut.</summary>
public interface IAuditPopulationNativeFact : IAuditPopulationStateFact, INativeOperationFact
{
    ImmutableContentRef Command { get; }
    ImmutableContentRef SourceProofs { get; }
    ImmutableContentRef? OperationResult { get; }
}
