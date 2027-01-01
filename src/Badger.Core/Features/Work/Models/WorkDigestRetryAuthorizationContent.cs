using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

/// <summary>The exact authored request, original operator and server-frozen prior message/attempt authority.</summary>
public sealed record WorkDigestRetryAuthorizationContent(AuthorizeWorkDigestUnknownRetry Request,
    ActorReference Actor, ActorAttribution OriginalActor, WorkDigestDispatchStatusView Before, DateTimeOffset RetryDeadline,
    int MaximumAttempts, DateTimeOffset AcceptedAt);
