using Cntryl.Portia;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Workforce.Readers;

/// <summary>Only public display text from a unique explicit tenant-local correlation.</summary>
public interface IPersonMemberDisplayReader
{
    ValueTask<string?> ReadAsync(Uuid tenantId, Uuid userId, CancellationToken ct = default);
}
