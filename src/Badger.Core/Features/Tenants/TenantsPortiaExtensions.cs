using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Projections;
using Badger.Features.Tenants.Projectors;
using Badger.Features.Tenants.Reactors;
using Badger.Features.Tenants.Rules;
using Badger.Features.Tenants.Services;
using Cntryl.Portia;

namespace Badger.Features.Tenants;

/// <summary>Registers the tenant request and worker components owned by Core.</summary>
public static class TenantsPortiaExtensions
{
    public static PortiaBuilder AddTenantsFeature(this PortiaBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .AddRequestHandler<RegisterTenantHandler>()
            .AddRequestAuthorizer<RegisterTenantAuthorizer>()
            .AddRequestHandler<GrantPlatformOperatorHandler>()
            .AddRequestHandler<RevokePlatformOperatorHandler>()
            .AddRequestHandler<DesignatePlatformPrimaryHandler>()
            .AddRequestHandler<ReleasePlatformPrimaryHandler>()
            .AddRequestHandler<GetPlatformOperatorStateHandler>()
            .AddRequestHandler<ListPlatformOperatorsHandler>()
            .AddRequestHandler<SuspendTenantHandler>()
            .AddRequestHandler<ReactivateTenantHandler>()
            .AddRequestHandler<OffboardTenantHandler>()
            .AddRequestHandler<InviteTenantMemberHandler>()
            .AddRequestHandler<InviteOrganizationMemberHandler>()
            .AddRequestHandler<InviteGuestConsultantHandler>()
            .AddRequestHandler<ListTenantInvitationsHandler>()
            .AddRequestHandler<AcceptTenantInvitationHandler>()
            .AddRequestHandler<SendTenantInvitationHandler>()
            .AddRequestHandler<RecordTenantInvitationDeliverySentHandler>()
            .AddRequestHandler<RecordTenantInvitationDeliveryFailedHandler>()
            .AddRequestHandler<RecordTenantInvitationDeliveryUnknownHandler>()
            .AddRequestAuthorizer<TenantInvitationDeliveryReceiverAuthorizer>()
            .AddRequestHandler<GetTenantHandler>()
            .AddRequestAuthorizer<GetTenantAuthorizer>()
            .AddRequestHandler<GetTenantProvisioningStatusHandler>()
            .AddRequestAuthorizer<GetTenantProvisioningStatusAuthorizer>()
            .AddRequestHandler<ListTenantsHandler>()
            .AddRequestHandler<ListTenantMembersHandler>()
            .AddRequestHandler<ChangeTenantSlugHandler>()
            .AddRequestAuthorizer<PlatformOperatorOrTenantAdminAuthorizer>()
            .AddRequestHandler<ResolveMyTenantSlugHandler>()
            .AddRequestAuthorizer<ResolveMyTenantSlugAuthorizer>()
            .AddRequestAuthorizer<AcceptTenantInvitationAuthorizer>()
            .AddRequestHandler<ActivateTenantHandler>()
            .AddRequestAuthorizer<ActivateTenantAuthorizer>()
            .AddRequestAuthorizer<PlatformOperatorAuthorizer>()
            .AddRequestAuthorizer<ListTenantMembersAuthorizer>()
            .AddRequestHandler<ListMyTenantsHandler>()
            .AddRequestAuthorizer<ListMyTenantsAuthorizer>()
            .AddRequestGuard<RegisterTenantSlugAvailabilityGuard>()
            .AddRequestHandler<RegisterTenantSlugHandler>()
            .AddRequestHandler<ConfirmTenantSlugHandler>()
            .AddRequestHandler<RejectTenantSlugHandler>()
            .AddRequestHandler<RequestTenantSlugSurrenderHandler>()
            .AddRequestHandler<SurrenderTenantSlugHandler>()
            .AddRequestHandler<ConfirmTenantSlugSurrenderHandler>()
            .AddRequestHandler<RejectTenantSlugSurrenderHandler>()
            .AddRequestAuthorizer<TenantLifecycleReactionAuthorizer>()
            .AddReactor<TenantRegistrationReactor>("TenantRegistration", EventStreamPattern.ForPattern("bdgrz", "tenants"))
            .AddReactor<TenantInvitationReactor>(TenantInvitationReactor.WorkloadName, EventStreamPattern.ForTenant("tenant-invitations"), options =>
            {
                options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
            })
            .AddReactor<TenantInvitationDeliveryProcessReactor>("TenantInvitationDeliveryProcessV1", EventStreamPattern.ForTenant("tenant-invitations"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<TenantSlugActivationReactor>("TenantSlugActivationV1", EventStreamPattern.ForPattern("bdgrz", "tenants"), options =>
            {
                options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
            })
            .AddReactor<TenantSelfServiceActivationReactor>("TenantSelfServiceActivationV2", EventStreamPattern.ForTenant("primary-org-admins"), options =>
            {
                options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
            })
            .AddReactor<TenantSlugReactor>("TenantSlug", EventStreamPattern.ForPattern("bdgrz", "tenant-slugs"))
            .AddProjector<TenantDirectoryProjector, ITenantDirectoryProjection>(new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants")))
            .AddProjector<TenantMembershipProjector, ITenantMembershipDirectoryProjection>(new CheckpointIdentity("TenantMembership", EventStreamPattern.ForTenant("rbac-members")))
            .AddProjector<TenantInvitationDirectoryProjector, ITenantInvitationDirectoryProjection>(new CheckpointIdentity("TenantInvitationDirectory", EventStreamPattern.ForTenant("tenant-invitations")))
            .AddProjector<PlatformOperatorDirectoryProjector, IPlatformOperatorDirectoryProjection>(new CheckpointIdentity("PlatformOperatorDirectory", EventStreamPattern.ForPattern("bdgrz", "platform-operators")));
    }
}
