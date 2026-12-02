using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Features.AuditPopulations.Rules;

// Property names and order are the retained anonymous-object digest contract.
sealed record PopulationDigestProjection(
    Uuid AuditPopulationDefinitionId,
    AuditPopulationDefinitionVersionView Definition,
    Uuid CloseSnapshotId,
    string ContentSha256,
    IReadOnlyList<AuditPopulationSourceSnapshotView> SourceSnapshots,
    IReadOnlyList<AuditPopulationRowView> Rows,
    AuditPopulationReconciliationView Reconciliation);
