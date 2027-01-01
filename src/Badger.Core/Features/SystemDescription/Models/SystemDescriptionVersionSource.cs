using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Models;

/// <summary>Exact verified narrative version and authoritative native production/approval proofs.</summary>
public sealed record SystemDescriptionVersionSource(SystemDescriptionVersionView Version, ImmutableContentRef Content,
    NativeFactReference Source, NativeFactReference? ApprovalSource, SystemDescriptionApprovalView? Approval,
    long NativeSequence, ulong PhysicalPosition);
