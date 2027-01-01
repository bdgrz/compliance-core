using Cntryl.Portia;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Changes.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.changes.get-significant-change", 2)]
public sealed record GetSignificantChange(Uuid TenantId, Uuid ProgramId, Uuid ChangeId)
    : IReadOnlyRequest, IRequest<SignificantChangeView>, IProgramReadRequest, ICallable;
