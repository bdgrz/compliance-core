using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Operations.Commands;

/// <summary>Records the review type iioperating plan intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.operations.review-type-iioperating-plan", 1)]
public sealed record ReviewTypeIIOperatingPlan(Uuid TenantId, Uuid ProgramId, Uuid PlanId, long Version, string Outcome, string Comments) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
