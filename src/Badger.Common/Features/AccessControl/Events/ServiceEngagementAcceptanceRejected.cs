using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     A requested acceptance was rejected before the irreversible authorization. The rejection fences the pending
///     acceptance against late delivery and releases the engagement content pin; no permanent practice commitment was
///     ever made for it.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.service-engagement-acceptance-rejected", 1)]
public sealed record ServiceEngagementAcceptanceRejected(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
