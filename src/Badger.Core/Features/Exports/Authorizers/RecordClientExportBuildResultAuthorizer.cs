using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Handlers;
namespace Badger.Features.Exports.Authorizers;

sealed class RecordClientExportBuildResultAuthorizer
    : IRequestAuthorizer<RecordClientExportBuildResult>
{
    internal const string ProcessId = "reactor:ClientExportBuildExecutionV1";

    internal static bool IsNamedWorker(IRequestContext context)
    {
        if (!RequestActor.IsSystem(context.Actor) || context.Invocation is not DirectInvocation)
            return false;
        var subjects = context.Actor.FindAll(ClaimTypes.NameIdentifier).ToArray();
        return subjects.Length == 1 && subjects[0].Issuer == "bdgrz.system" &&
            subjects[0].Value == ProcessId;
    }

    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<RecordClientExportBuildResult> context, CancellationToken ct) =>
        ValueTask.FromResult(IsNamedWorker(context)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the named client export build worker may record build results.")));
}
