using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Applications.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>Binds batch preparation to its complete captured native payload/identity and physical cut.</summary>
sealed record ApplicationImportBatchPreparedCut(EventStreamAddress Stream, ulong Version, ulong Position, string Digest)
{
    public static ApplicationImportBatchPreparedCut Capture(ApplicationImportBatch batch) =>
        new(batch.Stream, batch.Version, batch.CommittedStreamPosition, batch.NativeCut.Digest);
    public bool Matches(ApplicationImportBatch batch) => this == Capture(batch);
    public static Result Changed() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The import batch changed while its exact source-derived content was prepared.", true));
}
