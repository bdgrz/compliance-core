using Badger.Features.AccessControl.Models;
namespace Badger.Features.SystemDescription.Models;

/// <summary>All immutable inputs that define the content identity of one narrative version.</summary>
public sealed record SystemDescriptionVersionContent(SystemDescriptionScope Scope,
    SystemDescriptionDraftContent Content);
