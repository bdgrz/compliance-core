using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Services;

public static class SystemDescriptionReadFailure
{
    public static RequestError Of(ImmutableContentIntegrityException exception) => new(RequestErrorKind.Conflict,
        "The system description's exact immutable source cannot be verified.", exception is ImmutableContentUnavailableException);
}
