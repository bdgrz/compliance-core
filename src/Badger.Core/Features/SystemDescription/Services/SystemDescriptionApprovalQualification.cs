using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Services;

/// <summary>Fails closed rather than substituting a mutable source read for the required held approval permits.</summary>
public static class SystemDescriptionApprovalQualification
{
    public static Result Check(SystemDescriptionReadSnapshot snapshot) => snapshot.CurrentVersion is { } version && (version.Content.Sources.Count == 0 || snapshot.Owner.SourceSnapshotContent is not null)
        ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            "Approval of unqualified source history requires an exact verified immutable snapshot proof or the selected live-source authorization and settlement protocol, which is not implemented."));
}
