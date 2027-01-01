using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Features.Work.Handlers;

/// <summary>Records and replays the acting member's own authored weekly digest preference.</summary>
public sealed class SetWorkDigestPreferenceHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<SetWorkDigestPreference, WorkDigestPreferenceView>
{
    const string Schema = "work-digest-preference-view.v1";
    public async ValueTask<Result<WorkDigestPreferenceView>> HandleAsync(IRequestContext<SetWorkDigestPreference> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || !WorkDigestSchedule.IsValidTimeZone(request.TimeZoneId))
            return Result<WorkDigestPreferenceView>.Failure(new RequestError(RequestErrorKind.Validation,
                "A typed command, tenant and valid optional time_zone_id are required."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user))
            return Result<WorkDigestPreferenceView>.Failure(new RequestError(RequestErrorKind.Unauthorized, "A personal member identity is required."));
        var member = await reader.HydrateAsync(new Member(request.TenantId, user), ct).ConfigureAwait(false);
        if (!member.IsAccessEligibleOn(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)) || member.UserId != user || member.Affiliation == "firm_staff")
            return Result<WorkDigestPreferenceView>.Failure(new RequestError(RequestErrorKind.Forbidden, "Current active client membership is required."));
        var actor = ActorReference.ForMember(member.Id, UserIdentityClaims.BdgrzDisplay(context.Actor, user));
        var stream = new WorkDigestPreference(request.TenantId, member.Id).Stream;
        var operation = new OperationProvenance(request.CommandId, request.CommandId, null, nameof(SetWorkDigestPreference),
            actor, stream, RootOperation.InitialEpisode, null, AuthoredIntentDigest.Compute(request), clock.GetUtcNow(),
            stream, stream, FirstOwner: stream);
        WorkDigestPreferenceRecorded? prepared = null;
        ulong version = 0;
        ulong position = 0;
        try
        {
            var result = await operations.ExecuteAsync(new NativeOperation<WorkDigestPreference>(AcceptedOperationBinding.Of(operation),
                () => new WorkDigestPreference(request.TenantId, member.Id, request.CommandId), owner => owner.Acceptance,
                async (owner, token) =>
                {
                    var at = clock.GetUtcNow();
                    var view = WorkDigestPreference.Decide(owner.Read(), request.EmailDigestEnabled, request.TimeZoneId, at);
                    var body = await content.WriteJsonAsync(stream.Realm, Uuid.CreateVersion4(), Schema, view, token).ConfigureAwait(false);
                    var response = new FirstResponseDescriptor(200, ImmutableContentStoreExtensions.JsonMediaType, Schema, new StandardResponseBody(body));
                    var mutation = await content.WriteJsonAsync(stream.Realm, Uuid.CreateVersion4(), "mutation-result-content.v1",
                        new MutationResultContent(Schema, new StandardResponseBody(body)), token).ConfigureAwait(false);
                    (version, position) = (owner.Version, owner.CommittedStreamPosition);
                    prepared = new WorkDigestPreferenceRecorded(request.TenantId, member.Id, request.EmailDigestEnabled,
                        request.TimeZoneId, view == owner.Read(), view, operation with { AcceptedAt = at }, null, mutation);
                    return Result<FirstResponseDescriptor>.Success(response);
                }, (owner, first) => owner.Record((prepared ?? throw new InvalidOperationException("Missing prepared preference.")) with
                { FirstResponse = first }, version, position)), context, ct).ConfigureAwait(false);
            return await IndependenceContent.ReadOutcomeAsync<WorkDigestPreferenceView>(content, stream.Realm, result, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            ct.ThrowIfCancellationRequested();
            return Result<WorkDigestPreferenceView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The original preference receipt cannot be verified.", error is ImmutableContentUnavailableException));
        }
    }
}
