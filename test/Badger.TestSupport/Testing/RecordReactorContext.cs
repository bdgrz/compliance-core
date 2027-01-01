using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>A reaction context for an event read back from a store, as the system principal.</summary>
class RecordReactorContext(DomainEventRecord source) : IReactorContext
{
    public DomainEventRecord Source => source;

    public ClaimsPrincipal Actor => RequestActor.System;

    public Uuid ExecutionId { get; } = Uuid.CreateVersion4();

    public Uuid CorrelationId { get; } = Uuid.CreateVersion4();

    public Uuid CauseId => source.Event.Metadata.EventId;

    public DateTimeOffset StartedAt => new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

    public Uuid CreateEffectId(string effectName) => ReactorEffectIds.Create(source, effectName);
}
