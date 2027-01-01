using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The materialized personal decision was recorded on the engagement: the content pin is released and the
///     engagement's current personal decision pointer advances unless a later decision already holds it. It does not
///     advance the engagement revision.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.engagement-personal-decision-materialized", 1)]
public sealed record EngagementPersonalDecisionMaterialized(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
