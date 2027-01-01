using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Evidence.Commands;

/// <summary>Withdraws a mistaken support assertion without changing its original content.</summary>
[Discriminator("bdgrz.evidence.support.withdraw", 1)]
public sealed record WithdrawEvidenceSupport(Uuid CommandId, Uuid TenantId, Uuid ProgramId,
    Uuid SupportId, long ExpectedRevision, string Reason)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
