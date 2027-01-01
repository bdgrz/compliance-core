namespace Badger.Features.AccessControl.Models;

public sealed record MemberAccessGrantPath(AccessGrantView Grant, string RoleName,
    IReadOnlyList<string> Permissions, bool IsEffective);
