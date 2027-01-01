using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Remediation.Models;

/// <summary>The validated terms of a finding raise that the owner records inline on its raised fact.</summary>
public sealed record FindingRaiseTerms(FindingSource Source, string Title, string Description, string Severity,
    string AffectedScope, Uuid OwnerMemberId, DateOnly DueOn, ActorReference RaisedBy, DateTimeOffset RaisedAt,
    string CreationKind, string? InitialActionSha256);
