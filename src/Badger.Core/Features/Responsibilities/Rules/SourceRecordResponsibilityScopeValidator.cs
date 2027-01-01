using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Rules;

/// <summary>Routes responsibility scope validation to the feature that owns the record type.</summary>
sealed class SourceRecordResponsibilityScopeValidator(
    BoundaryResponsibilityScopeValidator boundaries,
    ControlResponsibilityScopeValidator controls,
    CommitmentResponsibilityScopeValidator commitments) : IResponsibilityScopeValidator
{
    public ValueTask<Result> ValidateAsync(Uuid tenantId, ResponsibilityScope scope,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return scope.RecordType switch
        {
            SeparationOfDutiesRecordTypes.Boundary => boundaries.ValidateAsync(tenantId, scope, ct),
            SeparationOfDutiesRecordTypes.Control => controls.ValidateAsync(tenantId, scope, ct),
            SeparationOfDutiesRecordTypes.Commitment => commitments.ValidateAsync(tenantId, scope, ct),
            _ => ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "The responsibility record type is not supported."))),
        };
    }
}
