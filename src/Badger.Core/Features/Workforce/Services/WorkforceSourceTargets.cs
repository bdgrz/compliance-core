using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Aggregates;
namespace Badger.Features.Workforce.Services;

/// <summary>Loads caught-up canonical facts for comparison without disclosing them.</summary>
public sealed class WorkforceSourceTargets(PersonReadConsistency people,
    WorkRelationshipReadConsistency relationships, ServiceIdentityReadConsistency identities)
{
    public async ValueTask<Result<WorkforceSourceTarget>> GetAsync(Uuid tenantId, string targetKind,
        Uuid targetId, CancellationToken ct)
    {
        switch (targetKind)
        {
            case "person":
                var person = await people.GetAsync(tenantId, targetId, null, ct).ConfigureAwait(false);
                return person.IsSuccess
                    ? Result<WorkforceSourceTarget>.Success(new WorkforceSourceTarget(person.Value.Revision,
                        new WorkforceSourceFacts(Person: new WorkforcePersonSourceFacts(person.Value.DisplayName, person.Value.WorkEmail))))
                    : Result<WorkforceSourceTarget>.Failure(person.Error);
            case "work_relationship":
                var job = await relationships.GetAsync(tenantId, targetId, null, ct).ConfigureAwait(false);
                return job.IsSuccess
                    ? Result<WorkforceSourceTarget>.Success(new WorkforceSourceTarget(job.Value.Revision,
                        new WorkforceSourceFacts(WorkRelationship: new WorkRelationshipTerms(job.Value.WorkerType,
                            job.Value.LifecycleStatus, job.Value.StartDate, job.Value.EndDate, job.Value.Department,
                            job.Value.ManagerPersonId, job.Value.SponsorPersonId, job.Value.EmploymentStatusReason))))
                    : Result<WorkforceSourceTarget>.Failure(job.Error);
            case "service_identity":
                var identity = await identities.GetAsync(tenantId, targetId, null, ct).ConfigureAwait(false);
                return identity.IsSuccess
                    ? Result<WorkforceSourceTarget>.Success(new WorkforceSourceTarget(identity.Value.Revision,
                        new WorkforceSourceFacts(ServiceIdentity: new WorkforceServiceSourceFacts(identity.Value.DisplayName,
                            identity.Value.IdentityKind, identity.Value.Environment, identity.Value.LifecycleStatus, identity.Value.ExpiresOn))))
                    : Result<WorkforceSourceTarget>.Failure(identity.Error);
            default:
                return Result<WorkforceSourceTarget>.Failure(new RequestError(RequestErrorKind.Validation,
                    "The target kind must be person, work_relationship, or service_identity."));
        }
    }
}
