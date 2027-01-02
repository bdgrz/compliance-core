using Badger.Features.Tenants.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Processes.Commands;

/// <summary>Records one operator's decision to resume or abort one exact quarantine of a process.</summary>
[Discriminator("bdgrz.process.quarantine.resolve", 1)]
public sealed record ResolveProcessQuarantine(Uuid ResolutionId, string ProcessKind, string Realm, Uuid RootOperationId,
    Uuid SourceId, long QuarantinedVersion, string Resolution, string Reason)
    : IRequest, ICallable, IPlatformOperatorRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => ResolutionId;
}
