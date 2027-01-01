using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Providers.Events;

/// <summary>The name claim is held by the provider record and change generation named by this fact.</summary>
[Discriminator("bdgrz.provider-name-claim.provider-name-claimed", 1)]
public sealed record ProviderNameClaimed(EventStreamAddress Owner, long Revision, long Generation, ImmutableContentRef Intent,
    ImmutableContentRef? SourceProofs, OperationProvenance Operation, ImmutableContentRef? FirstResponse,
    ImmutableContentRef? OperationResult) : DomainEvent, INamedRecordFact;
