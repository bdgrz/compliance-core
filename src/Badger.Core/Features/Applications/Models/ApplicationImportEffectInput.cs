using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Applications.Models;

/// <summary>One provisional row effect a target group appends: its provenance, frozen row and resulting revision.</summary>
public sealed record ApplicationImportEffectInput(OperationProvenance Operation, ApplicationImportPlannedRow Row,
    long ResultingRevision);
