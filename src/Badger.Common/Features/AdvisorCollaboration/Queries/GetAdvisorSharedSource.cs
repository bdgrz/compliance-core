using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Queries;

/// <summary>Reads one source only when it is present in the requested open advisor handoff.</summary>
[Discriminator("bdgrz.advisor-collaboration.get-shared-source", 1)]
public sealed record GetAdvisorSharedSource(Uuid TenantId, Uuid ProgramId, Uuid HandoffId,
    string SourceFamily, Uuid RecordId, Uuid? EntryId = null)
    : IReadOnlyRequest, IRequest<AdvisorSharedSourceView>, IProgramReadRequest, ICallable;
