using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Workforce.Models;

/// <summary>Canonical private values digest preimage, separate from changing scalar attribution/member links.</summary>
public sealed record PersonValues(string DisplayName, string? WorkEmail, PersonalContactDetails? PersonalContact);
