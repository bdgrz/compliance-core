using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Tenants.Models;
using Badger.Execution;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Handlers;

public sealed class RegisterTenantHandler(IAggregateExecutor executor, PlatformOperatorAuthority operators)
    : IRequestHandler<RegisterTenant, PortiaCreateOutcome<TenantRegistration>>
{
    public async ValueTask<Result<PortiaCreateOutcome<TenantRegistration>>> HandleAsync(
        IRequestContext<RegisterTenant> context,
        CancellationToken ct)
    {
        if (context.Request.TenantId == Uuid.Empty)
            return Result<PortiaCreateOutcome<TenantRegistration>>.Failure(new RequestError(
                RequestErrorKind.Validation, "A stable tenant identity is required for organization creation."));
        // RegisterTenantAuthorizer guarantees this before the handler ever runs.
        var ownerUserId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException(
                "RegisterTenantAuthorizer must reject requests without a Bdgrz user identity.");

        if (string.IsNullOrWhiteSpace(context.Request.LegalName) && !operators.DeveloperAuthentication)
            return Result<PortiaCreateOutcome<TenantRegistration>>.Failure(new RequestError(
                RequestErrorKind.Validation, "A legal name is required."));
        if (context.Request.FirstAdministratorEmail is not null)
            return Result<PortiaCreateOutcome<TenantRegistration>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                "First administrator invitations are not supported for self-service creation."));

        var created = false;
        var result = await executor.ExecuteAsync(
            new Tenant(context.Request.TenantId),
            tenant =>
            {
                created = !tenant.IsRegistered;
                return AggregateOutcome.CommitOnSuccess(
                    tenant.Register(ownerUserId, context.Request.Name, context.Request.Slug,
                        context.Request.LegalName, context.Request.FirstAdministratorEmail,
                        creatorIsAdministrator: true));
            }, context, ct).ConfigureAwait(false);
        return PortiaCreateOutcomes.From(result, created);
    }
}
