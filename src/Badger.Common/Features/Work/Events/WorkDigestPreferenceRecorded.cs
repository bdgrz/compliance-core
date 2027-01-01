using Cntryl.Portia;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Events;

/// <summary>A member's authored preference receipt, including an accepted no-change decision.</summary>
[Discriminator("bdgrz.work.digest_preference.recorded", 1)]
public sealed record WorkDigestPreferenceRecorded(Uuid TenantId, Uuid MemberId,
    bool EmailDigestEnabled, string? AuthoredTimeZoneId, bool NoChange,
    WorkDigestPreferenceView Preference, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
