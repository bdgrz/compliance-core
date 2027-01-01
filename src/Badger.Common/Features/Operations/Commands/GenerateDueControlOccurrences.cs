using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>Records the generate due control occurrences intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.operations.generate-due-control-occurrences", 1)]
public sealed record GenerateDueControlOccurrences(Uuid TenantId, Uuid ProgramId, Uuid PeriodId, DateOnly ThroughDate, string GenerationKey) : IRequest<UnitResult>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
