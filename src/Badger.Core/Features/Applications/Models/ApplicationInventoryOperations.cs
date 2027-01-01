using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

/// <summary>
///     Provenance and frozen first responses shared by the local inventory operations of declared applications and
///     declared system instances. Every operation is the root acceptance of its logical id on its own owner stream.
/// </summary>
static class ApplicationInventoryOperations
{
    /// <summary>The episode of every inventory operation: inventory owners have no membership episodes.</summary>
    public const string InitialEpisode = "initial";

    /// <summary>Schema of the frozen application registration.</summary>
    public const string ApplicationRegistrationSchema = "ApplicationRegistration.v1";

    /// <summary>Schema of the frozen system instance registration.</summary>
    public const string SystemInstanceRegistrationSchema = "SystemInstanceRegistration.v1";

    /// <summary>
    ///     The provenance of a root inventory operation on its own owner; a retry's binding derives from it. The
    ///     original actor is the member identity alone: a retry after the member's display name changed is still the
    ///     same actor, and the fact keeps the display it was recorded with in its own attribution fields.
    /// </summary>
    public static OperationProvenance Provenance(Uuid logicalId, string commandKind, EventStreamAddress owner,
        Uuid memberId, long? expectedRevision, string intentDigest, DateTimeOffset acceptedAt) => new(
        logicalId, logicalId, null, commandKind, ActorReference.ForMember(memberId, string.Empty), owner,
        InitialEpisode, expectedRevision is { } expected ? (ulong)expected : null, intentDigest, acceptedAt, owner,
        owner);

    /// <summary>Trims text and treats blank optional text as absent, exactly as the owners normalize it.</summary>
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>The frozen 200 first response whose body is a typed registration.</summary>
    public static async Task<FirstResponseDescriptor> RegistrationAsync<T>(IImmutableContentStore content,
        Uuid tenantId, string schema, T registration, CancellationToken ct) where T : notnull
    {
        var body = await ApplicationImportContent.WriteAsync(content, tenantId, schema, registration, ct)
            .ConfigureAwait(false);
        return ApplicationImportContent.OkResponse(schema, body);
    }

    /// <summary>The frozen 200 first response of an operation that returns no value.</summary>
    public static async Task<FirstResponseDescriptor> UnitAsync(IImmutableContentStore content, Uuid tenantId,
        CancellationToken ct) => (await ApplicationImportContent.UnitAsync(content, tenantId, ct)
        .ConfigureAwait(false)).Response;

    /// <summary>The prepared half of an acceptance: the frozen response once guards pass, else a transient retry.</summary>
    public static Result<FirstResponseDescriptor> Prepared(Result guards, FirstResponseDescriptor? response) =>
        !guards.IsSuccess
            ? Result<FirstResponseDescriptor>.Failure(guards.Error!)
            : response is null
                ? Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The record changed while the operation was prepared; retry.", true))
                : Result<FirstResponseDescriptor>.Success(response);

    /// <summary>The closed result of a guard that reports a command failure.</summary>
    public static Result Of(CommandFailure? failure) =>
        failure is null ? Result.Success : Result.Failure(failure.ToRequestError());

    /// <summary>The closed Unit outcome of an accepted or replayed immediate operation.</summary>
    public static Result UnitOutcome(Result<AcceptedAppendResult> outcome) =>
        ApplicationImportContent.UnitOutcome(outcome);
}
