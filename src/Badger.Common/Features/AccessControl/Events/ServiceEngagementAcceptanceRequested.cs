using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The root native acceptance of an engagement acceptance on the engagement owner. It freezes the complete
///     engagement independence intent at <paramref name="Revision" />, the engagement content revision at admission,
///     and pins that content until the acceptance is recorded or rejected. It does not advance the engagement revision
///     and grants no authority by itself.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.service-engagement-acceptance-requested", 1)]
public sealed record ServiceEngagementAcceptanceRequested(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
