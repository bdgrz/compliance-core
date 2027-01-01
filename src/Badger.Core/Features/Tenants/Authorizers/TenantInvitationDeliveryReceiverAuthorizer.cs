using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>
///     The receivers of the invitation delivery process run as the trusted process principal only; the tenant they
///     act for is the realm of their verified invitation fact, checked by each receiver against its proof.
/// </summary>
public sealed class TenantInvitationDeliveryReceiverAuthorizer : IRequestAuthorizer<ITenantInvitationDeliveryReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<ITenantInvitationDeliveryReceiver> context,
        CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Invitation delivery receivers run only as the system process.")));
}
