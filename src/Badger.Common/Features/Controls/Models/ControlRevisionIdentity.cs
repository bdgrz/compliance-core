using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Controls.Models;

/// <summary>One exact immutable content-revision discovery identity.</summary>
public sealed record ControlRevisionIdentity(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    string Identifier, long Revision, ImmutableContentRef Content, ImmutableContentRef Change);
