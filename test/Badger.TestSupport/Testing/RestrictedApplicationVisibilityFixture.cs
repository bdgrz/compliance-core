using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Applications.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

public static class RestrictedApplicationVisibilityFixture
{
    public static RestrictedApplicationVisibility Create(IAggregateReader reader,
        IPermissionAuthorizer permissions, IApplicationDirectoryReader? applications = null) =>
        new(permissions, new FixedScopedGrantAuthorizer([]), reader, applications);

    public static RestrictedApplicationVisibility Create(IAggregateReader reader,
        bool organizationPermission = false, params AccessGrantScope[] allowedScopes) =>
        new(new FixedPermissionAuthorizer(organizationPermission),
            new FixedScopedGrantAuthorizer(allowedScopes), reader);

    sealed class FixedPermissionAuthorizer(bool allowed) : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(allowed);
    }

    sealed class FixedScopedGrantAuthorizer(AccessGrantScope[] allowedScopes)
        : IAccessGrantScopePermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAtAnyScopeAsync(Uuid tenantId, Uuid userId,
            Uuid memberId, IReadOnlyCollection<AccessGrantScope> scopes, string permission,
            CancellationToken ct = default) =>
            ValueTask.FromResult(scopes.Any(allowedScopes.Contains));

        public ValueTask<bool> IsAllowedAtAnyApplicationInventoryScopeAsync(Uuid tenantId,
            Uuid userId, Uuid memberId, string permission, CancellationToken ct = default) =>
            ValueTask.FromResult(allowedScopes.Any(scope =>
                scope.Kind == AccessGrantScopeKind.Organization && scope.Id == tenantId ||
                scope.Kind is AccessGrantScopeKind.Application or
                    AccessGrantScopeKind.SystemInstance));
    }
}
