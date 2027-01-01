using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Events;

/// <summary>
///     The source admits exactly one batch. <paramref name="Revision" /> is the source's logical revision after this
///     fact; the plan was frozen against the revision before it.
/// </summary>
[Discriminator("bdgrz.application_import_source.admission_recorded", 1)]
public sealed record ApplicationImportSourceAdmissionRecorded(EventStreamAddress Owner, long Revision, long Generation,
    ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult, Uuid BatchId, string SourceKey,
    string SourceNamespace) : DomainEvent, INativeOperationFact;
