using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>
///     The one publication fact of a batch: every target is published together. <paramref name="EffectsManifest" />
///     lists the native proof of every frozen row; <paramref name="FrozenRows" /> is the complete frozen row list.
///     <paramref name="SourceGeneration" /> is the source revision the plan was frozen against.
/// </summary>
[Discriminator("bdgrz.application_import.committed", 2)]
public sealed record ApplicationImportCommitted(Uuid TenantId, string SourceKey,
    string SourceNamespace, Uuid BatchId, long Revision, string PlanSha256,
    ImmutableContentRef EffectsManifest, DateTimeOffset CommittedAt, OperationProvenance Operation,
    ImmutableContentRef FrozenRows, long SourceGeneration, ImmutableContentRef Intent,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
