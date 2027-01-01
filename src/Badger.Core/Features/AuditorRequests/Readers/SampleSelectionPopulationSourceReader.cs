using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPopulations.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Readers;

/// <summary>Resolves a sample against one immutable, eligible population version.</summary>
static class SampleSelectionPopulationSourceReader
{
    public static async ValueTask<Result<AuditPopulationVersionView>> LoadAsync(
        AuditPopulationReader populations, Uuid tenantId, Uuid programId, Uuid examinationId,
        Uuid populationId, int populationVersion, IReadOnlyList<Uuid> selectedRowIds,
        CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty || examinationId == Uuid.Empty ||
            populationId == Uuid.Empty || populationVersion <= 0)
            return Invalid("A sample selection must identify its examination and frozen population version.");

        var population = await populations.ReadAsync(tenantId, programId, populationId, ct).ConfigureAwait(false);
        if (population.View is not { } current || current.TenantId != tenantId ||
            current.ProgramId != programId || current.AuditPopulationId != populationId)
            return Result<AuditPopulationVersionView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The audit population was not found in this program."));
        if (current.ExaminationId != examinationId)
            return Result<AuditPopulationVersionView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The audit population was not found for this examination."));

        var version = current.Versions.FirstOrDefault(item => item.Version == populationVersion);
        if (version is null)
            return Result<AuditPopulationVersionView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The frozen audit population version was not found."));
        if (!version.SampleEligible)
            return Result<AuditPopulationVersionView>.Failure(new RequestError(
                RequestErrorKind.Conflict, "The selected population version is not eligible for sampling."));
        if (selectedRowIds is null || selectedRowIds.Count is 0 or > 500)
            return Invalid("A sample selection requires between one and 500 population rows.");

        var includedRows = version.Rows.Where(static row => row.Classification == "included")
            .Select(static row => row.RowId).ToHashSet();
        if (selectedRowIds.Any(rowId => rowId == Uuid.Empty || !includedRows.Contains(rowId)))
            return Invalid("Every selected row must be included in the exact frozen population version.");

        return Result<AuditPopulationVersionView>.Success(version);
    }

    static Result<AuditPopulationVersionView> Invalid(string message) =>
        Result<AuditPopulationVersionView>.Failure(new RequestError(RequestErrorKind.Validation, message));
}
