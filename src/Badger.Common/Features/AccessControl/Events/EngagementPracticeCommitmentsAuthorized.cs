using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The irreversible authorization of an acceptance or positive staff assignment, appended only when every
///     temporary reservation and every source use is held by its exact grant. <paramref name="DecisionAt" /> is the
///     server-frozen instant every temporal validity interval is judged at. Only after this fact are permanent practice
///     walls committed; before it, every temporary grant can still be fenced and settled.
/// </summary>
[Discriminator("bdgrz.service-engagement-independence.engagement-practice-commitments-authorized", 1)]
public sealed record EngagementPracticeCommitmentsAuthorized(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    DateTimeOffset DecisionAt, ImmutableContentRef AuthorizationProofs, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
