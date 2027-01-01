using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Queries;

/// <summary>Reads one visible work item with its attributed assignment and escalation history.</summary>
[Discriminator("bdgrz.work.get", 1)]
public sealed record GetWorkItem(Uuid TenantId, Uuid ProgramId, Uuid WorkItemId)
    : IReadOnlyRequest, IRequest<WorkItemDetailView>, IProgramReadRequest, ICallable;
