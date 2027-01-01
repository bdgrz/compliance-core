using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records management wording and signer candidates against exact frozen examination inputs.</summary>
[Discriminator("bdgrz.examinations.record-management-assertion", 2)]
public sealed record RecordManagementAssertion(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid ExaminationId,
    Uuid AssertionId,
    ManagementAssertionContent Content)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
