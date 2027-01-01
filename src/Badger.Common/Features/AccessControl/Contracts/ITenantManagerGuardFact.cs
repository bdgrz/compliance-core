using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Contracts;

/// <summary>The shared shape of the facts the tenant manager guard appends for an administrator transition.</summary>
public interface ITenantManagerGuardFact : ITenantManagerAuthorityFact
{
    /// <summary>The source stream the operation mutates.</summary>
    EventStreamAddress Owner { get; }

    /// <summary>The authored revision of <see cref="Owner" />; negative when unconstrained.</summary>
    long Revision { get; }

    /// <summary>The guard generation of this fact.</summary>
    long Generation { get; }

    /// <summary>The frozen administrator transition intent.</summary>
    ImmutableContentRef Intent { get; }

    /// <summary>The source proofs the fact pinned, such as the authoritative cut behind a first fact.</summary>
    ImmutableContentRef? SourceProofs { get; }
}
