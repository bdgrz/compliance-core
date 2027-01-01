using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.programs.get-program-rollover", 1)]
public sealed record GetProgramRollover(Uuid TenantId, Uuid ProgramId, Uuid ProgramRolloverId)
    : IRequest<ProgramRolloverView>, IProgramReadRequest, ICallable;
