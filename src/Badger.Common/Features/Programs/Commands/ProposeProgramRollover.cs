using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Commands;

/// <summary>Proposes a reviewed carry-forward plan from an exact completed Type II period.</summary>
[Discriminator("bdgrz.programs.propose-program-rollover", 2)]
public sealed record ProposeProgramRollover(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid RolloverId,
    ProgramRolloverContent Content)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
