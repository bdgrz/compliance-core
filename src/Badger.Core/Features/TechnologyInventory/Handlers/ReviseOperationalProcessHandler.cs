using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
namespace Badger.Features.TechnologyInventory.Handlers;

/// <summary>
///     Admits a revision of an operational process at its expected revision as the first native fact on the
///     process's own owner. <c>CommandId</c> is the logical identity, so an exact retry replays the original 202 after
///     any later change.
/// </summary>
public sealed class ReviseOperationalProcessHandler(NamedRecordAdmission admission,
    TechnologyInventoryReferences references)
    : IRequestHandler<ReviseOperationalProcess, OperationAcceptedResponse>
{
    /// <inheritdoc />
    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<ReviseOperationalProcess> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.OperationalProcessId == Uuid.Empty ||
            request.TenantId == Uuid.Empty)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "A command id, operational process identity and tenant are required."));
        if (request.ExpectedRevision < 1)
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Validation,
                "The expected operational process revision must be positive."));
        return await admission.AdmitAsync(OperationalProcessNames.Descriptor, context,
            new NamedRecordAdmissionRequest(request.TenantId, request.OperationalProcessId, request.CommandId,
                false, request.ExpectedRevision, TechnologyInventoryActor.From(context),
                AuthoredIntentDigest.Compute(request), token => OperationalProcessContents.ResolveAsync(references,
                    request.TenantId, new OperationalProcessContent(request.Name, request.Purpose,
                        request.OwnerPersonId, request.Inputs, request.Outputs, request.Lifecycle), token)),
            (OperationalProcess record, AcceptAttempt change) => record.AcceptChange(change.Operation, change.Create,
                change.ExpectedRevision, change.Intent, change.FirstResponse), ct)
            .ConfigureAwait(false);
    }
}
