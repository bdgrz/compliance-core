using System.Text.Json;
using Badger;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

static class ControlNativeRuleReplay
{
    public static async Task<ControlRules> ReadAsync(ControlRules prepared)
    {
        var events = new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        await ControlSeeds.WriteAsync(scope.ServiceProvider.GetRequiredService<IAggregateWriter>(), content, prepared);
        var facts = new List<DomainEvent>();
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(prepared.TenantId.ToString(),
            ControlDraft.Area, prepared.Id.ToString()), EventCursor.Start, CancellationToken.None))
        {
            var clone = (DomainEvent)JsonSerializer.Deserialize(JsonSerializer.Serialize(record.Event,
                record.Event.GetType(), ComplianceCoreJsonMetadata.Default), record.Event.GetType(),
                ComplianceCoreJsonMetadata.Default)!;
            facts.Add(clone);
        }
        var compact = new AggregateScenario<ControlDraft>(new ControlDraft(prepared.TenantId, prepared.Id))
            .Given(facts.ToArray()).Aggregate;
        Assert.True(compact.IsCreated);
        Assert.NotNull(compact.CurrentAuthority);
        return (await new ControlReader(reader, events, content).ReadAsync(compact, prepared.ProgramId,
            CancellationToken.None)).Rules;
    }
}
