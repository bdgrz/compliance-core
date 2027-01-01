using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Commands;

/// <summary>
///     Records attributed advisor feedback on a gap of the latest assessment; HTTP-only.
///     <paramref name="ExpectedRevision" /> is the revision of the gap plan, which an annotation never advances.
/// </summary>
[Discriminator("bdgrz.readiness.gap.annotate", 2)]
public sealed record AnnotateReadinessGap(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid AssessmentId,
    Uuid GapId, long ExpectedRevision, string Body)
    : IRequest<ReadinessAnnotationView>, IProgramScopedRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
