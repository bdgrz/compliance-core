using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Tests.Testing;

/// <summary>Explicit proof fixture for pure exact-scope policy tests; real resolver/handler tests verify stored approval sources.</summary>
static class ControlTestWaivers
{
    public static SeparationOfDutiesWaiverProof Proof(SeparationOfDutiesWaiver waiver)
    {
        var scope = waiver.Scope!;
        return new SeparationOfDutiesWaiverProof(waiver.TenantId, waiver.Id, waiver.BeneficiaryMemberId,
            waiver.BeneficiaryMemberId, scope.Action, scope.RecordType, scope.RecordId, scope.VersionId, scope.Revision,
            new SourceFactLocator(waiver.Stream, Uuid.CreateVersion4(), 1, 1, 1, 2, new string('a', 64)),
            waiver.ApprovedAt!.Value, waiver.ExpiresAt);
    }
}
