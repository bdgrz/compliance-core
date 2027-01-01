using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.MethodologyTemplates.Events;
namespace Badger.Features.NativeOperations.History;

/// <summary>Builds and compares authored bindings while retained owners migrate their business facts.</summary>
public static class AuthoredCommandReplay
{
    /// <summary>Builds provenance using the caller's explicit serialization contract for the authored intent.</summary>
    /// <remarks>Use the original General JSON settings when comparing with digests created by earlier versions.</remarks>
    public static OperationProvenance Create<T>(Aggregate owner, Uuid commandId, string kind,
        Uuid actorId, long? expectedRevision, T authoredIntent, JsonTypeInfo<T> authoredIntentTypeInfo, DateTimeOffset acceptedAt,
        string actorKind = "member")
    {
        var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(authoredIntent, authoredIntentTypeInfo)))
            .ToLowerInvariant();
        // Presentation names and candidate clocks are not authored operation identity.
        var actor = new ActorReference(actorKind, actorId.ToString(), actorId.ToString());
        return new OperationProvenance(commandId, commandId, null, kind, actor, owner.Stream,
            owner.Id.ToString(), expectedRevision is { } revision ? unchecked((ulong)revision) : null,
            digest, acceptedAt, owner.Stream, owner.Stream);
    }

    public static bool TryReplay(NativeAcceptance acceptance, OperationProvenance? operation,
        out CommandFailure? failure)
    {
        failure = null;
        if (operation is null)
            return false;
        if (operation.LogicalId == Uuid.Empty)
        {
            failure = CommandFailure.InvalidContent("A command requires its stable nonempty identity.");
            return true;
        }
        // Creation reserves its immutable resource ID, including retained creation facts without provenance.
        if (operation.LogicalId.ToString() == operation.Episode)
        {
            failure = CommandFailure.StateConflict("A mutation cannot reuse its resource's creation identity.");
            return true;
        }
        var decision = acceptance.Decide(AcceptedOperationBinding.Of(operation));
        if (decision == NativeAcceptanceDecision.None)
            return false;
        if (decision == NativeAcceptanceDecision.Conflict)
            failure = CommandFailure.StateConflict("The command identity already belongs to different authored intent.");
        return true;
    }

    public static Result? Unit(NativeAcceptance acceptance, OperationProvenance operation) =>
        TryReplay(acceptance, operation, out var failure)
            ? failure is null ? Result.Success : Result.Failure(failure.ToRequestError())
            : default(Result?);

    public static void Observe(Aggregate owner, NativeAcceptance acceptance, DomainEvent fact, OperationProvenance? operation)
    {
        if (operation is not null)
        {
            OwnerProvenance.RequireOwn(owner, operation.LogicalId, operation);
            acceptance.Observe(fact, operation);
        }
    }
}
