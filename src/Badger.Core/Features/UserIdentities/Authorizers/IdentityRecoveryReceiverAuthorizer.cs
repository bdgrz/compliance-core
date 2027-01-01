using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.UserIdentities.Authorizers;

/// <summary>
///     The receivers of the identity recovery process run as the trusted process principal only; the challenge they
///     act for is carried by their verified source proof and frozen intent.
/// </summary>
public sealed class IdentityRecoveryReceiverAuthorizer : IRequestAuthorizer<IIdentityRecoveryReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IIdentityRecoveryReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Identity recovery receivers run only as the system process.")));
}
