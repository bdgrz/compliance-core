using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Remediation.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>
///     Records a person's work relationship under a stable source worker ID. The worker ID is
///     unique per tenant: recording it again for another person conflicts.
/// </summary>
[Discriminator("bdgrz.workforce.work-relationship.record", 1)]
public sealed record RecordWorkRelationship(Uuid TenantId, Uuid PersonId, string SourceWorkerId,
    string WorkerType, string LifecycleStatus, DateOnly StartDate, DateOnly? EndDate = null,
    string? Department = null, Uuid? ManagerPersonId = null, Uuid? SponsorPersonId = null,
    string? EmploymentStatusReason = null, WorkforceSourceIdentity? Source = null)
    : IRequest<PortiaCreateOutcome<WorkRelationshipRegistration>>, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
