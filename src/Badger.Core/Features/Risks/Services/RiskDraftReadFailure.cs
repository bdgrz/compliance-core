using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Risks.Services;

public static class RiskDraftReadFailure
{
    public static RequestError Of(ImmutableContentIntegrityException failure) => new(RequestErrorKind.Conflict,
        "The risk draft's exact immutable source cannot be verified.", failure is ImmutableContentUnavailableException);
}
