using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Readers;
namespace Badger.Features.AuditPackages.Authorizers;

/// <summary>Only internal process principals may dispatch effects; every handler also verifies its exact source.</summary>
sealed class AuditPackageReceiverAuthorizer : IRequestAuthorizer<IAuditPackageReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IAuditPackageReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor) ? Result.Success : Result.Failure(new RequestError(
            RequestErrorKind.Forbidden, "Only the internal package process may dispatch package effects.")));
}
