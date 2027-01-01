using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
namespace Badger.Features.AdvisorCollaboration.Commands;

/// <summary>Closes the client-owned work raised from advisor feedback at the expected thread revision.</summary>
[Discriminator("bdgrz.advisor-collaboration.resolve-advisor-feedback", 2)]
public sealed record ResolveAdvisorFeedback(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid HandoffId,
    Uuid FeedbackId, long ExpectedRevision)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
