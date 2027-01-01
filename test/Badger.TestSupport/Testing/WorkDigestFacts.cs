using System.Text.Json;
using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Rules;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Operations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Tests.Testing;

/// <summary>Explicit committed compact technical fixture facts from complete transient rule transitions.</summary>
static class WorkDigestFacts
{
    public static async Task DispatchAsync(IServiceProvider provider, Uuid tenant, Uuid member,
        Func<WorkDigestDispatchRules, bool> arrange)
    {
        var rules = new WorkDigestDispatchRules(tenant, member);
        Assert.True(arrange(rules));
        await AppendAsync(provider, new WorkDigestDispatch(tenant, member), rules.PendingEvents);
    }
    public static async Task DispatchAsync(IServiceProvider provider, WorkDigestDispatchRules rules,
        Func<WorkDigestDispatchRules, Result> arrange)
    {
        var arranged = arrange(rules);
        Assert.True(arranged.IsSuccess, arranged.Error?.Message);
        await AppendAsync(provider, new WorkDigestDispatch(rules.TenantId, rules.Id), rules.PendingEvents);
    }
    public static Task WeeklyAsync(IServiceProvider provider, Uuid tenant, Uuid digest, WeeklyWorkDigestRules rules) =>
        WeeklyDigestFacts.WriteAsync(provider, tenant, digest, rules);
    public static async Task AppendAsync<TAggregate>(IServiceProvider provider, TAggregate owner,
        IReadOnlyList<DomainEvent> facts) where TAggregate : Aggregate
    {
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        TAggregate Fresh()
        {
            Aggregate created = owner switch
            {
                WorkDigestDispatch dispatch => new WorkDigestDispatch(dispatch.TenantId, dispatch.Id),
                WeeklyWorkDigest weekly => new WeeklyWorkDigest(weekly.TenantId, weekly.Id),
                _ => throw new InvalidOperationException("Only digest fixture owners are supported.")
            };
            return (TAggregate)created;
        }
        var current = await reader.HydrateAsync(Fresh());
        var remaining = facts.Skip(checked((int)current.Version)).ToArray();
        foreach (var fact in remaining)
        {
            if (fact is WorkDigestUnknownRetryAuthorized { Operation: null } authorization)
            {
                await AuthorizeAsync(scope.ServiceProvider, authorization, checked((long)current.Version));
            }
            else
            {
                var attached = DomainEventSeed.Attach(RoundTrip(fact), current.Id, current.Version + 1);
                await scope.ServiceProvider.GetRequiredService<IEventStore>().AppendAsync(current.Stream,
                    current.CommittedStreamPosition, [attached]);
            }
            current = await reader.HydrateAsync(Fresh());
        }
    }
    public static async Task AuthorizeAsync(IServiceProvider services, WorkDigestUnknownRetryAuthorized authorization,
        long expectedRevision, Uuid? commandId = null)
    {
        var content = services.GetRequiredService<IImmutableContentStore>();
        var settings = services.GetRequiredService<WorkDigestDeliverySettings>();
        var operations = new WorkDigestRetryOperations(services.GetRequiredService<NativeOperationExecutor>(), content,
            new FrozenClock(authorization.AuthorizedAt), settings);
        var request = new AuthorizeWorkDigestUnknownRetry(commandId ?? Uuid.CreateVersion4(), authorization.TenantId,
            authorization.MemberId, authorization.WeekOf, authorization.EvidenceReference, authorization.Rationale, expectedRevision);
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"),
            new Claim("sub", authorization.AuthorizedBy.ToString())], "BdgrzSession"));
        var context = new Cntryl.Portia.RequestContext<AuthorizeWorkDigestUnknownRetry>(request,
            new RequestDispatchContext(actor, new HttpInvocation("PUT", "/fixture/retry", "/fixture/retry", "fixture")));
        var result = await operations.AuthorizeAsync(context, CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }
    sealed class FrozenClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
    static DomainEvent RoundTrip(DomainEvent fact) => (DomainEvent)JsonSerializer.Deserialize(
        JsonSerializer.Serialize(fact, fact.GetType(), ComplianceCoreJsonMetadata.Default), fact.GetType(),
        ComplianceCoreJsonMetadata.Default)!;
}
