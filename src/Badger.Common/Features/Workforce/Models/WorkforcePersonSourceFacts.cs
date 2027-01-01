using Badger.Features.AccessControl.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>Public canonical person fields observed in an HRIS or identity-provider source.</summary>
public sealed record WorkforcePersonSourceFacts(string DisplayName, string? WorkEmail);
