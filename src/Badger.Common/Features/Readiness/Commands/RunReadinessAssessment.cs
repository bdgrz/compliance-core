using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Runs the manual readiness rules for a program as of a time (now by default). <paramref name="AssessmentId" /> is
///     the logical operation identity and the assessment identity. The run is admitted on the program readiness owner at
///     <paramref name="ExpectedProgramRevision" />, freezes its complete inputs and as-of time once, and is acknowledged
///     with 202; the assessment is then computed from the frozen inputs on its own owner and adopted as the latest. It
///     is HTTP-only and never an audit opinion.
/// </summary>
[Discriminator("bdgrz.readiness.assessment.run", 2)]
public sealed record RunReadinessAssessment(Uuid AssessmentId, Uuid TenantId, Uuid ProgramId,
    long ExpectedProgramRevision, DateTimeOffset? AsOf = null)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => AssessmentId;
}
