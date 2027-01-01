using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Controls.Services;

/// <summary>Pure comparison of an already resolved immutable waiver proof with one exact local decision.</summary>
static class ControlWaiverProof
{
    public static bool Allows(SeparationOfDutiesWaiverProof proof, Uuid tenant,
        SeparationOfDutiesWaiverScope scope, Uuid actor, DateTimeOffset at) =>
        proof.TenantId == tenant && proof.WaiverId != Uuid.Empty && proof.SubjectId == actor && proof.ActorId == actor &&
        proof.Action == scope.Action && proof.TargetType == scope.RecordType && proof.TargetId == scope.RecordId &&
        proof.TargetVersionId == scope.VersionId && proof.TargetRevision == scope.Revision &&
        proof.ApprovalFact.Source == new EventStreamAddress(tenant.ToString(), "separation-of-duties-waivers", proof.WaiverId.ToString()) &&
        at >= proof.ValidFrom && at < proof.ValidUntil;
}
