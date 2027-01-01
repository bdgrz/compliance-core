using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Work.Models;

/// <summary>Exact physical/native immutable cut of the read-only program-wide ledger, never a timestamp estimate.</summary>
public sealed record WorkAssignmentLegacyProof(EventStreamAddress Stream, ulong Version, ulong Through, string PrefixSha256);
