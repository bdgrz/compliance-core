using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records the approve management assertion intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.examinations.approve-management-assertion", 1)]
public sealed record ApproveManagementAssertion(Uuid TenantId, Uuid ProgramId, Uuid AssertionId, long Version, string Outcome, string Rationale) : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
