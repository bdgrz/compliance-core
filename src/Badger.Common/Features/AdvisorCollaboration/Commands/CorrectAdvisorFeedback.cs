using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Commands;

/// <summary>
///     Appends an attributed correction to feedback on its own thread; the original contribution is preserved.
///     <paramref name="CorrectionId" /> is the logical operation identity and <paramref name="ExpectedRevision" /> is
///     the revision of the feedback thread.
/// </summary>
[Discriminator("bdgrz.advisor-collaboration.correct-advisor-feedback", 2)]
public sealed record CorrectAdvisorFeedback(Uuid TenantId, Uuid ProgramId, Uuid HandoffId,
    Uuid FeedbackId, Uuid CorrectionId, string CorrectedBody, string CorrectionReason, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CorrectionId;
}
