using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Queries;

/// <summary>Lists the acting member's operating responsibilities and due or upcoming work.</summary>
[Discriminator("bdgrz.control.work.mine", 1)]
public sealed record ListMyControlWork(Uuid TenantId, Uuid ProgramId, int? HorizonDays = null)
    : IReadOnlyRequest, IRequest<MyControlWorkView>, IProgramReadRequest, ICallable;
