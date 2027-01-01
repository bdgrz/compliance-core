using Cntryl.Portia;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.AuditPopulations.Contracts;

/// <summary>One complete immutable local decision selected by a bounded native header.</summary>
public interface IAuditPopulationStateFact
{
    Uuid TenantId { get; }
    Uuid ProgramId { get; }
    Uuid SubjectId { get; }
    AuditPopulationHeader Header { get; }
    ImmutableContentRef CurrentContent { get; }
}
