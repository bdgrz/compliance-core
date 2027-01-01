using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Admits a staff registration on its own staff record. The 202 acknowledgment is frozen on the root fact, so an
///     exact retry replays it and appends nothing; claim and completion run in <c>FirmStaffRegistrationProcess</c>.
/// </summary>
public sealed class RegisterFirmStaffHandler(NativeOperationExecutor operations, IPlatformUserDirectoryReader users,
    IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<RegisterFirmStaff, OperationAcceptedResponse>
{
    const string CommandKind = "RegisterFirmStaff";
    const string InitialEpisode = "initial";

    /// <summary>Where a caller reads the status of an accepted operation.</summary>
    public const string StatusUrlTemplate = "/api/v1/platform/operations/{operation_id}";

    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RegisterFirmStaff> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.StaffMemberId == Uuid.Empty || request.UserId == Uuid.Empty ||
            request.Practice is not ("advisory" or "attest") ||
            !FirmStaffContent.Bounded(request.SourceReference, 2000))
            return Failure(RequestErrorKind.Validation,
                "Registration requires a staff member, canonical user, practice and attributed general staff source.");
        if (request.ExpectedRevision < 0)
            return Failure(RequestErrorKind.Validation, "The expected revision cannot be negative.");
        var now = clock.GetUtcNow();
        var record = new FirmStaffRecord(request.StaffMemberId, request.StaffMemberId);
        var provenance = new OperationProvenance(request.StaffMemberId, request.StaffMemberId, null, CommandKind,
            FirmStaffOperator.From(context), record.Stream, InitialEpisode, (ulong)request.ExpectedRevision,
            AuthoredIntentDigest.Compute(request), now, record.Stream, record.Stream, record.Stream);
        var binding = AcceptedOperationBinding.Of(provenance);
        var header = new DurableIntentHeader(provenance.RootOperationId, record.Stream, record.Stream, record.Stream,
            provenance.Actor, InitialEpisode, provenance.OriginalExpectedRevision, provenance.AuthoredIntentSha256, now);
        ImmutableContentRef? intent = null;
        (ulong Version, ulong Position, string Digest)? preparedCut = null;

        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(FirmStaffRecord staff, CancellationToken token)
        {
            var prepared = staff.PrepareRegistration(request.ExpectedRevision);
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            if (!await users.ExistsAsync(request.UserId, token).ConfigureAwait(false))
                return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The canonical platform user was not found; wait for directory recovery before registering staff."));
            intent = await content.WriteJsonAsync(FirmStaffContent.Realm, Uuid.CreateVersion4(),
                FirmStaffRegistrationIntent.Schema, new FirmStaffRegistrationIntent(header, request.StaffMemberId,
                    request.UserId, request.Practice, request.SourceReference, FirmStaffRegistrationIntent.ActiveStatus),
                token).ConfigureAwait(false);
            var accepted = await content.WriteJsonAsync(FirmStaffContent.Realm, Uuid.CreateVersion4(),
                "operation-accepted-response.v1", new OperationAcceptedResponse(request.StaffMemberId,
                    StatusUrlTemplate.Replace("{operation_id}", request.StaffMemberId.ToString(), StringComparison.Ordinal),
                    now), token).ConfigureAwait(false);
            var response = new FirstResponseDescriptor(202, ImmutableContentStoreExtensions.JsonMediaType,
                "operation-accepted-response.v1", new StandardResponseBody(accepted));
            preparedCut = (staff.Version, staff.CommittedStreamPosition, staff.ReplayCut.Digest);
            return Result<FirstResponseDescriptor>.Success(response);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<FirmStaffRecord>(binding,
            () => new FirmStaffRecord(request.StaffMemberId, request.StaffMemberId), staff => staff.Acceptance,
            PrepareAsync,
            (FirmStaffRecord staff, ImmutableContentRef frozen) =>
                preparedCut == (staff.Version, staff.CommittedStreamPosition, staff.ReplayCut.Digest)
                    ? staff.AcceptRegistration(provenance, intent!, frozen)
                    : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The prepared staff prefix changed before registration admission.", true))), context, ct)
            .ConfigureAwait(false);
        if (!outcome.IsSuccess)
            return Result<OperationAcceptedResponse>.Failure(outcome.Error!);
        var descriptor = outcome.Value switch
        {
            AcceptedAppendResult.Committed committed => committed.Response,
            AcceptedAppendResult.Replayed replayed => replayed.Response,
            _ => null,
        };
        if (descriptor is null)
            return Result<OperationAcceptedResponse>.Failure(AcceptedAppendResult.ConflictError);
        if (descriptor.Body is not StandardResponseBody body)
            throw new InvalidOperationException("A staff registration acknowledgment is standard content.");
        return Result<OperationAcceptedResponse>.Success(await content
            .ReadJsonAsync<OperationAcceptedResponse>(FirmStaffContent.Realm, body.Content, ct).ConfigureAwait(false));
    }

    static Result<OperationAcceptedResponse> Failure(RequestErrorKind kind, string message) =>
        Result<OperationAcceptedResponse>.Failure(new RequestError(kind, message));
}
