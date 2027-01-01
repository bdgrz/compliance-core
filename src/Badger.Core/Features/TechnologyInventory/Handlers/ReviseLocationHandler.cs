using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.TechnologyInventory.Handlers;

/// <summary>
///     Admits a revision of a location at its expected revision as the first native fact on the location's own
///     owner. <c>CommandId</c> is the logical identity, so an exact retry replays the original 202 after any later
///     change. The kind is immutable and carried over from the observed revision.
/// </summary>
public sealed class ReviseLocationHandler(NamedRecordAdmission admission, TechnologyInventoryReferences references,
    IAggregateReader reader, IImmutableContentStore content)
    : IRequestHandler<ReviseLocation, OperationAcceptedResponse>
{
    /// <inheritdoc />
    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<ReviseLocation> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.LocationId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "A command id, location identity and tenant are required."));
        if (request.ExpectedRevision < 1)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "The expected location revision must be positive."));
        return await admission.AdmitAsync(LocationNames.Descriptor, context, new NamedRecordAdmissionRequest(
            request.TenantId, request.LocationId, request.CommandId, false, request.ExpectedRevision,
            TechnologyInventoryActor.From(context), AuthoredIntentDigest.Compute(request),
            token => ResolveAsync(request, token)),
            (Location record, AcceptAttempt change) => record.AcceptChange(change.Operation, change.Create,
                change.ExpectedRevision, change.Intent, change.FirstResponse), ct).ConfigureAwait(false);
    }

    async ValueTask<Result<ReadOnlyMemory<byte>>> ResolveAsync(ReviseLocation request, CancellationToken ct)
    {
        var owner = await reader.HydrateAsync(new Location(request.TenantId, request.LocationId), ct)
            .ConfigureAwait(false);
        if (owner.Current is not { } current)
            return Result<ReadOnlyMemory<byte>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The location was not found."));
        var bytes = await content.ReadVerifiedAsync(request.TenantId.ToString(), current.Content, ct)
            .ConfigureAwait(false);
        var observed = JsonSerializer.Deserialize(bytes.Span, ComplianceCoreJsonContext.Default.LocationContent)
            ?? throw new ImmutableContentIntegrityException("The location content is empty.");
        return await LocationContents.ResolveAsync(references, request.TenantId, observed with
        {
            Name = request.Name,
            OwnerPersonId = request.OwnerPersonId,
            Lifecycle = request.Lifecycle,
            GeographyReference = request.GeographyReference,
        }, ct).ConfigureAwait(false);
    }
}
