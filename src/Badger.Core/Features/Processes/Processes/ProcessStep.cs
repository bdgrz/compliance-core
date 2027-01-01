using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Processes.Processes;

/// <summary>One dispatch of a receiver for a record: the step's deterministic command id and optional target key.</summary>
public sealed record ProcessStep(ProcessRecord Record, string Stage, string Receiver, string? Target, Uuid CommandId);
