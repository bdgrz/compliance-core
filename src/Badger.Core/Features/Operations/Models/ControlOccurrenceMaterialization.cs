using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Models;

/// <summary>A materialization that precedes a proof on an occurrence that is not materialized yet.</summary>
public sealed record ControlOccurrenceMaterialization(OperationProvenance Operation, ControlOccurrenceTerms Terms,
    ImmutableContentRef CreationIntent);
