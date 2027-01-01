using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>References licensed criteria by catalog identity without copying criteria text.</summary>
public sealed record MethodologyTemplateCriterionReference(Uuid EditionId, string Identifier);
