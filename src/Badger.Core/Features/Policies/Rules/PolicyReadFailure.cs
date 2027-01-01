using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Policies.Aggregates;
namespace Badger.Features.Policies.Rules;

static class PolicyReadFailure
{
    public static RequestError Of(ImmutableContentIntegrityException error) => new(RequestErrorKind.Conflict,
        "The Policy immutable content cannot be verified.", error is ImmutableContentUnavailableException);
}
