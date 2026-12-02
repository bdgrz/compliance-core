using Microsoft.Extensions.DependencyInjection;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessReviews.Contracts;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.Kernel.Services;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.NativeOperations.Services;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.Workforce.Rules;
using Bdgrz.Compliance.Features.Workforce.Services;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Workforce.Aggregates;
using Bdgrz.Compliance.Features.Workforce.Commands;
using Bdgrz.Compliance.Features.Workforce.Events;
using Bdgrz.Compliance.Features.Workforce.Readers;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Testing;

/// <summary>Pure rule fixtures publish actual identified native facts; no legacy aggregate writer is retained.</summary>
static class PersonSeeds
{
    public static async Task AppendAsync(IServiceProvider provider, PersonRules source, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        await AppendAsync(services.GetRequiredService<IAggregateReader>(), services.GetRequiredService<IAggregateWriter>(),
            services.GetRequiredService<IDomainEventReader>(), services.GetRequiredService<IImmutableContentStore>(), source, ct);
    }
    public static async Task AppendAsync(IAggregateReader reader, IAggregateWriter writer, IDomainEventReader events,
        IImmutableContentStore content, PersonRules source, CancellationToken ct = default)
    {
        foreach (var change in source.PendingEvents)
        {
            var logical = change is PersonRecorded ? source.Id : Uuid.CreateVersion4();
            var owner = await reader.HydrateAsync(new Person(source.TenantId, source.Id, logical), ct);
            var snapshot = await new PersonReader(reader, events, content).ReadAsync(owner, ct);
            var rules = snapshot.Rules;
            ActorReference actor;
            DateTimeOffset at;
            string kind;
            Result result;
            switch (change)
            {
                case PersonRecorded value:
                    actor = value.Actor;
                    at = value.ChangedAt;
                    kind = nameof(RecordPerson);
                    var created = rules.Record(value.DisplayName, value.WorkEmail, value.PersonalContact, actor, at);
                    result = created.IsSuccess ? Result.Success : Result.Failure(created.Error!);
                    break;
                case PersonRevised value:
                    actor = value.Actor;
                    at = value.ChangedAt;
                    kind = nameof(ChangePersonDetails);
                    var revised = rules.ChangeDetails(value.Revision - 1, value.DisplayName, value.WorkEmail, value.PersonalContact, actor, at);
                    result = revised is null ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict, revised.Message!));
                    break;
                case PersonMembershipCorrelated value:
                    actor = value.Actor;
                    at = value.ChangedAt;
                    kind = nameof(CorrelatePersonMembership);
                    var correlated = rules.CorrelateMembership(value.Revision - 1, value.UserId, actor, at);
                    result = correlated is null ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict, correlated.Message!));
                    break;
                default:
                    throw new InvalidOperationException("Another pure person fixture mutation.");
            }
            Assert.True(result.IsSuccess, result.Error?.Message);
            var operation = RootOperation.Provenance(logical, kind, owner.Stream, actor,
                change is PersonRecorded ? null : owner.Revision, ContentDigest.Sha256(change, change.GetType()), at) with
            { FirstOwner = owner.Stream };
            var prepared = await PersonContent.FreezeAsync(content, snapshot, rules, operation, ct);
            var frozen = await FirstResponses.FreezeAsync(content, owner.Stream.Realm, prepared.Response, ct);
            var appended = owner.Append(prepared, operation, frozen);
            Assert.True(appended.IsSuccess, appended.Error?.Message);
            await writer.SaveAsync(owner, new RequestDispatchContext(RequestActor.System), ct);
        }
    }
}
