using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NativeOperations.Models;

/// <summary>Closed outcome of a per-first-owner native acceptance.</summary>
public abstract record AcceptedAppendResult
{
    private protected AcceptedAppendResult()
    {
    }

    /// <summary>Conflict error returned for a logical id bound to different intent.</summary>
    public static RequestError ConflictError { get; } = new(RequestErrorKind.Conflict,
        "This operation identity already has different accepted intent.", false);

    /// <summary>The batch committed; the next position is the exclusive append frontier of the first owner.</summary>
    public sealed record Committed(NativeFactReference FirstFact, ulong NextPhysicalPositionExclusive,
        ImmutableContentRef FirstResponse, FirstResponseDescriptor Response) : AcceptedAppendResult;

    /// <summary>The binding was already accepted with equal fields; nothing was appended.</summary>
    public sealed record Replayed(NativeFactReference FirstFact, ImmutableContentRef FirstResponse,
        FirstResponseDescriptor Response) : AcceptedAppendResult;

    /// <summary>The logical id is bound to different intent on this owner; nothing was appended.</summary>
    public sealed record Conflict : AcceptedAppendResult
    {
        /// <summary>The single conflict instance.</summary>
        public static Conflict Instance { get; } = new();
    }
}
