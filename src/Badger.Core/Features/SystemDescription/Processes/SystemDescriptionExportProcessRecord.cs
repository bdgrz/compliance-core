using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Processes;

/// <summary>One technical export authority; attempts and output never become description business facts.</summary>
public sealed record SystemDescriptionExportProcessRecord(Uuid TenantId, Uuid ProgramId, Uuid DescriptionId, Uuid ProcessId,
    AcceptedOperationBinding Binding, ImmutableContentRef Intent, string State, int Attempts, long Revision,
    ImmutableContentRef? Output, ImmutableContentRef? OperationResult, string? FailureCode);
