using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>Verifies the creator before a self-service organization is registered.</summary>
sealed class RegisterTenantAuthorizer(PlatformOperatorAuthority operators,
    IEmailAddressDirectoryReader emails) : IRequestAuthorizer<RegisterTenant>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<RegisterTenant> context,
        CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Organization creation requires a Bdgrz user identity."));

        // Local developer authentication retains legacy registration for existing fixtures.
        if (operators.DeveloperAuthentication)
            return Result.Success;

        string? cursor = null;
        do
        {
            var page = await emails.ListAsync(userId, 50, cursor, ct).ConfigureAwait(false);
            if (page.Items.Any(address => address.UserId == userId && address.Verified))
                return Result.Success;
            cursor = page.NextCursor;
        } while (cursor is not null);

        return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Verify an email address you own before creating an organization."));
    }
}
