using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>Manually records one immutable source revision, explicitly correlated to a governed record.</summary>
[Discriminator("bdgrz.workforce.source.record", 1)]
public sealed record RecordWorkforceSourceObservation(Uuid TenantId, WorkforceSourceIdentity Source,
    string TargetKind, Uuid TargetId, long ExpectedTargetRevision, WorkforceSourceFacts Facts,
    DateTimeOffset ObservedAt) : IRequest<PortiaCreateOutcome<WorkforceSourceRegistration>>, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
