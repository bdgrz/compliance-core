using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The irreversible authorization of a personal engagement decision, appended only after every required source
///     use was acquired. <paramref name="DecisionAt" /> is the server-frozen decision instant that every temporal
///     validity interval is judged at; the child decision materializes from this fact and nothing earlier.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.engagement-personal-decision-authorized", 1)]
public sealed record EngagementPersonalDecisionAuthorized(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    DateTimeOffset DecisionAt, ImmutableContentRef AuthorizationProofs, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
