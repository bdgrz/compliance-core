using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Commands;

/// <summary>Records an exact committed identity conflict and releases only its losing name generation.</summary>
[Discriminator("bdgrz.methodology-templates.refuse-methodology-template-creation", 1)]
public sealed record RefuseMethodologyTemplateCreation(Uuid TemplateId, NativeFactReference Claim, ulong ClaimPosition,
    NativeFactReference ExistingCreation, ulong ExistingPosition, Uuid CommandId) : IRequest, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
