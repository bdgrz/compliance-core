using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Commands;

/// <summary>Records an auditor-supplied result against one exact delivered package version.</summary>
[Discriminator("bdgrz.examinations.record-examination-outcome", 2)]
public sealed record RecordExaminationOutcome(
    Uuid TenantId,
    Uuid ProgramId,
    Uuid ExaminationId,
    Uuid OutcomeId,
    Uuid PackageId,
    int PackageVersion,
    string OutcomeCode,
    string OutcomeSummary,
    string IssuedReportReference,
    Uuid? ReportArtifactId,
    DateOnly IssuedOn)
    : IRequest, IProgramScopedRequest, IClientManagementMutationRequest, ICallable;
