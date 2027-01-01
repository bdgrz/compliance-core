using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.MethodologyTemplates.Events;
namespace Badger.Features.Operations.Models;

/// <summary>The business terms of a materialization, copied from its verified creation intent and plan.</summary>
public sealed record ControlOccurrenceTerms(string Kind, Uuid ControlVersionId, Uuid PlanVersionId,
    DateOnly? PeriodStart, DateOnly? PeriodEnd, DateOnly? DueOn, string? Trigger, OperatingHolder Assignee,
    ActorReference OpenedBy, DateTimeOffset OpenedAt, ControlBusinessWindow Window);
