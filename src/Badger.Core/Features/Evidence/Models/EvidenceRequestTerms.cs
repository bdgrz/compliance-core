using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Evidence.Models;

/// <summary>The normalized terms an evidence request is opened with.</summary>
public sealed record EvidenceRequestTerms(string Title, string Instructions, Uuid OwnerMemberId, DateOnly DueOn,
    Uuid? ControlId, ActorReference RequestedBy, DateTimeOffset OpenedAt);
