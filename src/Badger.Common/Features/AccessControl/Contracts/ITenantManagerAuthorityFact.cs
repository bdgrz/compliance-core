using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>Current authority of the single episode affected by a native guard fact.</summary>
public interface ITenantManagerAuthorityFact : INativeOperationFact
{
    TenantManagerEpisodeAuthority CurrentAuthority { get; }
}
