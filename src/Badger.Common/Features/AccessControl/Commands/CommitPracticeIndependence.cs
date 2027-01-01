using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Commands;

/// <summary>
///     Commits the permanent practice wall of one reserved subject. <see cref="Source" /> is the irreversible
///     <see cref="EngagementPracticeCommitmentsAuthorized" /> fact; no commitment is ever made while any subject
///     reservation can still fail. The commitment is permanent: it survives every later outcome.
/// </summary>
[Discriminator("bdgrz.practice-independence-commitment.commit-practice-independence", 1)]
public sealed record CommitPracticeIndependence(Uuid CommandId, NativeFactReference Source, EventStreamAddress Target,
    Uuid OperationId, long Generation, long? ExpectedRevision, ImmutableContentRef Intent,
    PracticeSubjectKind SubjectKind, Uuid SubjectId, string Practice)
    : IRequest<ReceiverOutcome>, IEngagementAcceptanceReceiver, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
