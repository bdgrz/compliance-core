using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Verifies the exact committed typed trigger, including its actual physical source position, before any reaction.</summary>
static class AccessReviewReactorSources
{
    public static async Task VerifyAsync<TEvent>(ISourceFactResolver resolver, IImmutableContentStore content,
        IReactorContext<TEvent> context, EventStreamAddress expected,
        CancellationToken ct) where TEvent : DomainEvent
    {
        try
        {
            if (context.Source.Stream != expected ||
                context.Trigger is not INativeOperationFact native || native.Operation.Owner != expected ||
                context.Source.Event.GetType() != typeof(TEvent) || context.Trigger.Metadata.IsAudit ||
                !Uuid.TryParse(expected.Resource, CultureInfo.InvariantCulture, out var aggregateId) ||
                context.Trigger.Metadata.AggregateId != aggregateId)
                throw new ImmutableContentIntegrityException("The access review reaction has another exact tenant or native source owner.");
            var (_, actual, _) = await SourceFactProofs.BuildAsync<TEvent>(resolver, content, expected.Realm,
                NativeFactReference.Of(expected, context.Trigger), context.Source.ResourceOffset, ct).ConfigureAwait(false);
            if (actual.Metadata != context.Trigger.Metadata || actual.Metadata != context.Source.Event.Metadata ||
                ContentDigest.Sha256(actual, typeof(TEvent)) != ContentDigest.Sha256(context.Trigger, typeof(TEvent)) ||
                ContentDigest.Sha256(actual, typeof(TEvent)) != ContentDigest.Sha256(context.Source.Event, typeof(TEvent)))
                throw new ImmutableContentIntegrityException("The access review trigger differs from its exact committed typed source bytes.");
        }
        catch (SourceFactVerificationException error)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The exact access review source cannot be verified: {error.Message}", error is SourceFactUnavailableException));
        }
        catch (ImmutableContentIntegrityException error)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The exact access review bytes cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }
}
