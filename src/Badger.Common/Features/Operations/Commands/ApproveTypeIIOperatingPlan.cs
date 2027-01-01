using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>Records the approve type iioperating plan intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.operations.approve-type-iioperating-plan", 1)]
public sealed record ApproveTypeIIOperatingPlan(Uuid TenantId, Uuid ProgramId, Uuid PlanId, long Version, string Rationale) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
