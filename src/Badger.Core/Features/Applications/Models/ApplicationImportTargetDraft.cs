using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>A canonical target group before its content is frozen: rows in original order and the candidate they produce.</summary>
sealed record ApplicationImportTargetDraft(Uuid ApplicationId, ulong InitialRevision,
    IReadOnlyList<ApplicationImportPlannedRow> Rows, IReadOnlyList<long> ResultingRevisions,
    ApplicationImportCandidateContent Candidate, IReadOnlyList<ApplicationImportRetirementProof> RetirementProofs);
