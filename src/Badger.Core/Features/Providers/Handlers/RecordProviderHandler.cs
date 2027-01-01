using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Models;
namespace Badger.Features.Providers.Handlers;

/// <summary>
///     Admits the creation of a provider as the first native fact on its own record owner. The provider identity is
///     the logical identity of the creation, so an exact retry replays the original 202 even after later changes; the
///     governed name is claimed by the name-change process that follows.
/// </summary>
public sealed class RecordProviderHandler(NamedRecordAdmission admission, ProviderReferences references)
    : IRequestHandler<RecordProvider, OperationAcceptedResponse>
{
    /// <inheritdoc />
    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<RecordProvider> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.ProviderId == Uuid.Empty || request.TenantId == Uuid.Empty)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "A provider identity and tenant are required."));
        if (ProviderRules.InputError(request.Content) is { } inputError)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation, inputError));
        return await admission.AdmitAsync(ProviderNames.Descriptor, context, new NamedRecordAdmissionRequest(
            request.TenantId, request.ProviderId, request.ProviderId, true, 0, ProviderActor.From(context),
            AuthoredIntentDigest.Compute(request), token => ProviderContents.ResolveAsync(references,
                request.TenantId, request.Content, token)),
            (Provider record, AcceptAttempt change) => record.AcceptChange(change.Operation, change.Create,
                change.ExpectedRevision, change.Intent, change.FirstResponse), ct).ConfigureAwait(false);
    }
}

/// <summary>Resolves the authored provider content into the normalized document a change freezes.</summary>
static class ProviderContents
{
    public static async ValueTask<Result<ReadOnlyMemory<byte>>> ResolveAsync(ProviderReferences references,
        Uuid tenantId, ProviderContent authored, CancellationToken ct)
    {
        var resolved = await references.ResolveAsync(tenantId, authored, ct).ConfigureAwait(false);
        if (!resolved.IsSuccess)
            return Result<ReadOnlyMemory<byte>>.Failure(resolved.Error!);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(resolved.Value!, ComplianceCoreJsonContext.Default.ProviderContent);
        return bytes.Length > Provider.MaximumContentBytes
            ? Result<ReadOnlyMemory<byte>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The provider declaration exceeds the bounded content size."))
            : Result<ReadOnlyMemory<byte>>.Success(bytes);
    }
}
