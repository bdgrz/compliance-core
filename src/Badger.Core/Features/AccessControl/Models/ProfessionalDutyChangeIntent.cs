using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The frozen terms of one professional-duty change: the exact authored command, the signed assertion and its
///     verified scope, the predecessor fact and, for recording, the exact staff use the change needs. Every receiver
///     copies it; the signed validity interval is judged at <c>Header.AcceptedAt</c>, the declared decision instant.
/// </summary>
/// <remarks>
///     <paramref name="PreviousAssertion" /> is the native reference of the designation fact that was current at
///     admission (a locator without broker positions until the stream-backed resolver is registrable).
/// </remarks>
public sealed record ProfessionalDutyChangeIntent(DurableIntentHeader Header, Uuid DesignationId,
    ProfessionalDutyChangeKind ChangeKind, ImmutableContentRef AuthoredChange, string SignedAssertion,
    Uuid VerifiedAssertionId, ulong AuthorityRevision, ImmutableContentRef VerifiedScope,
    NativeFactReference? PreviousAssertion, SourceUseRequirement? StaffEligibility)
{
    /// <summary>Schema of the content written to the immutable store.</summary>
    public const string Schema = "professional-duty-change-intent.v1";
}
