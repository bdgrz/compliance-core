using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Events;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     Reads and writes the immutable content referenced by service epoch, engagement and preview facts. Every client
///     owner lives in the realm of its tenant, so its content does too. A synchronous command freezes the complete
///     resulting view once, as both the first response and the operation result.
/// </summary>
static class IndependenceContent
{
    public const string ServiceSchema = "NonattestServiceRecorded.ServiceContent.v1";
    public const string EvaluationSchema = "ClientIndependenceEvaluated.EvaluationContent.v1";
    public const string EngagementChangeSchema = "ServiceEngagementMutationRecorded.change.v1";
    public const string EngagementSchema = "ServiceEngagementMutationRecorded.OperationResult.v1";
    public const string RevocationSchema = "ServiceEngagementAssignmentRevoked.OperationResult.v1";
    public const string ResultSchema = "mutation-result-content.v1";

    /// <summary>The realm of every owner and content item of one client tenant.</summary>
    public static string Realm(Uuid tenantId) => tenantId.ToString();

    public static Task<ImmutableContentRef> WriteAsync<T>(IImmutableContentStore content, string realm, string schema,
        T value, CancellationToken ct) where T : notnull =>
        content.WriteJsonAsync(realm, Uuid.CreateVersion4(), schema, value, ct);

    /// <summary>Wraps the complete view content as the exact original typed result of a mutation.</summary>
    public static Task<ImmutableContentRef> WriteResultAsync(IImmutableContentStore content, string realm,
        string schema, ImmutableContentRef view, CancellationToken ct) =>
        content.WriteJsonAsync(realm, Uuid.CreateVersion4(), ResultSchema,
            new MutationResultContent(schema, new StandardResponseBody(view)), ct);

    /// <summary>The first response of a 200 command: the complete view as standard content.</summary>
    public static FirstResponseDescriptor Ok(string schema, ImmutableContentRef view) => new(200,
        ImmutableContentStoreExtensions.JsonMediaType, schema, new StandardResponseBody(view));

    /// <summary>Reads the view a retained result content points at.</summary>
    public static async Task<T> ReadResultAsync<T>(IImmutableContentStore content, string realm,
        ImmutableContentRef result, CancellationToken ct) where T : notnull
    {
        var wrapper = await content.ReadJsonAsync<MutationResultContent>(realm, result, ct).ConfigureAwait(false);
        if (wrapper.Value is not StandardResponseBody body)
            throw new ImmutableContentIntegrityException("A client independence result is standard content.");
        return await content.ReadJsonAsync<T>(realm, body.Content, ct).ConfigureAwait(false);
    }

    /// <summary>The view of the original response of a committed or replayed 200 command.</summary>
    public static async ValueTask<Result<T>> ReadOutcomeAsync<T>(IImmutableContentStore content, string realm,
        Result<AcceptedAppendResult> outcome, CancellationToken ct) where T : notnull
    {
        if (!outcome.IsSuccess)
            return Result<T>.Failure(outcome.Error!);
        var descriptor = outcome.Value switch
        {
            AcceptedAppendResult.Committed committed => committed.Response,
            AcceptedAppendResult.Replayed replayed => replayed.Response,
            _ => null,
        };
        if (descriptor is null)
            return Result<T>.Failure(AcceptedAppendResult.ConflictError);
        if (descriptor.Body is not StandardResponseBody body)
            throw new InvalidOperationException("A client independence response is standard content.");
        return Result<T>.Success(await content.ReadJsonAsync<T>(realm, body.Content, ct).ConfigureAwait(false));
    }

    /// <summary>The 202 acknowledgment of a committed or replayed admission.</summary>
    public static async ValueTask<Result<OperationAcceptedResponse>> ReadAcknowledgmentAsync(
        IImmutableContentStore content, string realm, Result<AcceptedAppendResult> outcome, CancellationToken ct) =>
        await ReadOutcomeAsync<OperationAcceptedResponse>(content, realm, outcome, ct).ConfigureAwait(false);

    public static Result<T> Failure<T>(RequestErrorKind kind, string message, bool transient = false) =>
        Result<T>.Failure(new RequestError(kind, message, transient));
}
