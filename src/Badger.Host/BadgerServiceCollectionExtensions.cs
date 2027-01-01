using Badger.Adapters.Aws;
using Cntryl.Portia.Communications;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Projectors;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Authorizers;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AccessReviews.Handlers;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.AccessReviews.Projectors;
using Badger.Features.AccessReviews.Reactors;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.AccessReviews.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Authorizers;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.AdvisorCollaboration.Handlers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Projections;
using Badger.Features.AdvisorCollaboration.Projectors;
using Badger.Features.AdvisorCollaboration.Reactors;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Authorizers;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Handlers;
using Badger.Features.Applications.History;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Processes;
using Badger.Features.Applications.Projections;
using Badger.Features.Applications.Projectors;
using Badger.Features.Applications.Reactors;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Rules;
using Badger.Features.Applications.Services;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Persistence;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditorRequests.Authorizers;
using Badger.Features.AuditorRequests.Handlers;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Projections;
using Badger.Features.AuditorRequests.Projectors;
using Badger.Features.AuditorRequests.Reactors;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.AuditPackages.Authorizers;
using Badger.Features.AuditPackages.Contracts;
using Badger.Features.AuditPackages.Handlers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Processes;
using Badger.Features.AuditPackages.Projections;
using Badger.Features.AuditPackages.Projectors;
using Badger.Features.AuditPackages.Reactors;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Handlers;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditPopulations.Readers;
using Badger.Features.Boundaries.Contracts;
using Badger.Features.Boundaries.Handlers;
using Badger.Features.Boundaries.History;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Projections;
using Badger.Features.Boundaries.Projectors;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Changes.Authorizers;
using Badger.Features.Changes.Handlers;
using Badger.Features.Changes.Projections;
using Badger.Features.Changes.Projectors;
using Badger.Features.Changes.Reactors;
using Badger.Features.Changes.Readers;
using Badger.Features.Changes.Services;
using Badger.Features.Commitments.Handlers;
using Badger.Features.Commitments.History;
using Badger.Features.Commitments.Projections;
using Badger.Features.Commitments.Projectors;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.Handlers;
using Badger.Features.ControlMappings.Projections;
using Badger.Features.ControlMappings.Projectors;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Handlers;
using Badger.Features.Controls.History;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Projections;
using Badger.Features.Controls.Projectors;
using Badger.Features.Controls.Readers;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Criteria.Contracts;
using Badger.Features.Criteria.Handlers;
using Badger.Features.Criteria.Projections;
using Badger.Features.Criteria.Projectors;
using Badger.Features.Criteria.Readers;
using Badger.Features.Criteria.Services;
using Badger.Features.Evaluations.Handlers;
using Badger.Features.Evaluations.Reactors;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Authorizers;
using Badger.Features.Evidence.Handlers;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Reactors;
using Badger.Features.Evidence.Readers;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Handlers;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Projections;
using Badger.Features.Examinations.Projectors;
using Badger.Features.Examinations.Readers;
using Badger.Features.Examinations.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.Exports.Authorizers;
using Badger.Features.Exports.Commands;
using Badger.Features.Exports.Handlers;
using Badger.Features.Incidents.Handlers;
using Badger.Features.Incidents.Projections;
using Badger.Features.Incidents.Projectors;
using Badger.Features.Incidents.Readers;
using Badger.Features.Incidents.Rules;
using Badger.Features.Incidents.Services;
using Badger.Features.Independence.Contracts;
using Badger.Features.Independence.Services;
using Badger.Features.MethodologyTemplates.Handlers;
using Badger.Features.MethodologyTemplates.Projections;
using Badger.Features.MethodologyTemplates.Projectors;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.MethodologyTemplates.Services;
using Badger.Features.NamedRecords.Authorizers;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Authorizers;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.Handlers;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Projections;
using Badger.Features.Operations.Projectors;
using Badger.Features.Operations.Reactors;
using Badger.Features.Operations.Readers;
using Badger.Features.Operations.Rules;
using Badger.Features.Operations.Services;
using Badger.Features.Policies.Handlers;
using Badger.Features.Policies.Projections;
using Badger.Features.Policies.Projectors;
using Badger.Features.Policies.Readers;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Authorizers;
using Badger.Features.PolicyDistribution.Handlers;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.PolicyDistribution.Projections;
using Badger.Features.PolicyDistribution.Projectors;
using Badger.Features.PolicyDistribution.Reactors;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.History;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Projectors;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.Authorizers;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Projectors;
using Badger.Features.Providers.Reactors;
using Badger.Features.Providers.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Authorizers;
using Badger.Features.Readiness.Handlers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Projections;
using Badger.Features.Readiness.Reactors;
using Badger.Features.Readiness.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Authorizers;
using Badger.Features.Remediation.Handlers;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Reactors;
using Badger.Features.Remediation.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Contracts;
using Badger.Features.Responsibilities.Handlers;
using Badger.Features.Responsibilities.Projectors;
using Badger.Features.Responsibilities.Readers;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Responsibilities.Services;
using Badger.Features.Retention.Authorizers;
using Badger.Features.Retention.Handlers;
using Badger.Features.Retention.Services;
using Badger.Features.Risks.Authorizers;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Projectors;
using Badger.Features.Risks.Reactors;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.Snapshots.Handlers;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Snapshots.Projectors;
using Badger.Features.Snapshots.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Handlers;
using Badger.Features.SystemDescription.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.SystemDescription.Readers;
using Badger.Features.SystemDescription.Services;
using Badger.Features.TechnologyInventory.Authorizers;
using Badger.Features.TechnologyInventory.Contracts;
using Badger.Features.TechnologyInventory.Handlers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.TechnologyInventory.Projections;
using Badger.Features.TechnologyInventory.Projectors;
using Badger.Features.TechnologyInventory.Reactors;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.History;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Projections;
using Badger.Features.Tenants.Projectors;
using Badger.Features.Tenants.Reactors;
using Badger.Features.Tenants.Readers;
using Badger.Features.Tenants.Rules;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Projections;
using Badger.Features.UserIdentities.Projectors;
using Badger.Features.UserIdentities.Reactors;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.History;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Projections;
using Badger.Features.Work.Projectors;
using Badger.Features.Work.Readers;
using Badger.Features.Work.Services;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Handlers;
using Badger.Features.Workforce.Projections;
using Badger.Features.Workforce.Projectors;
using Badger.Features.Workforce.Readers;
using Badger.Features.Workforce.Services;
using Badger.Execution.Persistence;
using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace Badger.Host;

/// <summary>
/// Composes the shared Compliance application for every deployment role.
/// </summary>
public static class BadgerServiceCollectionExtensions
{
    /// <summary>
    /// Registers Compliance components and their Fitz-backed Portia infrastructure.
    /// </summary>
    public static PortiaBuilder AddCompliance(
        this IServiceCollection services,
        IConfiguration configuration,
        bool developerAuthentication = false,
        bool requireRealEmailDelivery = false)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddSingleton(new DeveloperUserRegistration(developerAuthentication));
        services.AddSingleton(PlatformOperatorAuthority.FromConfiguration(configuration, developerAuthentication));
        services.AddScoped<IPlatformOperatorAccess, EventSourcedPlatformOperatorAccess>();
        services.AddScoped<PlatformOperatorOperations>();
        services.AddScoped<PlatformPrimaryOperations>();
        services.AddScoped<PlatformPrimaryParticipant>();
        services.AddScoped<PlatformPrimarySignalIntake>();
        services.AddScoped<FitzPlatformOperatorDirectory>();
        services.AddScoped<IPlatformOperatorDirectoryReader>(provider => provider.GetRequiredService<FitzPlatformOperatorDirectory>());
        services.AddScoped<IPlatformOperatorDirectoryProjection>(provider => provider.GetRequiredService<FitzPlatformOperatorDirectory>());
        var professionalAuthorityTrust = FirmProfessionalAuthorityTrustSettings.FromConfiguration(configuration);
        services.TryAddScoped<IFirmProfessionalDutyAssertionVerifier>(_ =>
            new SignedFirmProfessionalDutyAssertionVerifier(professionalAuthorityTrust));
        services.AddSingleton(ControlDraftDiscardReleaseGate.FromConfiguration(configuration));
        services.AddSingleton(ControlActivationReleaseGate.FromConfiguration(configuration));
        services.AddSingleton(ControlLifecycleReleaseGate.FromConfiguration(configuration));
        services.AddSingleton(ApplicationGovernedDeclarationGate.FromConfiguration(configuration));
        services.AddSingleton(ApplicationGovernedRevisionGate.FromConfiguration(configuration));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ICriteriaCatalog>(CriteriaCatalog.Platform);
        services.AddScoped<ICriteriaExactSourceReader, FitzCriteriaExactSourceReader>();
        services.AddScoped<ICriteriaSourceCutCoverage, FitzCriteriaSourceCutCoverage>();
        services.AddScoped<ICriteriaParticipantCausalOrder, FitzCriteriaParticipantCausalOrder>();
        services.AddScoped<PortiaCriteriaSourceHead>();
        services.AddScoped<ICriteriaFreshEntryHead>(provider => provider.GetRequiredService<PortiaCriteriaSourceHead>());
        services.AddScoped<ICriteriaFreshEditionHead>(provider => provider.GetRequiredService<PortiaCriteriaSourceHead>());
        services.AddScoped<ICriteriaFreshLabelClaimHead>(provider => provider.GetRequiredService<PortiaCriteriaSourceHead>());
        services.AddScoped<ICriteriaPublicationAuthority, SourceCriteriaPublicationAuthority>();
        services.AddScoped<ICriteriaEntryAuthority, SourceCriteriaEntryAuthority>();
        services.AddScoped<IRuntimeCriteriaCatalogReader, FitzRuntimeCriteriaCatalog>();
        services.AddScoped<IRuntimeCriteriaCatalogProjection, FitzRuntimeCriteriaCatalog>();
        services.AddScoped<FitzCriteriaTextOverlayDirectory>();
        services.AddScoped<ICriteriaTextOverlayDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCriteriaTextOverlayDirectory>());
        services.AddScoped<ICriteriaTextOverlayDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzCriteriaTextOverlayDirectory>());
        services.AddScoped<CriteriaTextOverlayReadConsistency>();
        services.AddScoped<ICriteriaTextOverlayReader, FitzCriteriaTextOverlayReader>();
        services.AddSingleton<IReactorPrincipalProvider, ComplianceReactorPrincipalProvider>();
        services.AddSingleton(ArtifactContentStoreOptions.FromConfiguration(configuration));
        services.AddSingleton<IArtifactContentStore, LocalArtifactContentStore>();
        services.AddSingleton<IArtifactInspector, UninspectedArtifactInspector>();
        services.AddScoped<EvidenceIntake>();
        services.AddScoped<EvidenceArtifactStorageReconciler>();
        services.AddScoped<ArtifactRetentionMutation>();
        services.AddScoped<ArtifactRetentionRead>();
        services.AddScoped<AuditPackageSourceBuilder>();
        services.AddScoped<AuditPackageReader>();
        services.AddScoped<AuditPopulationReader>();
        services.AddScoped<AuditPopulationSources>();
        services.AddScoped<AuditPopulationMutations>();
        services.AddScoped<FitzAuditPackageDirectory>();
        services.AddScoped<IAuditPackageDirectoryReader>(provider => provider.GetRequiredService<FitzAuditPackageDirectory>());
        services.AddScoped<IAuditPackageDirectoryProjection>(provider => provider.GetRequiredService<FitzAuditPackageDirectory>());
        services.AddScoped<AuditPackageDirectoryReadConsistency>();
        services.AddScoped<AuditPackageRootOperation>();
        services.AddScoped<AuditPackageSourceVerifier>();
        services.AddScoped<AuditPackageArchiveBuilder>();
        services.AddSingleton<IAuditPackageBuildOutputs, FitzKvAuditPackageBuildOutputs>();
        services.AddSingleton(AuditPackageBuildProcess.Definition());
        services.AddSingleton(AuditPackageDeliveryRecordingProcess.Definition());
        var emailDeliverySettings = EmailChallengeDeliverySettings.FromConfiguration(configuration,
            requireRealEmailDelivery);
        services.AddSingleton(emailDeliverySettings);
        if (emailDeliverySettings.Mode == "ses")
        {
            services.AddBadgerAwsMail(emailDeliverySettings);
        }
        var workDigestDeliverySettings = WorkDigestDeliverySettings.FromConfiguration(configuration,
            requireRealEmailDelivery);
        services.AddSingleton(workDigestDeliverySettings);
        services.AddSingleton<MockWorkDigestDelivery>();
        services.AddSingleton<IWorkDigestDelivery>(provider => emailDeliverySettings.Mode switch
        {
            "smtp" => new SmtpWorkDigestDelivery(emailDeliverySettings),
            "ses" => new PortiaWorkDigestDelivery(provider.GetRequiredService<IMailSender>()),
            _ => provider.GetRequiredService<MockWorkDigestDelivery>(),
        });
        services.AddScoped<WorkDigestContentReader>();
        services.AddScoped<IWorkDigestContentReader>(provider =>
            provider.GetRequiredService<WorkDigestContentReader>());
        services.AddScoped<WorkDigestHistoryReader>();
        services.AddScoped<WorkDigestRetryOperations>();
        services.AddScoped<WorkDigestDispatchProcessor>();
        services.AddScoped<WeeklyWorkDigestProcessor>();
        services.AddScoped<WorkDigestDispatchSweep>();
        services.AddSingleton(EmailChallengeTokenKeys.FromConfiguration(configuration,
            emailDeliverySettings.Mode == "mock"));
        services.AddSingleton<MockEmailChallengeDelivery>();
        services.AddSingleton<IEmailChallengeDelivery>(provider => emailDeliverySettings.Mode switch
        {
            "smtp" => new SmtpEmailChallengeDelivery(emailDeliverySettings),
            "ses" => new PortiaEmailChallengeDelivery(provider.GetRequiredService<IMailSender>()),
            _ => provider.GetRequiredService<MockEmailChallengeDelivery>(),
        });
        services.AddSingleton<MockTenantInvitationDelivery>();
        services.AddSingleton<ITenantInvitationDelivery>(provider => emailDeliverySettings.Mode switch
        {
            "smtp" => new SmtpTenantInvitationDelivery(emailDeliverySettings),
            "ses" => new PortiaTenantInvitationDelivery(provider.GetRequiredService<IMailSender>()),
            _ => provider.GetRequiredService<MockTenantInvitationDelivery>(),
        });
        services.AddScoped<FitzEmailAddressDirectory>();
        services.AddScoped<IEmailAddressDirectoryProjection>(
            provider => provider.GetRequiredService<FitzEmailAddressDirectory>());
        services.AddScoped<IEmailAddressDirectoryReader>(
            provider => provider.GetRequiredService<FitzEmailAddressDirectory>());
        services.AddScoped<FitzUserIdentityDirectory>();
        services.AddScoped<IUserIdentityDirectoryProjection>(
            provider => provider.GetRequiredService<FitzUserIdentityDirectory>());
        services.AddScoped<IUserIdentityDirectoryReader>(
            provider => provider.GetRequiredService<FitzUserIdentityDirectory>());
        services.AddScoped<IUserIdentityDirectoryReadConsistency, IdentityDirectoryReadConsistency>();
        services.AddScoped<FitzPlatformUserDirectory>();
        services.AddScoped<IPlatformUserDirectoryProjection>(
            provider => provider.GetRequiredService<FitzPlatformUserDirectory>());
        services.AddScoped<IPlatformUserDirectoryReader>(
            provider => provider.GetRequiredService<FitzPlatformUserDirectory>());
        services.AddScoped<IUserDisplayNameReader>(
            provider => provider.GetRequiredService<FitzPlatformUserDirectory>());
        services.AddScoped<UserIdentityContinuation>();
        services.AddScoped<TenantInvitationAdmission>();
        services.AddScoped<TenantInvitationMailboxes>();
        services.AddScoped<TenantInvitationDeliverySupport>();
        services.AddSingleton<ITenantInvitationDeliveryStore>(provider =>
            new FitzKvTenantInvitationDeliveryStore(provider.GetRequiredService<IKvClient>()));
        services.AddScoped<CassiePermissionAuthorizer>();
        services.AddScoped<TeamRolePermissionAuthorizer>();
        services.AddScoped<IPermissionProjection>(provider => provider.GetRequiredService<CassiePermissionAuthorizer>());
        services.AddScoped<IPermissionAuthorizer>(provider => provider.GetRequiredService<TeamRolePermissionAuthorizer>());
        services.AddScoped<IMemberAccessReader>(provider => provider.GetRequiredService<TeamRolePermissionAuthorizer>());
        services.AddScoped<IMemberAccessEligibility, EventSourcedMemberAccessEligibility>();
        services.AddScoped<MemberAuthorityCleanup>();
        services.AddScoped<CassieTeamDirectoryReader>();
        services.AddScoped<ITeamDirectoryProjection>(provider => provider.GetRequiredService<CassieTeamDirectoryReader>());
        services.AddScoped<ITeamDirectoryReader>(provider => provider.GetRequiredService<CassieTeamDirectoryReader>());
        services.AddScoped<CassieTeamMemberDirectoryReader>();
        services.AddScoped<ITeamMemberDirectoryProjection>(
            provider => provider.GetRequiredService<CassieTeamMemberDirectoryReader>());
        services.AddScoped<ITeamMemberDirectoryReader>(
            provider => provider.GetRequiredService<CassieTeamMemberDirectoryReader>());
        services.AddScoped<FitzTenantDirectoryReader>();
        services.AddScoped<ITenantDirectoryProjection>(provider => provider.GetRequiredService<FitzTenantDirectoryReader>());
        services.AddScoped<ITenantDirectoryReader>(provider => provider.GetRequiredService<FitzTenantDirectoryReader>());
        services.AddScoped<ITenantActivity, EventSourcedTenantActivity>();
        services.AddScoped<FitzTenantMembershipDirectoryReader>();
        services.AddScoped<ITenantMembershipDirectoryProjection>(
            provider => provider.GetRequiredService<FitzTenantMembershipDirectoryReader>());
        services.AddScoped<ITenantMembershipDirectoryReader>(
            provider => provider.GetRequiredService<FitzTenantMembershipDirectoryReader>());
        services.AddScoped<FitzTenantInvitationDirectory>();
        services.AddScoped<ITenantInvitationDirectoryProjection>(
            provider => provider.GetRequiredService<FitzTenantInvitationDirectory>());
        services.AddScoped<ITenantInvitationDirectoryReader>(
            provider => provider.GetRequiredService<FitzTenantInvitationDirectory>());
        services.AddScoped<ProgramReader>();
        services.AddScoped<ProgramOperations>();
        services.AddScoped<ProgramNamedOperations>();
        services.AddScoped<CassieProgramDirectory>();
        services.AddScoped<Badger.Features.Programs.Services.ProgramApplicationAdmission>();
        services.AddScoped<ProgramDirectoryReadConsistency>();
        services.AddScoped<FitzApplicationDirectory>();
        services.AddScoped<IApplicationDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzApplicationDirectory>());
        services.AddScoped<IApplicationDirectoryReader>(provider =>
            provider.GetRequiredService<FitzApplicationDirectory>());
        services.AddScoped<FitzApplicationImportDirectory>();
        services.AddScoped<IApplicationImportDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzApplicationImportDirectory>());
        services.AddScoped<IApplicationImportDirectoryReader>(provider =>
            provider.GetRequiredService<FitzApplicationImportDirectory>());
        services.AddScoped<ApplicationImportReadConsistency>();
        services.AddScoped<ApplicationImportVisibilityReadConsistency>();
        services.AddScoped<FitzAccessReviewScopeDirectory>();
        services.AddScoped<IAccessReviewScopeDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzAccessReviewScopeDirectory>());
        services.AddScoped<IAccessReviewScopeDirectoryReader>(provider =>
            provider.GetRequiredService<FitzAccessReviewScopeDirectory>());
        services.AddScoped<IApplicationInventoryActivity,
            EventSourcedApplicationInventoryActivity>();
        services.AddScoped<IControlApplicabilityReferenceValidator,
            GovernedControlApplicabilityReferenceValidator>();
        services.AddScoped<ApplicationHistoryReadConsistency>();
        services.AddScoped<SystemInstanceReadConsistency>();
        services.AddScoped<LegacySystemInstanceSource>();
        services.AddScoped<FitzApplicationRelationshipDirectory>();
        services.AddScoped<IApplicationRelationshipProjection>(provider =>
            provider.GetRequiredService<FitzApplicationRelationshipDirectory>());
        services.AddScoped<IApplicationRelationshipDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationRelationshipDirectory>());
        services.AddScoped<ApplicationRelationshipReadConsistency>();
        services.AddScoped<FitzApplicationIncomingRelationshipDirectory>();
        services.AddScoped<IApplicationIncomingRelationshipProjection>(provider =>
            provider.GetRequiredService<FitzApplicationIncomingRelationshipDirectory>());
        services.AddScoped<IApplicationIncomingRelationshipDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationIncomingRelationshipDirectory>());
        services.AddScoped<ApplicationIncomingRelationshipReadConsistency>();
        services.AddScoped<PreviewApplicationChangeHandler>();
        services.AddScoped<IApplicationChangeImpactReader>(provider =>
            provider.GetRequiredService<PreviewApplicationChangeHandler>());
        services.AddScoped<IApplicationImportRetirementImpactReader>(provider =>
            provider.GetRequiredService<PreviewApplicationChangeHandler>());
        services.AddScoped<FitzApplicationBoundaryReferenceDirectory>();
        services.AddScoped<IApplicationBoundaryReferenceProjection>(provider =>
            provider.GetRequiredService<FitzApplicationBoundaryReferenceDirectory>());
        services.AddScoped<IApplicationBoundaryReferenceDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationBoundaryReferenceDirectory>());
        services.AddScoped<ApplicationBoundaryReferenceReadConsistency>();
        services.AddScoped<FitzApplicationControlDraftReferenceDirectory>();
        services.AddScoped<IApplicationControlDraftReferenceProjection>(provider =>
            provider.GetRequiredService<FitzApplicationControlDraftReferenceDirectory>());
        services.AddScoped<IApplicationControlDraftReferenceDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationControlDraftReferenceDirectory>());
        services.AddScoped<ApplicationControlDraftReferenceReadConsistency>();
        services.AddScoped<FitzApplicationControlVersionReferenceDirectory>();
        services.AddScoped<IApplicationControlVersionReferenceProjection>(provider =>
            provider.GetRequiredService<FitzApplicationControlVersionReferenceDirectory>());
        services.AddScoped<IApplicationControlVersionReferenceDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationControlVersionReferenceDirectory>());
        services.AddScoped<ApplicationControlVersionReferenceReadConsistency>();
        services.AddScoped<FitzApplicationPolicyReferenceDirectory>();
        services.AddScoped<IApplicationPolicyReferenceProjection>(provider =>
            provider.GetRequiredService<FitzApplicationPolicyReferenceDirectory>());
        services.AddScoped<IApplicationPolicyReferenceDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationPolicyReferenceDirectory>());
        services.AddScoped<ApplicationPolicyReferenceReadConsistency>();
        services.AddScoped<FitzApplicationEvidenceSourceReferenceDirectory>();
        services.AddScoped<IApplicationEvidenceSourceReferenceProjection>(provider =>
            provider.GetRequiredService<FitzApplicationEvidenceSourceReferenceDirectory>());
        services.AddScoped<IApplicationEvidenceSourceReferenceDirectory>(provider =>
            provider.GetRequiredService<FitzApplicationEvidenceSourceReferenceDirectory>());
        services.AddScoped<ApplicationEvidenceSourceReferenceReadConsistency>();
        services.AddScoped<IApplicationEvidenceSourceAccess, ApplicationEvidenceSourceAccess>();
        services.AddScoped<IProgramDirectoryProjection>(
            provider => provider.GetRequiredService<CassieProgramDirectory>());
        services.AddScoped<IProgramDirectoryReader>(
            provider => provider.GetRequiredService<CassieProgramDirectory>());
        services.AddScoped<ProgramHistoryReadConsistency>();
        services.AddScoped<ProgramSetupWorkReadConsistency>();
        services.AddScoped<ControlReader>();
        services.AddScoped<ControlOperations>();
        services.AddScoped<FitzControlDraftDirectoryV2>();
        services.AddScoped<IControlDraftDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzControlDraftDirectoryV2>());
        services.AddScoped<IControlDraftDirectoryReader>(provider =>
            provider.GetRequiredService<FitzControlDraftDirectoryV2>());
        services.AddScoped<ControlDraftReadConsistency>();
        services.AddScoped<ControlDraftListReadConsistency>();
        services.AddScoped<FitzControlDraftHistoryDirectoryV1>();
        services.AddScoped<IControlDraftHistoryDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzControlDraftHistoryDirectoryV1>());
        services.AddScoped<IControlDraftHistoryDirectoryReader>(provider =>
            provider.GetRequiredService<FitzControlDraftHistoryDirectoryV1>());
        services.AddScoped<ControlDraftHistoryReadConsistency>();
        services.AddScoped<CommitmentReader>();
        services.AddScoped<CommitmentOperations>();
        services.AddScoped<FitzCommitmentDraftDirectory>();
        services.AddScoped<ICommitmentDraftDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzCommitmentDraftDirectory>());
        services.AddScoped<ICommitmentDraftDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCommitmentDraftDirectory>());
        services.AddScoped<CommitmentDraftReadConsistency>();
        services.AddScoped<CommitmentDraftListReadConsistency>();
        services.AddScoped<FitzCommitmentDraftHistoryDirectoryV1>();
        services.AddScoped<ICommitmentDraftHistoryDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzCommitmentDraftHistoryDirectoryV1>());
        services.AddScoped<ICommitmentDraftHistoryDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCommitmentDraftHistoryDirectoryV1>());
        services.AddScoped<CommitmentDraftHistoryReadConsistency>();
        services.AddScoped<CommitmentVersionReadConsistency>();
        services.AddScoped<CommitmentImpactService>();
        services.AddScoped<ICommitmentReferenceReader, EventSourcedCommitmentReferenceReader>();
        services.AddScoped<PolicyReader>();
        services.AddScoped<PolicyOperations>();
        services.AddScoped<FitzPolicyDirectory>();
        services.AddScoped<IPolicyDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzPolicyDirectory>());
        services.AddScoped<IPolicyDirectoryReader>(provider =>
            provider.GetRequiredService<FitzPolicyDirectory>());
        services.AddScoped<PolicyDirectoryReadConsistency>();
        services.AddScoped<FitzPolicyDecisionWorkItemDirectory>();
        services.AddScoped<IPolicyDecisionWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzPolicyDecisionWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzPolicyDecisionWorkItemDirectory>());
        services.AddScoped<FitzPolicyCampaignWorkItemDirectory>();
        services.AddScoped<IPolicyCampaignWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzPolicyCampaignWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzPolicyCampaignWorkItemDirectory>());
        services.AddScoped<FitzBoundaryDecisionWorkItemDirectory>();
        services.AddScoped<IBoundaryDecisionWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzBoundaryDecisionWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzBoundaryDecisionWorkItemDirectory>());
        services.AddScoped<FitzCommitmentDecisionWorkItemDirectory>();
        services.AddScoped<ICommitmentDecisionWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzCommitmentDecisionWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCommitmentDecisionWorkItemDirectory>());
        services.AddScoped<FitzControlDecisionWorkItemDirectory>();
        services.AddScoped<IControlDecisionWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzControlDecisionWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzControlDecisionWorkItemDirectory>());
        services.AddScoped<PolicyImpactService>();
        services.AddScoped<FitzCampaignDirectory>();
        services.AddScoped<ICampaignDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzCampaignDirectory>());
        services.AddScoped<ICampaignDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCampaignDirectory>());
        services.AddScoped<CampaignDirectoryReadConsistency>();
        services.AddScoped<CassiePersonDirectory>();
        services.AddScoped<IPersonMemberDisplayReader>(
            provider => provider.GetRequiredService<CassiePersonDirectory>());
        services.AddScoped<IPersonDirectoryProjection>(provider =>
            provider.GetRequiredService<CassiePersonDirectory>());
        services.AddScoped<IPersonDirectoryReader>(provider =>
            provider.GetRequiredService<CassiePersonDirectory>());
        services.AddScoped<CassieWorkRelationshipDirectory>();
        services.AddScoped<IWorkRelationshipDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieWorkRelationshipDirectory>());
        services.AddScoped<IWorkRelationshipDirectoryReader>(provider =>
            provider.GetRequiredService<CassieWorkRelationshipDirectory>());
        services.AddScoped<FitzTechnologyInventoryDirectory>();
        services.AddScoped<ITechnologyInventoryProjection>(provider =>
            provider.GetRequiredService<FitzTechnologyInventoryDirectory>());
        services.AddScoped<ITechnologyInventoryReader>(provider =>
            provider.GetRequiredService<FitzTechnologyInventoryDirectory>());
        services.AddScoped<ProviderReferences>();
        services.AddScoped<ProviderSource>();
        services.AddScoped<ProviderGapReader>();
        services.AddScoped<FitzProviderDirectory>();
        services.AddScoped<IProviderProjection>(provider => provider.GetRequiredService<FitzProviderDirectory>());
        services.AddScoped<IProviderReader>(provider => provider.GetRequiredService<FitzProviderDirectory>());
        services.AddScoped<ProviderReadConsistency>();
        services.AddScoped<ProviderChangeImpactService>();
        services.AddScoped<AssuranceReferences>();
        services.AddScoped<AssuranceDisclosure>();
        services.AddScoped<FitzAssuranceDirectory>();
        services.AddScoped<IAssuranceProjection>(provider => provider.GetRequiredService<FitzAssuranceDirectory>());
        services.AddScoped<IAssuranceReader>(provider => provider.GetRequiredService<FitzAssuranceDirectory>());
        services.AddScoped<AssuranceReadConsistency>();
        services.AddScoped<AssuranceHistoryReader>();
        services.AddScoped<TechnologyInventoryReadConsistency>();
        services.AddScoped<FitzInventoryRegisterDirectory>();
        services.AddScoped<IInventoryRegisterProjection>(provider =>
            provider.GetRequiredService<FitzInventoryRegisterDirectory>());
        services.AddScoped<IInventoryRegisterReader>(provider =>
            provider.GetRequiredService<FitzInventoryRegisterDirectory>());
        services.AddScoped<InventoryRegisterReadConsistency>();
        services.AddScoped<TechnologyInventoryReferences>();
        services.AddScoped<ITechnologyInventoryActivity>(provider =>
            provider.GetRequiredService<TechnologyInventoryReferences>());
        services.AddScoped<PersonReadConsistency>();
        services.AddScoped<PersonReader>();
        services.AddScoped<PersonOperations>();
        services.AddScoped<WorkRelationshipReadConsistency>();
        services.AddScoped<WorkRelationshipSponsorship>();
        services.AddScoped<CassieWorkforceObservationDirectory>();
        services.AddScoped<IWorkforceObservationProjection>(provider =>
            provider.GetRequiredService<CassieWorkforceObservationDirectory>());
        services.AddScoped<IWorkforceObservationDirectoryReader>(provider =>
            provider.GetRequiredService<CassieWorkforceObservationDirectory>());
        services.AddScoped<WorkforceObservationReadConsistency>();
        services.AddScoped<CassieWorkforceObservationResolutionDirectory>();
        services.AddScoped<IWorkforceObservationResolutionProjection>(provider =>
            provider.GetRequiredService<CassieWorkforceObservationResolutionDirectory>());
        services.AddScoped<IWorkforceObservationResolutionReader>(provider =>
            provider.GetRequiredService<CassieWorkforceObservationResolutionDirectory>());
        services.AddScoped<WorkforceObservationResolutions>();
        services.AddScoped<CassieWorkforceSourceDirectory>();
        services.AddScoped<IWorkforceSourceDirectoryReader>(provider =>
            provider.GetRequiredService<CassieWorkforceSourceDirectory>());
        services.AddScoped<IWorkforceSourceProjection>(provider =>
            provider.GetRequiredService<CassieWorkforceSourceDirectory>());
        services.AddScoped<WorkforceSourceReadConsistency>();
        services.AddScoped<WorkforceSourceTargets>();
        services.AddScoped<WorkforceRosterReconciler>();
        services.AddScoped<CassieServiceIdentityDirectory>();
        services.AddScoped<IServiceIdentityDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieServiceIdentityDirectory>());
        services.AddScoped<IServiceIdentityDirectoryReader>(provider =>
            provider.GetRequiredService<CassieServiceIdentityDirectory>());
        services.AddScoped<ServiceIdentityReadConsistency>();
        services.AddScoped<ServiceIdentityOwnership>();
        services.AddScoped<RiskDraftReader>();
        services.AddScoped<RiskDraftOperations>();
        services.AddScoped<RiskEvaluationReader>();
        services.AddScoped<RiskEvaluationOperations>();
        services.AddScoped<FitzRiskDraftDirectory>();
        services.AddScoped<IRiskDraftDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzRiskDraftDirectory>());
        services.AddScoped<IRiskDraftDirectoryReader>(provider =>
            provider.GetRequiredService<FitzRiskDraftDirectory>());
        services.AddScoped<RiskDraftReadConsistency>();
        services.AddScoped<RiskDraftListReadConsistency>();
        services.AddScoped<FitzRiskDraftHistoryDirectoryV1>();
        services.AddScoped<IRiskDraftHistoryDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzRiskDraftHistoryDirectoryV1>());
        services.AddScoped<IRiskDraftHistoryDirectoryReader>(provider =>
            provider.GetRequiredService<FitzRiskDraftHistoryDirectoryV1>());
        services.AddScoped<RiskDraftHistoryReadConsistency>();
        services.AddScoped<FitzRiskEvaluationDirectory>();
        services.AddScoped<IRiskEvaluationDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzRiskEvaluationDirectory>());
        services.AddScoped<IRiskEvaluationDirectoryReader>(provider =>
            provider.GetRequiredService<FitzRiskEvaluationDirectory>());
        services.AddScoped<RiskEvaluationReadConsistency>();
        services.AddScoped<RiskAcceptanceWorkItemDirectory>();
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<RiskAcceptanceWorkItemDirectory>());
        services.AddScoped<FitzControlMappingDirectoryV1>();
        services.AddScoped<IControlMappingDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzControlMappingDirectoryV1>());
        services.AddScoped<IControlMappingDirectoryReader>(provider =>
            provider.GetRequiredService<FitzControlMappingDirectoryV1>());
        services.AddScoped<FitzCriterionApplicabilityDirectoryV1>();
        services.AddScoped<ICriterionApplicabilityDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzCriterionApplicabilityDirectoryV1>());
        services.AddScoped<ICriterionApplicabilityDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCriterionApplicabilityDirectoryV1>());
        services.AddScoped<CriteriaCoverageReadConsistency>();
        services.AddScoped<ProductClientServiceReader>();
        services.AddScoped<ProductClientServiceOperations>();
        services.AddScoped<CassieClientServiceDirectory>();
        services.AddScoped<IClientServiceDirectoryProjection>(
            provider => provider.GetRequiredService<CassieClientServiceDirectory>());
        services.AddScoped<IClientServiceDirectoryReader>(
            provider => provider.GetRequiredService<CassieClientServiceDirectory>());
        services.AddScoped<ClientServiceHistoryReadConsistency>();
        services.AddScoped<IClientServiceActivity, EventSourcedClientServiceActivity>();
        services.AddScoped<BoundaryReader>();
        services.AddScoped<BoundaryOperations>();
        services.AddScoped<CassieBoundaryDirectory>();
        services.AddScoped<IBoundaryDirectoryProjection>(
            provider => provider.GetRequiredService<CassieBoundaryDirectory>());
        services.AddScoped<IBoundaryDirectoryReader>(
            provider => provider.GetRequiredService<CassieBoundaryDirectory>());
        services.AddScoped<FitzEvidenceWorkItemDirectory>();
        services.AddScoped<IEvidenceWorkItemProjection>(
            provider => provider.GetRequiredService<FitzEvidenceWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzEvidenceWorkItemDirectory>());
        services.AddScoped<CassieFindingClosureWorkItemDirectory>();
        services.AddScoped<IFindingClosureWorkItemProjection>(
            provider => provider.GetRequiredService<CassieFindingClosureWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<CassieFindingClosureWorkItemDirectory>());
        services.AddScoped<CassieCorrectiveActionWorkItemDirectory>();
        services.AddScoped<ICorrectiveActionWorkItemProjection>(
            provider => provider.GetRequiredService<CassieCorrectiveActionWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<CassieCorrectiveActionWorkItemDirectory>());
        services.AddScoped<FitzControlEvaluationWorkItemDirectory>();
        services.AddScoped<IControlEvaluationWorkItemProjection>(
            provider => provider.GetRequiredService<FitzControlEvaluationWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzControlEvaluationWorkItemDirectory>());
        services.AddScoped<FitzControlOperatingPlanWorkItemDirectory>();
        services.AddScoped<IControlOperatingPlanWorkItemProjection>(
            provider => provider.GetRequiredService<FitzControlOperatingPlanWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzControlOperatingPlanWorkItemDirectory>());
        services.AddScoped<FitzControlOccurrenceWorkItemDirectory>();
        services.AddScoped<IControlOccurrenceWorkItemProjection>(
            provider => provider.GetRequiredService<FitzControlOccurrenceWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzControlOccurrenceWorkItemDirectory>());
        services.AddScoped<FitzControlMappingWorkItemDirectory>();
        services.AddScoped<IControlCriterionMappingWorkItemProjection>(
            provider => provider.GetRequiredService<FitzControlMappingWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzControlMappingWorkItemDirectory>());
        services.AddScoped<FitzCriterionApplicabilityWorkItemDirectory>();
        services.AddScoped<ICriterionApplicabilityWorkItemProjection>(
            provider => provider.GetRequiredService<FitzCriterionApplicabilityWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(
            provider => provider.GetRequiredService<FitzCriterionApplicabilityWorkItemDirectory>());
        services.AddScoped<CassieSnapshotDirectory>();
        services.AddScoped<ISnapshotDirectoryProjection>(
            provider => provider.GetRequiredService<CassieSnapshotDirectory>());
        services.AddScoped<ISnapshotDirectoryReader>(
            provider => provider.GetRequiredService<CassieSnapshotDirectory>());
        services.AddScoped<ScopeSnapshotFreezer>();
        services.AddScoped<FitzAccessPopulationDirectory>();
        services.AddScoped<IAccessPopulationDirectoryProjection>(
            provider => provider.GetRequiredService<FitzAccessPopulationDirectory>());
        services.AddScoped<IAccessPopulationDirectoryReader>(
            provider => provider.GetRequiredService<FitzAccessPopulationDirectory>());
        services.AddScoped<ApplicationAccessPopulationReadConsistency>();
        services.AddScoped<AccessExpectationsReader>();
        services.AddScoped<FitzAccessReviewCampaignImpactDirectory>();
        services.AddScoped<IAccessReviewCampaignImpactProjection>(
            provider => provider.GetRequiredService<FitzAccessReviewCampaignImpactDirectory>());
        services.AddScoped<IAccessReviewCampaignImpactDirectoryReader>(
            provider => provider.GetRequiredService<FitzAccessReviewCampaignImpactDirectory>());
        services.AddScoped<ApplicationReviewCampaignReadConsistency>();
        services.AddScoped<FitzAccessReviewCampaignDirectory>();
        services.AddScoped<IAccessReviewCampaignDirectoryProjection>(
            provider => provider.GetRequiredService<FitzAccessReviewCampaignDirectory>());
        services.AddScoped<IAccessReviewCampaignDirectoryReader>(
            provider => provider.GetRequiredService<FitzAccessReviewCampaignDirectory>());
        services.AddScoped<FitzAccessReviewCampaignWorkItemDirectory>();
        services.AddScoped<IAccessReviewCampaignWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzAccessReviewCampaignWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzAccessReviewCampaignWorkItemDirectory>());
        services.AddScoped<IAccessReviewSources, GovernedAccessReviewSources>();
        services.AddScoped<AccessReviewQueueEligibility>();
        services.AddScoped<CassiePopulationSnapshotDirectory>();
        services.AddScoped<IPopulationSnapshotDirectoryProjection>(
            provider => provider.GetRequiredService<CassiePopulationSnapshotDirectory>());
        services.AddScoped<IPopulationSnapshotDirectoryReader>(
            provider => provider.GetRequiredService<CassiePopulationSnapshotDirectory>());
        services.AddScoped<PopulationSnapshotDirectoryReadConsistency>();
        services.AddScoped<PopulationSnapshotFreezer>();
        services.TryAddSingleton(TenantActivationPolicy.Default);
        services.AddScoped<TenantManagerGuardBootstrap>();
        services.AddScoped<TenantManagerGuardLoader>();
        services.AddScoped<NamedRecordAdmission>();
        services.AddScoped<NamedRecordReceivers>();
        services.AddScoped<NamedRecordReactions>();
        services.AddScoped<ReceiverAppend>();
        services.AddScoped<AdministratorTransitionAdmission>();
        services.AddScoped<AdministratorReceiverSupport>();
        services.AddScoped<IdentityRecoveryReceiverSupport>();
        services.AddScoped<WorkforceRosterSnapshotter>();
        services.AddScoped<BoundaryHistoryReadConsistency>();
        services.AddScoped<WorkQueueReadConsistency>();
        services.AddScoped<IBoundaryImpactContributor, ProgramBoundaryImpactContributor>();
        services.AddScoped<IBoundaryImpactContributor, ControlBoundaryImpactContributor>();
        services.AddScoped<FitzResponsibilitySetDirectory>();
        services.AddScoped<FitzMemberResponsibilityIndex>();
        services.AddScoped<IMemberResponsibilityIndex>(provider =>
            provider.GetRequiredService<FitzMemberResponsibilityIndex>());
        services.AddScoped<IMemberResponsibilityProjection>(provider =>
            provider.GetRequiredService<FitzMemberResponsibilityIndex>());
        services.AddScoped<IResponsibilitySetDirectory>(provider =>
            provider.GetRequiredService<FitzResponsibilitySetDirectory>());
        services.AddScoped<IResponsibilitySetProjection>(provider =>
            provider.GetRequiredService<FitzResponsibilitySetDirectory>());
        services.AddScoped<FitzAccessGrantDirectory>();
        services.AddScoped<IAccessGrantProposalValidator, AccessGrantProposalValidator>();
        services.AddScoped<IAccessGrantDirectory>(provider =>
            provider.GetRequiredService<FitzAccessGrantDirectory>());
        services.AddScoped<IAccessGrantProjection>(provider =>
            provider.GetRequiredService<FitzAccessGrantDirectory>());
        services.AddScoped<IAccessGrantPermissionAuthorizer>(provider =>
            provider.GetRequiredService<TeamRolePermissionAuthorizer>());
        services.AddScoped<IAccessGrantScopePermissionAuthorizer>(provider =>
            provider.GetRequiredService<TeamRolePermissionAuthorizer>());
        services.AddScoped<IAccessGrantRolePermissionAuthorizer>(provider =>
            provider.GetRequiredService<TeamRolePermissionAuthorizer>());
        services.AddScoped<RestrictedApplicationVisibility>();
        services.AddScoped<TechnologyInventoryRestrictedVisibility>();
        services.AddScoped<OperatingAuthority>();
        services.AddScoped<ManagementExecutiveAuthority>();
        services.AddScoped<ProgramRolloverApproverAuthority>();
        services.AddScoped<ClientManagementIndependenceGuard>();
        services.AddScoped<ClientCompartmentIndependenceGuard>();
        services.AddScoped<ProfessionalAdvisoryReadAccess>();
        services.AddScoped<IAdvisorSharedSourceAuthorization>(provider =>
            provider.GetRequiredService<ProfessionalAdvisoryReadAccess>());
        services.AddScoped<IAdvisorHandoffListAccess>(provider =>
            provider.GetRequiredService<ProfessionalAdvisoryReadAccess>());
        services.AddScoped<PolicyAcknowledgementRecorderGuard>();
        services.AddScoped<LegacyWorkAssignmentHistory>();
        services.AddScoped<WorkAssignmentReader>();
        services.AddScoped<WorkAssignmentAuthorization>();
        services.AddScoped<WorkAssignmentOperations>();
        services.AddScoped<WorkQueueReader>();
        services.AddScoped<FindingReader>();
        services.AddScoped<WeeklyWorkDigestRecipientResolver>();
        services.AddScoped<WeeklyDigestOperations>();
        services.AddScoped<IWeeklyDigestSchedulePages, FitzKvWeeklyDigestSchedulePages>();
        services.AddScoped<IProgramResourceScopeResolver, ProgramResourceScopeResolver>();
        services.AddScoped<BoundaryResponsibilityScopeValidator>();
        services.AddScoped<ControlResponsibilityScopeValidator>();
        services.AddScoped<CommitmentResponsibilityScopeValidator>();
        services.AddScoped<ControlActivationSource>();
        services.AddScoped<ControlImpactService>();
        services.AddScoped<IControlImpactContributor, ApplicabilityControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, ResponsibilityControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, MappingControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, RiskTreatmentControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, ReadinessControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, EvidenceControlImpactContributor>();
        services.AddScoped<IControlImpactContributor, WorkControlImpactContributor>();
        services.AddScoped<ExaminationEngagementReader>();
        services.AddScoped<ExaminationEngagementOperations>();
        services.AddScoped<FitzExaminationEngagementDirectory>();
        services.AddScoped<IExaminationEngagementDirectoryReader>(provider =>
            provider.GetRequiredService<FitzExaminationEngagementDirectory>());
        services.AddScoped<SignificantChangeReader>();
        services.AddScoped<SignificantChangeOperations>();
        services.AddScoped<SignificantChangeDirectoryReadConsistency>();
        services.AddScoped<FitzSignificantChangeDirectory>();
        services.AddScoped<ISignificantChangeDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzSignificantChangeDirectory>());
        services.AddScoped<ISignificantChangeDirectoryReader>(provider =>
            provider.GetRequiredService<FitzSignificantChangeDirectory>());
        services.AddScoped<IChangeImpactWorkOwnershipReader, AccountableWorkItemOwnershipReader>();
        services.AddScoped<SystemDescriptionReader>();
        services.AddScoped<SystemDescriptionOperations>();
        services.AddScoped<SystemDescriptionSnapshotSources>();
        services.AddScoped<SystemDescriptionSourceResolver>();
        services.AddScoped<SystemDescriptionReadConsistency>();
        services.AddSingleton<ISystemDescriptionExportProcesses, FitzKvSystemDescriptionExportProcesses>();
        services.AddScoped<SystemDescriptionExportProcess>();
        services.AddScoped<ISystemDescriptionDecisionCorrelationReader,
            AggregateSystemDescriptionDecisionCorrelationReader>();
        services.AddScoped<RestrictedComplianceRecordVisibility>();
        services.AddScoped<ComplianceIncidentReader>();
        services.AddScoped<IncidentOperations>();
        services.AddScoped<ComplianceIncidentReadConsistency>();
        services.AddScoped<ComplianceIncidentDirectoryReadConsistency>();
        services.AddScoped<FitzComplianceIncidentDirectory>();
        services.AddScoped<IComplianceIncidentDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzComplianceIncidentDirectory>());
        services.AddScoped<IComplianceIncidentDirectoryReader>(provider =>
            provider.GetRequiredService<FitzComplianceIncidentDirectory>());
        services.AddScoped<IExaminationEngagementDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzExaminationEngagementDirectory>());
        services.AddScoped<ITypeIBaselineSourceContributor, BoundaryTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, CriteriaTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ApplicationTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ReviewedSystemTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, TechnologyComponentTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, InformationAssetTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, DataFlowTypeIBaselineSourceContributor>();
        services.AddScoped<CommitmentTypeIBaselineSourceReader>();
        services.AddScoped<IProviderCsocBaselineReader>(provider =>
            provider.GetRequiredService<CommitmentTypeIBaselineSourceReader>());
        services.AddScoped<ITypeIBaselineSourceContributor, CommitmentTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, SystemRequirementTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ControlTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ControlCriterionMappingTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ControlEvaluationTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, PolicyTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, PolicyCommunicationTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, AccessExpectationsTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, AccessReviewCampaignsTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, RiskTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, ProviderTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, EvidenceGovernanceTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, FindingTypeIBaselineSourceContributor>();
        services.AddScoped<ITypeIBaselineSourceContributor, WorkforceTypeIBaselineSourceContributor>();
        services.AddScoped<TypeIBaselinePreviewReader>();
        services.AddScoped<ITypeIBaselinePreviewReader, PublishedTypeIBaselinePreviewReader>();
        services.AddScoped<PublishedTypeIBaselinePreviewReader>();
        services.AddScoped<TypeIIPeriodCloseHistory>();
        services.AddScoped<TypeIIPeriodCloseSourcePublication>();
        services.AddScoped<ITypeIIPeriodCloseReconciliation, TypeIIPeriodCloseReconciliation>();
        services.AddScoped<ReadinessReader>();
        services.AddScoped<ReadinessVerifier>();
        services.AddScoped<ReadinessDecisionFences>();
        services.AddScoped<ReadinessDecisionAdmission>();
        services.AddScoped<ReadinessDecisionCompleter>();
        services.AddScoped<ReadinessProjectionReadConsistency>();
        services.AddScoped<IApplicationReadinessImpactReader, ApplicationReadinessImpactReader>();
        services.AddScoped<IReadinessSourceReader, DirectoryReadinessSourceReader>();
        services.AddScoped<IResponsibilityScopeValidator, SourceRecordResponsibilityScopeValidator>();
        services.AddScoped<BoundaryImpactService>();
        services.AddScoped<IBoundaryReferenceValidator,
            GovernedBoundaryReferenceValidator>();
        services.AddScoped<CassieRoleDirectoryReader>();
        services.AddScoped<IRoleDirectoryProjection>(provider => provider.GetRequiredService<CassieRoleDirectoryReader>());
        services.AddScoped<IRoleDirectoryReader>(provider => provider.GetRequiredService<CassieRoleDirectoryReader>());
        services.AddScoped<CassieRolePermissionDirectoryReader>();
        services.AddScoped<IRolePermissionDirectoryProjection>(
            provider => provider.GetRequiredService<CassieRolePermissionDirectoryReader>());
        services.AddScoped<IRolePermissionDirectoryReader>(
            provider => provider.GetRequiredService<CassieRolePermissionDirectoryReader>());
        services.AddScoped<CassieRoleTeamDirectoryReader>();
        services.AddScoped<IRoleTeamDirectoryProjection>(provider => provider.GetRequiredService<CassieRoleTeamDirectoryReader>());
        services.AddScoped<IRoleTeamDirectoryReader>(provider => provider.GetRequiredService<CassieRoleTeamDirectoryReader>());
        services.AddScoped<CassieTeamRoleDirectoryReader>();
        services.AddScoped<ITeamRoleDirectoryProjection>(provider => provider.GetRequiredService<CassieTeamRoleDirectoryReader>());
        services.AddScoped<ITeamRoleDirectoryReader>(provider => provider.GetRequiredService<CassieTeamRoleDirectoryReader>());
        services.AddScoped<SeparationOfDutiesWaiverAuthorizer>();
        services.AddScoped<EvidenceRedactionWaiverRead>();
        services.AddScoped<EvidenceRedactionRead>();
        services.AddScoped<EvidenceRedactionSources>();
        services.AddScoped<EvidenceRedactionProofs>();
        services.AddScoped<EvidenceRedactionOperations>();
        services.AddScoped<EvidenceRedactionAccess>();
        services.AddScoped<EvidenceArtifactReadAccess>();
        services.AddScoped<EvidenceArtifactMetadataRead>();
        services.AddScoped<EvidenceSupportTargetSource>();
        services.AddScoped<EvidenceSupportReader>();
        services.AddScoped<EvidenceSupportStatusRead>();
        services.AddScoped<IAdvisorRecordVersionResolver, AdvisorRecordVersionResolver>();
        services.AddScoped<IAdvisorSharedSourceReader, AdvisorSharedSourceReader>();
        services.AddScoped<FitzAdvisorHandoffDirectory>();
        services.AddScoped<IAdvisorHandoffDirectoryReader>(provider =>
            provider.GetRequiredService<FitzAdvisorHandoffDirectory>());
        services.AddScoped<IAdvisorHandoffDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzAdvisorHandoffDirectory>());
        services.AddScoped<AdvisorHandoffListReadConsistency>();
        services.AddScoped<AdvisorHandoffReader>();
        services.AddScoped<AdvisorFeedbackReader>();
        services.AddScoped<AdvisorUnitOperation>();
        services.AddSingleton<IChildMaterializationReceiver, AdvisorFeedbackMaterializationReceiver>();
        services.AddScoped<FitzAdvisorFeedbackWorkItemDirectory>();
        services.AddScoped<IAdvisorFeedbackWorkItemProjection>(provider =>
            provider.GetRequiredService<FitzAdvisorFeedbackWorkItemDirectory>());
        services.AddScoped<IAccountableWorkItemDirectoryReader>(provider =>
            provider.GetRequiredService<FitzAdvisorFeedbackWorkItemDirectory>());
        services.AddScoped<AuditorResponseEvidence>();
        services.AddScoped<DirectoryReevaluationDiscovery>();
        services.AddScoped<ProfessionalDutyAdministrationAuthorizer>();
        services.AddScoped<ProfessionalDutyAuthorityReader>();
        services.AddScoped<ProfessionalDutyReader>();
        services.AddScoped<IndependenceRuleRatificationAuthorizer>();
        services.AddScoped<ProfessionalEngagementPartnerAuthorizer>();
        services.AddScoped<IndependenceRuleCatalogReader>();
        services.AddScoped<IndependenceRuleRatificationReader>();
        services.AddScoped<IndependenceRuleCatalogOperations>();
        services.AddScoped<IndependenceRuleRatificationOperations>();
        services.AddScoped<CurrentRatifiedIndependenceRulesReader>();
        services.TryAddScoped<IServiceEngagementAcceptanceEvidenceReader,
            EventSourcedServiceEngagementAcceptanceEvidenceReader>();
        services.AddSingleton<IImmutableContentStore>(provider =>
            new FitzKvImmutableContentStore(provider.GetRequiredService<IKvClient>()));
        services.AddSingleton(ProtectedResponseKeyRing.FromConfiguration(configuration));
        services.AddSingleton<IProtectedResponseContentStore, AesProtectedResponseContentStore>();
        services.AddScoped<NativeOperationExecutor>();
        services.AddScoped<TenantLifecycleOperations>();
        services.AddScoped<MethodologyTemplateContributionOperations>();
        services.AddScoped<CassieMethodologyTemplateDirectory>();
        services.AddScoped<IMethodologyTemplateDirectoryReader>(provider => provider.GetRequiredService<CassieMethodologyTemplateDirectory>());
        services.AddScoped<IMethodologyTemplateDirectoryProjection>(provider => provider.GetRequiredService<CassieMethodologyTemplateDirectory>());
        services.AddScoped<MethodologyTemplateDirectoryReadConsistency>();
        services.AddScoped<TemplateApplicationReader>()
            .AddScoped<TemplateApplicationOperations>()
            .AddScoped<MethodologyTemplateReader>();
        services.AddScoped<MethodologyTemplateLineReader>();
        services.AddScoped<Badger.Features.Remediation.Readers.WaiverReader>();
        services.AddScoped<MethodologyTemplateOperations>();
        services.AddScoped<MethodologyTemplateContributionReader>();
        services.AddScoped<FollowUpCompletionVerifier>();
        services.AddSingleton<IProcessRecordStore>(provider =>
            new FitzKvProcessRecordStore(provider.GetRequiredService<IKvClient>()));
        services.AddSingleton<ProcessCatalog>(provider =>
            new ProcessCatalog(provider.GetServices<ProcessDefinition>()));
        services.AddScoped<ProcessDriver>();
        services.AddScoped<ProcessRootReaction>();
        // ProcessSweep is a hosted service of the worker roles (AddWorkers); it resumes overdue process records.
        services.AddSingleton(AdministratorTransitionProcess.Definition);
        services.AddSingleton(PlatformPrimarySignalProcess.Definition());
        services.AddSingleton(IdentityRecoveryProcess.Definition);
        services.AddSingleton(EmailChallengeDeliveryProcess.Definition);
        services.AddSingleton<IEmailChallengeDeliveryLedger>(provider =>
            new FitzKvEmailChallengeDeliveryLedger(provider.GetRequiredService<IKvClient>()));
        services.AddScoped<EmailChallengeDeliveryWorker>();
        services.AddSingleton(FirmStaffRegistrationProcess.Definition());
        services.AddScoped<FirmStaffViews>();
        services.AddSingleton(ClientIndependencePreviewProcess.Definition());
        services.AddSingleton(EngagementPersonalDecisionProcess.Definition());
        services.AddScoped<EngagementPersonalDecisionAdmission>();
        services.AddScoped<EngagementPersonalDecisionVerifier>();
        services.AddSingleton(EngagementAcceptanceProcess.Definition());
        services.AddScoped<EngagementAcceptanceAdmission>();
        services.AddScoped<EngagementAcceptanceVerifier>();
        services.AddScoped<EngagementUseVerifier>();
        services.AddScoped<EngagementSourcePins>();
        services.AddScoped<EngagementCompletion>();
        services.AddScoped<EngagementRejection>();
        services.AddScoped<PracticeIndependenceWall>();
        services.AddScoped<EngagementPersonalDecisionViews>();
        services.AddScoped<ServiceEngagementCommands>();
        services.AddScoped<ServiceEngagementViews>();
        services.AddScoped<FirmStaffRegistrationReceivers>();
        services.AddSingleton(ProfessionalDutyChangeProcess.Definition());
        services.AddSingleton(TypeIIRangeProcess.Definition());
        services.AddSingleton(ControlOccurrenceFanOut.Definition());
        services.AddSingleton(ReadinessRunProcess.Definition());
        services.AddSingleton(ReadinessDecisionProcess.Definition());
        services.AddSingleton(ApplicationImportExecutionProcess.Definition());
        services.AddScoped<ApplicationImportVerifier>();
        services.AddScoped<ApplicationImportReceivers>();
        services.AddSingleton(AccessReviewLaunchFanOut.Definition());
        services.AddSingleton(AccessReviewCompletionProcess.Definition());
        services.AddSingleton(BulkAccessDecisionProcess.Definition());
        services.AddScoped<AccessReviewBulkVerifier>();
        services.AddScoped<AccessReviewBulkFences>();
        services.AddSingleton<AccessReviewManifests>();
        services.AddScoped<AccessReviewReader>();
        services.AddScoped<AccessReviewCompletionVerifier>();
        services.AddScoped<AccessReviewCompletionFences>();
        services.AddSingleton(FindingClosureProcess.Definition());
        services.AddSingleton<IChildMaterializationReceiver, global::Badger.Features.Remediation.Processes.IndependentChildMaterialization>();
        services.AddSingleton<IChildMaterializationReceiver, global::Badger.Features.PolicyDistribution.Processes.IndependentChildMaterialization>();
        services.AddScoped<AuditorRequestReader>();
        services.AddScoped<FitzAuditorRequestDirectory>();
        services.AddScoped<IAuditorRequestDirectoryReader>(provider => provider.GetRequiredService<FitzAuditorRequestDirectory>());
        services.AddScoped<IAuditorRequestDirectoryProjection>(provider => provider.GetRequiredService<FitzAuditorRequestDirectory>());
        services.AddScoped<AuditorRequestDirectoryReadConsistency>();
        services.AddSingleton(AuditorRequestResolutionProcess.Definition());
        services.AddSingleton<IChildMaterializationReceiver, AuditorResponseMaterializationReceiver>();
        services.AddSingleton<IChildMaterializationReceiver, AuditorCommentMaterializationReceiver>();
        services.AddSingleton<IChildMaterializationReceiver, AuditorSampleSelectionMaterializationReceiver>();
        services.AddScoped<AuditorRequestResolutionVerifier>();
        services.AddScoped<AuditorRequestResolutionFences>();
        services.AddScoped<SampleSelectionAdmission>();
        services.AddScoped<FindingClosureVerifier>();
        services.AddScoped<FindingClosureFences>();
        services.AddSingleton(PolicyCampaignClosureProcess.Definition());
        services.AddScoped<CampaignSource>();
        services.AddScoped<PolicyCampaignReader>();
        services.AddScoped<CampaignLaunch>();
        services.AddScoped<PolicyParticipantAdmission>();
        services.AddScoped<PolicyCampaignClosureVerifier>();
        services.AddScoped<PolicyCampaignClosureFences>();
        services.AddScoped<FitzTrainingRequirementDirectory>();
        services.AddScoped<ITrainingRequirementDirectoryProjection>(provider =>
            provider.GetRequiredService<FitzTrainingRequirementDirectory>());
        services.AddScoped<ITrainingRequirementDirectoryReader>(provider =>
            provider.GetRequiredService<FitzTrainingRequirementDirectory>());
        services.AddSingleton(RiskActionCompletionReviewProcess.Definition());
        services.AddScoped<RiskActionReviewVerifier>();
        services.AddScoped<RiskActionReviewFences>();
        services.AddScoped<RiskGovernanceReader>();
        services.AddScoped<RiskMethodReader>();
        services.AddScoped<Badger.Features.Evidence.Readers.EvidenceRequestReader>();
        services.AddScoped<ControlOperationsReader>();
        services.AddScoped<ControlMappingReader>();
        services.AddScoped<ApplicabilityReader>();
        services.AddScoped<ControlEvaluationReader>();
        services.AddScoped<TypeIIOccurrenceCoverage>();
        services.AddScoped<TypeIICalendarReader>();
        services.AddScoped<TypeIIPeriodReader>();
        services.AddScoped<TypeIIPeriodOperations>();
        services.AddScoped<TypeIIPeriodCloseMaterialReader>();
        services.AddScoped<FitzObservationPeriodDirectory>();
        services.AddScoped<IObservationPeriodDirectoryReader>(provider => provider.GetRequiredService<FitzObservationPeriodDirectory>());
        services.AddScoped<IObservationPeriodCloseDirectoryReader>(provider => provider.GetRequiredService<FitzObservationPeriodDirectory>());
        services.AddScoped<IObservationPeriodDirectoryProjection>(provider => provider.GetRequiredService<FitzObservationPeriodDirectory>());
        services.AddScoped<ObservationPeriodDirectoryReadConsistency>();
        services.AddScoped<TypeIIRangeVerifier>();
        services.AddScoped<TypeIIRangeReceivers>();
        services.AddScoped<ProfessionalDutyAdmission>();
        services.AddScoped<ProfessionalDutyChangeVerifier>();
        services.AddScoped<ProfessionalDutyFences>();
        services.AddScoped<ProfessionalDutyChangeReceivers>();
        services.AddScoped<FitzFirmProfessionalDutyDirectory>();
        services.AddScoped<IFirmProfessionalDutyDirectoryProjection>(
            provider => provider.GetRequiredService<FitzFirmProfessionalDutyDirectory>());
        services.AddScoped<IFirmProfessionalDutyDirectoryReader>(
            provider => provider.GetRequiredService<FitzFirmProfessionalDutyDirectory>());
        services.AddScoped<FitzFirmStaffDirectory>();
        services.AddScoped<IFirmStaffDirectoryProjection>(
            provider => provider.GetRequiredService<FitzFirmStaffDirectory>());
        services.AddScoped<IFirmStaffDirectoryReader>(
            provider => provider.GetRequiredService<FitzFirmStaffDirectory>());
        services.AddSingleton(TenantInvitationDeliveryProcess.Definition);
        services.AddSingleton(ProviderNameChangeProcess.Definition);
        services.AddSingleton(LocationNameChangeProcess.Definition);
        services.AddSingleton(OperationalProcessNameChangeProcess.Definition);
        services.AddSingleton(ProviderReviewProcess.Definition());
        services.AddSingleton(IndependentChildMaterializationProcess.Definition());
        services.AddSingleton<IChildMaterializationReceiver, ProviderRiskAcceptanceLinkMaterializer>();
        services.AddScoped<ProviderReviewVerifier>();
        // Portia registers the shared connection's IStreamClient for source-fact verification.
        services.TryAddScoped<ISourceFactResolver>(provider => new FitzSourceFactResolver(
            provider.GetRequiredService<IStreamClient>(), provider.GetRequiredService<IDomainEventSerializer>()));
        services.TryAddScoped<INativeEventReceiptReader, FitzNativeEventReceiptReader>();
        services.AddScoped<RecordedSourceReceiptCutFactory>();
        // The fixed-cut reader shares the Portia stream client.
        services.TryAddScoped<IAuthoritativeSnapshotReader>(provider => new FitzAuthoritativeSnapshotReader(
            provider.GetRequiredService<IStreamClient>(), provider.GetRequiredService<IDomainEventSerializer>(),
            provider.GetService<TimeProvider>()));
        services.AddScoped<ApplicationPublicationReader>();
        // Waiver proofs use the same stream-backed source-fact resolver.
        services.AddScoped<ISeparationOfDutiesWaiverProofResolver>(provider =>
            new DeferredSeparationOfDutiesWaiverProofResolver(() =>
                ActivatorUtilities.CreateInstance<SeparationOfDutiesWaiverProofResolver>(provider)));
        services.AddScoped<FitzActualStaffEngagementLocator>();
        services.AddScoped<IActualStaffEngagementLocatorProjection>(provider =>
            provider.GetRequiredService<FitzActualStaffEngagementLocator>());
        services.AddScoped<IActualStaffEngagementLocatorReader>(provider =>
            provider.GetRequiredService<FitzActualStaffEngagementLocator>());
        services.AddSingleton<ITenantDirectory>(provider =>
            new EventSourcedTenantDirectory<TenantRegistered, TenantRegistered>(
                provider.GetRequiredService<IDomainEventReader>(),
                EventStreamPattern.ForPattern("bdgrz", "tenants"),
                domainEvent => new TenantId(((TenantRegistered)domainEvent).TenantId.ToString()),
                timeProvider: provider.GetRequiredService<TimeProvider>(),
                notifier: provider.GetService<IDomainEventNotifier>() ??
                          provider.GetService<IEventStore>() as IDomainEventNotifier));

        var portia = services
            .AddPortia()
            .AddBadgerCassie(configuration)
            .AddRequestHandler<ContinueWithDeveloperIdentityHandler>()
            .AddRequestAuthorizer<ContinueWithDeveloperIdentityAuthorizer>()
            .AddRequestHandler<ContinueWithOidcProviderHandler>()
            .AddRequestAuthorizer<ContinueWithOidcProviderAuthorizer>()
            .AddRequestHandler<LinkOidcProviderIdentityHandler>()
            .AddRequestAuthorizer<LinkOidcProviderIdentityAuthorizer>()
            .AddRequestHandler<StartIdentityRecoveryHandler>()
            .AddRequestHandler<CompleteIdentityRecoveryHandler>()
            .AddRequestAuthorizer<IdentityRecoveryAuthorizer>()
            .AddRequestHandler<MaterializeIdentityRecoveryPreparationHandler>()
            .AddRequestHandler<ProtectRecoveryIdentityHandler>()
            .AddRequestHandler<AcceptProtectedIdentityRecoveryHandler>()
            .AddRequestHandler<RegisterRecoveredIdentityHandler>()
            .AddRequestHandler<RevokeRecoveredOldIdentityHandler>()
            .AddRequestHandler<CompleteAcceptedIdentityRecoveryHandler>()
            .AddRequestHandler<SettleRecoveryIdentityProtectionHandler>()
            .AddRequestHandler<CompleteEmailRecoveryChallengeHandler>()
            .AddRequestHandler<SendIdentityRecoveryNoticeHandler>()
            .AddRequestHandler<RejectIdentityRecoveryPreparationHandler>()
            .AddRequestAuthorizer<IdentityRecoveryReceiverAuthorizer>()
            .AddRequestHandler<GetIdentityRecoveryOptionsHandler>()
            .AddRequestAuthorizer<IdentityRecoveryOptionsAuthorizer>()
            .AddRequestHandler<DeliverEmailChallengeHandler>()
            .AddRequestHandler<DeliverRecoveryChallengeHandler>()
            .AddRequestAuthorizer<EmailChallengeDeliveryReceiverAuthorizer>()
            .AddRequestHandler<RecordEmailChallengeDeliverySentHandler>()
            .AddRequestHandler<RecordEmailChallengeDeliveryFailedHandler>()
            .AddRequestAuthorizer<EmailChallengeDeliveryOutcomeAuthorizer>()
            .AddRequestHandler<ReserveEmailHandler>()
            .AddRequestHandler<IssueEmailChallengeHandler>()
            .AddRequestHandler<CompleteEmailChallengeHandler>()
            .AddRequestHandler<GetEmailChallengeStatusHandler>()
            .AddRequestHandler<GetEmailAddressHandler>()
            .AddRequestHandler<ListEmailAddressesHandler>()
            .AddRequestHandler<ConfigureTenantIdentityProviderHandler>()
            .AddRequestHandler<TestTenantIdentityProviderHandler>()
            .AddRequestHandler<RecordTenantIdentityProviderTestResultHandler>()
            .AddRequestHandler<RotateTenantIdentityProviderCredentialsHandler>()
            .AddRequestHandler<DisableTenantIdentityProviderHandler>()
            .AddRequestAuthorizer<RecordTenantIdentityProviderTestResultAuthorizer>()
            .AddRequestAuthorizer<EmailOwnershipAuthorizer>()
            .AddRequestHandler<ReviseIndependenceRulesHandler>()
            .AddRequestHandler<RatifyIndependenceRuleVersionHandler>()
            .AddRequestHandler<GetIndependenceRuleVersionsHandler>()
            .AddRequestHandler<GetClientIndependenceRulesHandler>()
            .AddRequestHandler<RecordNonattestServiceHandler>()
            .AddRequestHandler<EvaluateClientIndependenceHandler>()
            .AddRequestHandler<GetClientIndependenceHistoryHandler>()
            .AddRequestHandler<RecordDirectoryIndependenceReevaluationHandler>()
            .AddRequestHandler<RegisterFirmStaffHandler>()
            .AddRequestHandler<SetFirmStaffStatusHandler>()
            .AddRequestHandler<ClaimFirmStaffIdentityHandler>()
            .AddRequestHandler<CompleteFirmStaffRegistrationHandler>()
            .AddRequestHandler<RejectFirmStaffRegistrationHandler>()
            .AddRequestHandler<GetFirmStaffDirectoryHandler>()
            .AddRequestHandler<RecordFirmProfessionalDutyDesignationHandler>()
            .AddRequestHandler<RevokeFirmProfessionalDutyDesignationHandler>()
            .AddRequestHandler<GetFirmProfessionalDutyCatalogHandler>()
            .AddRequestHandler<AuthorizeFirmStaffProfessionalDutyUseHandler>()
            .AddRequestHandler<SettleFirmStaffProfessionalDutyUseHandler>()
            .AddRequestHandler<ClaimProfessionalAssertionIdentityHandler>()
            .AddRequestHandler<ApplyProfessionalDutyChangeHandler>()
            .AddRequestHandler<MaterializeClientIndependencePreviewHandler>()
            .AddRequestHandler<AcknowledgeEngagementManagementHandler>()
            .AddRequestHandler<RecordPartnerIndependenceEvaluationHandler>()
            .AddRequestHandler<AuthorizeFirmStaffRecordEngagementUseHandler>()
            .AddRequestHandler<SettleFirmStaffRecordEngagementUseHandler>()
            .AddRequestHandler<AuthorizeFirmProfessionalDutyDesignationEngagementUseHandler>()
            .AddRequestHandler<SettleFirmProfessionalDutyDesignationEngagementUseHandler>()
            .AddRequestHandler<AuthorizeIndependenceRuleCatalogEngagementUseHandler>()
            .AddRequestHandler<SettleIndependenceRuleCatalogEngagementUseHandler>()
            .AddRequestHandler<AuthorizeIndependenceRuleRatificationCatalogEngagementUseHandler>()
            .AddRequestHandler<SettleIndependenceRuleRatificationCatalogEngagementUseHandler>()
            .AddRequestHandler<AuthorizeClientServicePersonalDecisionUseHandler>()
            .AddRequestHandler<SettleClientServicePersonalDecisionUseHandler>()
            .AddRequestHandler<AuthorizeEngagementPersonalDecisionHandler>()
            .AddRequestHandler<MaterializeEngagementManagementAcknowledgementHandler>()
            .AddRequestHandler<MaterializePartnerIndependenceDecisionHandler>()
            .AddRequestHandler<SettleEngagementPersonalDecisionHandler>()
            .AddRequestHandler<CancelEngagementPersonalDecisionHandler>()
            .AddRequestHandler<AcceptServiceEngagementHandler>()
            .AddRequestHandler<AssignServiceEngagementStaffHandler>()
            .AddRequestHandler<AcquireEngagementServiceEpochHandler>()
            .AddRequestHandler<ReleaseEngagementServiceEpochHandler>()
            .AddRequestHandler<ReservePracticeIndependenceHandler>()
            .AddRequestHandler<SettlePracticeIndependenceReservationHandler>()
            .AddRequestHandler<AuthorizeEngagementPracticeCommitmentsHandler>()
            .AddRequestHandler<CommitPracticeIndependenceHandler>()
            .AddRequestHandler<CompleteServiceEngagementAcceptanceHandler>()
            .AddRequestHandler<CompleteServiceEngagementStaffAssignmentHandler>()
            .AddRequestHandler<RejectServiceEngagementAcceptanceHandler>()
            .AddRequestHandler<RejectServiceEngagementStaffAssignmentHandler>()
            .AddRequestHandler<RejectProfessionalDutyChangeHandler>()
            .AddRequestHandler<ListAssignableFirmStaffHandler>()
            .AddRequestHandler<CreateServiceEngagementHandler>()
            .AddRequestHandler<AmendServiceEngagementHandler>()
            .AddRequestHandler<ProposeServiceEngagementStaffHandler>()
            .AddRequestHandler<WithdrawServiceEngagementStaffProposalHandler>()
            .AddRequestHandler<RevokeServiceEngagementActualStaffHandler>()
            .AddRequestHandler<CloseServiceEngagementHandler>()
            .AddRequestHandler<GetServiceEngagementAcceptanceHandler>()
            .AddRequestHandler<GetServiceEngagementAcceptanceHistoryHandler>()
            .AddRequestHandler<GetServiceEngagementHandler>()
            .AddRequestHandler<ListServiceEngagementsHandler>()
            .AddRequestHandler<GetServiceEngagementHistoryHandler>()
            .AddRequestHandler<GetEngagementManagementAcknowledgementsHandler>()
            .AddRequestAuthorizer<IndependenceRuleAdministrationAuthorizer>()
            .AddRequestAuthorizer<IndependenceRuleRatificationAuthorizer>()
            .AddRequestAuthorizer<ProfessionalEngagementPartnerAuthorizer>()
            .AddRequestAuthorizer<FirmStaffAdministrationAuthorizer>()
            .AddRequestAuthorizer<FirmStaffRegistrationReceiverAuthorizer>()
            .AddRequestAuthorizer<ProfessionalDutyChangeReceiverAuthorizer>()
            .AddRequestAuthorizer<ClientIndependencePreviewReceiverAuthorizer>()
            .AddRequestAuthorizer<EngagementPersonalDecisionReceiverAuthorizer>()
            .AddRequestAuthorizer<EngagementAcceptanceReceiverAuthorizer>()
            .AddRequestAuthorizer<TypeIIRangeReceiverAuthorizer>()
            .AddRequestAuthorizer<PolicyCampaignReceiverAuthorizer>()
            .AddRequestAuthorizer<ControlOccurrenceReceiverAuthorizer>()
            .AddRequestAuthorizer<AccessReviewReceiverAuthorizer>()
            .AddRequestAuthorizer<ProfessionalDutyAdministrationAuthorizer>()
            .AddRequestAuthorizer<ServiceEngagementAcceptanceAuthorizer>()
            .AddRequestAuthorizer<IndependenceAdministrationAuthorizer>()
            .AddRequestAuthorizer<RecordDirectoryIndependenceReevaluationAuthorizer>()
            .AddRequestHandler<RegisterMemberHandler>()
            .AddRequestHandler<CompleteMemberRetirementHandler>()
            .AddRequestHandler<CleanupRetiredMembershipRelationshipHandler>()
            .AddRequestAuthorizer<MembershipRetirementAuthorizer>()
            .AddRequestHandler<SuspendMemberHandler>()
            .AddRequestHandler<ReinstateMemberHandler>()
            .AddRequestHandler<DeprovisionMemberHandler>()
            .AddRequestHandler<ApplyMemberWithdrawalHandler>()
            .AddRequestHandler<ApplyAdministratorAssignmentWithdrawalHandler>()
            .AddRequestHandler<ApplyMemberRestorationHandler>()
            .AddRequestHandler<ApplyAdministratorAssignmentRestorationHandler>()
            .AddRequestHandler<ApplyNeutralMemberSourceMutationHandler>()
            .AddRequestHandler<ApplyNeutralAdministratorAssignmentMutationHandler>()
            .AddRequestHandler<CompleteAdministratorWithdrawalHandler>()
            .AddRequestHandler<CompleteAdministratorRestorationHandler>()
            .AddRequestAuthorizer<AdministratorTransitionReceiverAuthorizer>()
            .AddRequestHandler<GetTenantMemberHandler>()
            .AddRequestHandler<DefineTeamHandler>()
            .AddRequestHandler<DeleteTeamHandler>()
            .AddRequestHandler<DefineRoleHandler>()
            .AddRequestHandler<DesignatePrimaryOrgAdminHandler>()
            .AddRequestHandler<ReleasePrimaryOrgAdminHandler>()
            .AddRequestHandler<MarkMemberPrimaryHandler>()
            .AddRequestHandler<UnmarkMemberPrimaryHandler>()
            .AddRequestHandler<RecordPrimaryMarkOutcomeHandler>()
            .AddRequestHandler<GetPrimaryOrgAdminsHandler>()
            .AddRequestHandler<RenameRoleHandler>()
            .AddRequestHandler<DeleteRoleHandler>()
            .AddRequestHandler<AssignTeamMemberHandler>()
            .AddRequestHandler<RemoveTeamMemberHandler>()
            .AddRequestHandler<AssignTeamRoleHandler>()
            .AddRequestHandler<RemoveTeamRoleHandler>()
            .AddRequestHandler<AssignRolePermissionHandler>()
            .AddRequestHandler<RemoveRolePermissionHandler>()
            .AddRequestHandler<RevokeAccessGrantHandler>()
            .AddRequestHandler<ListAccessGrantsHandler>()
            .AddRequestAuthorizer<RbacManagementAuthorizer>()
            .AddRequestHandler<GetTeamHandler>()
            .AddRequestHandler<ListTeamsHandler>()
            .AddRequestHandler<ListTeamMembersHandler>()
            .AddRequestHandler<GetRoleHandler>()
            .AddRequestHandler<ListRolesHandler>()
            .AddRequestHandler<ListRolePermissionsHandler>()
            .AddRequestHandler<ListRoleTeamsHandler>()
            .AddRequestHandler<ListTeamRolesHandler>()
            .AddRequestAuthorizer<TenantAccessAuthorizer>()
            .AddRequestHandler<DeclareApplicationHandler>()
            .AddRequestHandler<ReviseApplicationHandler>()
            .AddRequestHandler<DeclareSystemInstanceHandler>()
            .AddRequestHandler<ReviseSystemInstanceHandler>()
            .AddRequestHandler<GetApplicationHandler>()
            .AddRequestHandler<ListApplicationsHandler>()
            .AddRequestHandler<AddApplicationRelationshipHandler>()
            .AddRequestHandler<RemoveApplicationRelationshipHandler>()
            .AddRequestHandler<ListApplicationRelationshipsHandler>()
            .AddRequestPipelineBehavior<ApplicationImportVisibilityBehavior>()
            .AddRequestHandler<GetApplicationRevisionHandler>()
            .AddRequestHandler<ListApplicationRevisionsHandler>()
            .AddRequestHandler<GetSystemInstanceHandler>()
            .AddRequestHandler<ListSystemInstancesHandler>()
            .AddRequestHandler<RecordApplicationRelationshipHandler>()
            .AddRequestHandler<RemoveGovernedApplicationRelationshipHandler>()
            .AddRequestHandler<ListDirectedApplicationRelationshipsHandler>()
            .AddRequestHandler<ListApplicationBoundaryReferencesHandler>()
            .AddRequestHandler<ListTechnologyComponentBoundaryReferencesHandler>()
            .AddRequestHandler<ListInformationAssetBoundaryReferencesHandler>()
            .AddRequestHandler<ListSystemInstanceBoundaryReferencesHandler>()
            .AddRequestHandler<PreviewApplicationChangeHandler>()
            .AddRequestHandler<ApproveApplicationSuccessorHandler>()
            .AddRequestHandler<RetireApplicationHandler>()
            .AddRequestHandler<RetireSystemInstanceHandler>()
            .AddRequestHandler<DecideAccessReviewScopeHandler>()
            .AddRequestHandler<GetAccessReviewScopeHandler>()
            .AddRequestHandler<ListAccessReviewScopesHandler>()
            .AddRequestHandler<PreviewInformationAssetChangeHandler>()
            .AddRequestAuthorizer<ArtifactRetentionAdminAuthorizer>()
            .AddRequestAuthorizer<ArtifactDisclosureAccess>()
            .AddRequestHandler<ApproveArtifactDisclosureHandler>()
            .AddRequestHandler<RecordArtifactDisclosureDeliveryHandler>()
            .AddRequestHandler<RevokeArtifactDisclosureHandler>()
            .AddRequestHandler<AssignArtifactHandlingPolicyHandler>()
            .AddRequestHandler<PlaceArtifactEngagementHoldHandler>()
            .AddRequestHandler<RecordEngagementReportIssuedHandler>()
            .AddRequestHandler<ReleaseArtifactEngagementHoldHandler>()
            .AddRequestHandler<RecordArtifactRetentionBasisHandler>()
            .AddRequestHandler<PlaceArtifactLegalHoldHandler>()
            .AddRequestHandler<ReleaseArtifactLegalHoldHandler>()
            .AddRequestHandler<RecordArtifactDispositionResultHandler>()
            .AddRequestAuthorizer<RecordArtifactDispositionResultAuthorizer>()
            .AddRequestHandler<GetArtifactRetentionHandler>()
            .AddRequestHandler<GetApplicationImportRetentionHandler>()
            .AddRequestHandler<ListArtifactLegalHoldsHandler>()
            .AddRequestHandler<StageApplicationImportHandler>()
            .AddRequestHandler<CancelApplicationImportHandler>()
            .AddRequestHandler<AcceptApplicationImportHandler>()
            .AddRequestHandler<GetApplicationImportProgressHandler>()
            .AddRequestHandler<GetApplicationImportRejectedReportHandler>()
            .AddRequestHandler<ExecuteApplicationImportHandler>()
            .AddRequestAuthorizer<ExecuteApplicationImportAuthorizer>()
            .AddRequestHandler<GetApplicationImportHandler>()
            .AddRequestHandler<ListApplicationImportRowsHandler>()
            .AddRequestHandler<PreviewApplicationImportHandler>()
            .AddRequestHandler<PreviewMissingApplicationImportRowsHandler>()
            .AddRequestHandler<PreviewApplicationImportOmissionProposalHandler>()
            .AddRequestHandler<FreezeApplicationImportOmissionProposalHandler>()
            .AddRequestHandler<GetApplicationImportOmissionProposalHandler>()
            .AddRequestHandler<CorrelateApplicationImportRowHandler>()
            .AddRequestHandler<ClaimApplicationImportSourceHandler>()
            .AddRequestHandler<ReserveApplicationImportTargetHandler>()
            .AddRequestHandler<ApplyApplicationImportEffectHandler>()
            .AddRequestHandler<CommitApplicationImportBatchHandler>()
            .AddRequestHandler<FenceApplicationImportTargetHandler>()
            .AddRequestHandler<CompleteApplicationImportCancellationHandler>()
            .AddRequestHandler<ReleaseApplicationImportSourceHandler>()
            .AddRequestHandler<ReleaseApplicationImportTargetHandler>()
            .AddRequestAuthorizer<ApplicationImportReceiverAuthorizer>()
            .AddRequestAuthorizer<ApplicationInventoryAuthorizer>()
            .AddRequestHandler<RecordProviderHandler>()
            .AddRequestHandler<ReviseProviderHandler>()
            .AddRequestHandler<ClaimProviderNameHandler>()
            .AddRequestHandler<ApplyProviderChangeHandler>()
            .AddRequestHandler<ReleaseProviderNameHandler>()
            .AddRequestHandler<CancelProviderChangeHandler>()
            .AddRequestHandler<ClaimLocationNameHandler>()
            .AddRequestHandler<ApplyLocationChangeHandler>()
            .AddRequestHandler<ReleaseLocationNameHandler>()
            .AddRequestHandler<CancelLocationChangeHandler>()
            .AddRequestHandler<ClaimOperationalProcessNameHandler>()
            .AddRequestHandler<ApplyOperationalProcessChangeHandler>()
            .AddRequestHandler<ReleaseOperationalProcessNameHandler>()
            .AddRequestHandler<CancelOperationalProcessChangeHandler>()
            .AddRequestAuthorizer<NamedRecordReceiverAuthorizer>()
            .AddRequestHandler<GetProviderHandler>()
            .AddRequestHandler<ListProvidersHandler>()
            .AddRequestHandler<GetProviderRevisionHandler>()
            .AddRequestHandler<ListProviderRevisionsHandler>()
            .AddRequestHandler<RecordAssuranceReportHandler>()
            .AddRequestHandler<ReviseAssuranceReportHandler>()
            .AddRequestHandler<RecordProviderReviewHandler>()
            .AddRequestHandler<ListProviderAssuranceReportsHandler>()
            .AddRequestHandler<ListProviderReviewsHandler>()
            .AddRequestHandler<RecordProviderCoverageGapHandler>()
            .AddRequestHandler<CloseProviderCoverageGapHandler>()
            .AddRequestHandler<LinkProviderCoverageGapRiskAcceptanceHandler>()
            .AddRequestHandler<AuthorizeProviderAssuranceReportProviderReviewUseHandler>()
            .AddRequestHandler<SettleProviderAssuranceReportProviderReviewUseHandler>()
            .AddRequestHandler<CompleteProviderAssuranceReviewHandler>()
            .AddRequestHandler<AbortProviderReviewHandler>()
            .AddRequestHandler<MaterializeProviderRiskAcceptanceLinkHandler>()
            .AddRequestAuthorizer<ProviderAssuranceReceiverAuthorizer>()
            .AddRequestHandler<GetProviderCoverageGapHandler>()
            .AddRequestHandler<ListProviderCoverageGapsHandler>()
            .AddRequestHandler<GetProviderAssuranceCoverageHandler>()
            .AddRequestHandler<PreviewProviderChangeHandler>()
            .AddRequestAuthorizer<ProviderAuthorizer>()
            .AddRequestHandler<RecordPersonHandler>()
            .AddRequestHandler<RevisePersonHandler>()
            .AddRequestHandler<ChangePersonDetailsHandler>()
            .AddRequestHandler<CorrelatePersonMembershipHandler>()
            .AddRequestHandler<GetPersonHandler>()
            .AddRequestHandler<ListPeopleHandler>()
            .AddRequestHandler<RecordWorkRelationshipHandler>()
            .AddRequestHandler<ReviseWorkRelationshipHandler>()
            .AddRequestHandler<StartWorkRelationshipHandler>()
            .AddRequestHandler<StartLeaveHandler>()
            .AddRequestHandler<EndLeaveHandler>()
            .AddRequestHandler<EndWorkRelationshipHandler>()
            .AddRequestHandler<ChangeManagerHandler>()
            .AddRequestHandler<ChangeDepartmentHandler>()
            .AddRequestHandler<ChangeSponsorHandler>()
            .AddRequestHandler<CorrectWorkRelationshipDatesHandler>()
            .AddRequestHandler<GetWorkRelationshipHandler>()
            .AddRequestHandler<ListWorkRelationshipsHandler>()
            .AddRequestHandler<ListWorkforceObservationsHandler>()
            .AddRequestHandler<ListWorkforceReconciliationObservationsHandler>()
            .AddRequestHandler<ResolveWorkforceObservationHandler>()
            .AddRequestHandler<RecordWorkforceSourceObservationHandler>()
            .AddRequestHandler<GetWorkforceSourceObservationHandler>()
            .AddRequestHandler<ListWorkforceSourceObservationsHandler>()
            .AddRequestHandler<PreviewWorkforceSourceObservationHandler>()
            .AddRequestHandler<ReconcileWorkforceSourceObservationHandler>()
            .AddRequestHandler<RecordServiceIdentityHandler>()
            .AddRequestHandler<ReviseServiceIdentityHandler>()
            .AddRequestHandler<ChangeServiceIdentityOwnerHandler>()
            .AddRequestHandler<ChangeServiceIdentityPurposeHandler>()
            .AddRequestHandler<ReviewServiceIdentityHandler>()
            .AddRequestHandler<DisableServiceIdentityHandler>()
            .AddRequestHandler<EnableServiceIdentityHandler>()
            .AddRequestHandler<RetireServiceIdentityHandler>()
            .AddRequestHandler<GetServiceIdentityHandler>()
            .AddRequestHandler<ListServiceIdentitiesHandler>()
            .AddRequestAuthorizer<WorkforceAuthorizer>()
            .AddRequestHandler<RecordTechnologyComponentHandler>()
            .AddRequestHandler<ReviseTechnologyComponentHandler>()
            .AddRequestHandler<GetTechnologyComponentHandler>()
            .AddRequestHandler<ListTechnologyComponentsHandler>()
            .AddRequestHandler<ListTechnologyComponentRevisionsHandler>()
            .AddRequestHandler<RecordInformationAssetHandler>()
            .AddRequestHandler<ReviseInformationAssetHandler>()
            .AddRequestHandler<GetInformationAssetHandler>()
            .AddRequestHandler<ListInformationAssetsHandler>()
            .AddRequestHandler<ListInformationAssetRevisionsHandler>()
            .AddRequestHandler<RecordDataFlowHandler>()
            .AddRequestHandler<ReviseDataFlowHandler>()
            .AddRequestHandler<GetDataFlowHandler>()
            .AddRequestHandler<ListDataFlowsHandler>()
            .AddRequestHandler<ListDataFlowRevisionsHandler>()
            .AddRequestHandler<RecordLocationHandler>()
            .AddRequestHandler<ReviseLocationHandler>()
            .AddRequestHandler<GetLocationHandler>()
            .AddRequestHandler<ListLocationsHandler>()
            .AddRequestHandler<ListLocationRevisionsHandler>()
            .AddRequestHandler<RecordOperationalProcessHandler>()
            .AddRequestHandler<ReviseOperationalProcessHandler>()
            .AddRequestHandler<GetOperationalProcessHandler>()
            .AddRequestHandler<ListOperationalProcessesHandler>()
            .AddRequestHandler<ListOperationalProcessRevisionsHandler>()
            .AddRequestAuthorizer<TechnologyInventoryAuthorizer>()
            .AddRequestHandler<CreateAdvisorHandoffHandler>()
            .AddRequestHandler<ReviseAdvisorHandoffSelectionHandler>()
            .AddRequestHandler<MarkAdvisorHandoffReadyForReviewHandler>()
            .AddRequestHandler<CloseAdvisorHandoffHandler>()
            .AddRequestHandler<RevokeAdvisorHandoffHandler>()
            .AddRequestHandler<RespondToAdvisorFeedbackHandler>()
            .AddRequestHandler<ResolveAdvisorFeedbackHandler>()
            .AddRequestHandler<RecordAdvisorFeedbackHandler>()
            .AddRequestHandler<GetAdvisorRequestHandler>()
            .AddRequestHandler<GetAdvisorSharedSourceHandler>()
            .AddRequestHandler<PreviewAdvisorHandoffHandler>()
            .AddRequestHandler<ListAdvisorRequestsHandler>()
            .AddRequestHandler<ListAdvisorFeedbackHandler>()
            .AddRequestHandler<CorrectAdvisorFeedbackHandler>()
            .AddRequestHandler<MaterializeAdvisorFeedbackHandler>()
            .AddRequestAuthorizer<AdvisorReceiverAuthorizer>()
            .AddRequestHandler<CreateProgramHandler>()
            .AddRequestHandler<CreateProgramV3Handler>()
            .AddRequestHandler<RenameProgramHandler>()
            .AddRequestHandler<ReviseProgramTargetsHandler>()
            .AddRequestHandler<ChangeProgramStageHandler>()
            .AddRequestHandler<ListCriteriaCatalogEditionsHandler>()
            .AddRequestHandler<GetCriteriaCatalogEditionHandler>()
            .AddRequestHandler<ListCriteriaCatalogEntriesHandler>()
            .AddRequestHandler<ExportCriteriaCatalogEntriesHandler>()
            .AddRequestHandler<GetCriteriaCatalogEntryHandler>()
            .AddRequestHandler<ListRuntimeCriteriaEditionsHandler>()
            .AddRequestHandler<GetRuntimeCriteriaEditionHandler>()
            .AddRequestHandler<ListRuntimeCriteriaEntriesHandler>()
            .AddRequestHandler<GetRuntimeCriteriaEntryHandler>()
            .AddRequestHandler<ListRuntimeCriteriaDisclosuresHandler>()
            .AddRequestHandler<SetCriteriaTextOverlayHandler>()
            .AddRequestHandler<CreateControlDraftHandler>()
            .AddRequestHandler<ReviseControlDraftHandler>()
            .AddRequestHandler<DiscardControlDraftHandler>()
            .AddRequestHandler<GetControlDraftHandler>()
            .AddRequestHandler<GetControlDraftOwnerPersonHandler>()
            .AddRequestHandler<ListControlDraftsHandler>()
            .AddRequestHandler<ListControlDraftRevisionsHandler>()
            .AddRequestHandler<GetControlDraftRevisionHandler>()
            .AddRequestHandler<ReviewControlHandler>()
            .AddRequestHandler<ApproveControlHandler>()
            .AddRequestHandler<GetControlVersionHandler>()
            .AddRequestHandler<GetCurrentControlVersionHandler>()
            .AddRequestHandler<GetEffectiveControlVersionHandler>()
            .AddRequestHandler<ListControlVersionsHandler>()
            .AddRequestHandler<GetControlDecisionHandler>()
            .AddRequestHandler<ListControlDecisionsHandler>()
            .AddRequestHandler<ProposeControlCriterionMappingHandler>()
            .AddRequestHandler<ReviewControlCriterionMappingHandler>()
            .AddRequestHandler<RetireControlCriterionMappingHandler>()
            .AddRequestHandler<GetControlCriterionMappingHandler>()
            .AddRequestHandler<ListControlCriterionMappingsHandler>()
            .AddRequestHandler<ListCriteriaCoverageHandler>()
            .AddRequestHandler<ProposeCriterionNotApplicableHandler>()
            .AddRequestHandler<ReviewCriterionApplicabilityHandler>()
            .AddRequestHandler<WithdrawCriterionNotApplicableHandler>()
            .AddRequestHandler<GetCriterionApplicabilityHandler>()
            .AddRequestHandler<ListCriterionApplicabilityHandler>()
            .AddRequestHandler<RunReadinessAssessmentHandler>()
            .AddRequestHandler<GetReadinessAssessmentHandler>()
            .AddRequestHandler<ListReadinessAssessmentsHandler>()
            .AddRequestHandler<ListReadinessGapsHandler>()
            .AddRequestHandler<PlanReadinessGapHandler>()
            .AddRequestHandler<DecideReadinessHandler>()
            .AddRequestHandler<DecideTypeIEntryHandler>()
            .AddRequestHandler<ListTypeIEntryDecisionsHandler>()
            .AddRequestHandler<ComputeReadinessAssessmentHandler>()
            .AddRequestHandler<AdoptReadinessAssessmentHandler>()
            .AddRequestHandler<AuthorizeReadinessGapPlanReadinessDecisionUseHandler>()
            .AddRequestHandler<CompleteReadinessDecisionHandler>()
            .AddRequestHandler<CompleteTypeIEntryDecisionHandler>()
            .AddRequestHandler<SettleReadinessGapPlanReadinessDecisionUseHandler>()
            .AddRequestHandler<AbortReadinessDecisionHandler>()
            .AddRequestAuthorizer<ReadinessReceiverAuthorizer>()
            .AddRequestHandler<CreateExaminationEngagementHandler>()
            .AddRequestHandler<ReviseExaminationEngagementHandler>()
            .AddRequestHandler<GetExaminationEngagementHandler>()
            .AddRequestHandler<GetTypeIBaselineHandler>()
            .AddRequestHandler<PreviewTypeIBaselineHandler>()
            .AddRequestHandler<FreezeTypeIBaselineHandler>()
            .AddRequestHandler<AmendTypeIBaselineHandler>()
            .AddRequestHandler<ReviewTypeIIOperatingPlanHandler>()
            .AddRequestHandler<ProposeTypeIIOperatingPlanHandler>()
            .AddRequestHandler<ApproveTypeIIOperatingPlanHandler>()
            .AddRequestHandler<StartTypeIIObservationPeriodHandler>()
            .AddRequestHandler<ApproveTypeIIPeriodCloseHandler>()
            .AddRequestHandler<RecordTypeIIPeriodCloseValidationHandler>()
            .AddRequestHandler<FreezeTypeIIPeriodCloseHandler>()
            .AddRequestHandler<AmendTypeIIPeriodCloseHandler>()
            .AddRequestHandler<GetObservationPeriodHandler>()
            .AddRequestHandler<ListObservationPeriodsHandler>()
            .AddRequestHandler<GetObservationPeriodCloseHandler>()
            .AddRequestHandler<PreviewObservationPeriodCloseHandler>()
            .AddRequestHandler<ProposeSystemDescriptionSuccessorHandler>()
            .AddRequestHandler<RecordManagementAssertionHandler>()
            .AddRequestHandler<ApproveManagementAssertionHandler>()
            .AddRequestHandler<RecordManagementRepresentationLetterHandler>()
            .AddRequestHandler<SignManagementRepresentationLetterHandler>()
            .AddRequestHandler<RecordExaminationOutcomeHandler>()
            .AddRequestHandler<RecordManagementExaminationReviewHandler>()
            .AddRequestHandler<GetAuditPackageHandler>()
            .AddRequestHandler<ListAuditPackagesHandler>()
            .AddRequestHandler<CreateAuditPackageHandler>()
            .AddRequestHandler<AmendAuditPackageHandler>()
            .AddRequestHandler<ValidateAuditPackageHandler>()
            .AddRequestHandler<ApproveAuditPackageDisclosureHandler>()
            .AddRequestHandler<ApproveAuditPackageValidationOverrideHandler>()
            .AddRequestHandler<RecordAuditPackageBuildResultHandler>()
            .AddRequestHandler<StartAuditPackageBuildHandler>()
            .AddRequestHandler<MaterializeRecordedAuditPackageDeliveryHandler>()
            .AddRequestHandler<RequestAuditPackageBuildHandler>()
            .AddRequestHandler<RecordAuditPackageDeliveryHandler>()
            .AddRequestHandler<RecordClientExportBuildResultHandler>()
            .AddRequestHandler<RecordClientExportDeliveryHandler>()
            .AddRequestAuthorizer<AuditPackageReceiverAuthorizer>()
            .AddRequestAuthorizer<RecordClientExportBuildResultAuthorizer>()
            .AddRequestHandler<DefineAuditPopulationHandler>()
            .AddRequestHandler<RecordAuditPopulationFactsHandler>()
            .AddRequestHandler<AmendAuditPopulationHandler>()
            .AddRequestHandler<ClassifyAuditPopulationRowHandler>()
            .AddRequestHandler<FreezeAuditPopulationHandler>()
            .AddRequestHandler<ReviseAuditPopulationDefinitionHandler>()
            .AddRequestHandler<GenerateAuditPopulationHandler>()
            .AddRequestHandler<GenerateAuditPopulationExportHandler>()
            .AddRequestHandler<ReconcileAuditPopulationHandler>()
            .AddRequestHandler<GetAuditorRequestHandler>()
            .AddRequestHandler<ListAuditorRequestsHandler>()
            .AddRequestHandler<ListRequestResponsesHandler>()
            .AddRequestHandler<GetSampleSelectionHandler>()
            .AddRequestHandler<RecordAuditorRequestHandler>()
            .AddRequestHandler<ReviseAuditorRequestHandler>()
            .AddRequestHandler<AssignAuditorRequestHandler>()
            .AddRequestHandler<RecordAuditorRequestCommentHandler>()
            .AddRequestHandler<CreateAuditResponseDraftHandler>()
            .AddRequestHandler<ReviseAuditResponseDraftHandler>()
            .AddRequestHandler<SubmitAuditResponseHandler>()
            .AddRequestHandler<ReviewAuditResponseHandler>()
            .AddRequestHandler<DeliverAuditResponseHandler>()
            .AddRequestHandler<RecordAuditorResponseDispositionHandler>()
            .AddRequestHandler<ResolveAuditorRequestHandler>()
            .AddRequestHandler<ReopenAuditorRequestHandler>()
            .AddRequestHandler<RecordSampleSelectionHandler>()
            .AddRequestHandler<AmendSampleSelectionHandler>()
            .AddRequestHandler<MaterializeAuditorResponseHandler>()
            .AddRequestHandler<MaterializeAuditorCommentHandler>()
            .AddRequestHandler<MaterializeAuditorSampleSelectionHandler>()
            .AddRequestHandler<AuthorizeAuditorResponseRequestResolutionUseHandler>()
            .AddRequestHandler<CompleteAuditorRequestResolutionHandler>()
            .AddRequestHandler<SettleAuditorResponseRequestResolutionUseHandler>()
            .AddRequestHandler<AbortAuditorRequestResolutionHandler>()
            .AddRequestAuthorizer<AuditorRequestReceiverAuthorizer>()
            .AddRequestHandler<RecordSignificantChangeHandler>()
            .AddRequestHandler<ReviseSignificantChangeHandler>()
            .AddRequestHandler<AssessSignificantChangeHandler>()
            .AddRequestHandler<GetSignificantChangeHandler>()
            .AddRequestHandler<ListSignificantChangesHandler>()
            .AddRequestHandler<GetComplianceIncidentHandler>()
            .AddRequestHandler<ListComplianceIncidentsHandler>()
            .AddRequestHandler<GetComplianceImpactAssessmentHandler>()
            .AddRequestHandler<LinkImpactReviewWorkHandler>()
            .AddRequestHandler<RecordSignificantChangeSystemDescriptionDecisionHandler>()
            .AddRequestHandler<RecordComplianceIncidentSystemDescriptionDecisionHandler>()
            .AddRequestAuthorizer<ComplianceImpactReactionAuthorizer>()
            .AddRequestHandler<RecordComplianceIncidentHandler>()
            .AddRequestHandler<ReviseComplianceIncidentHandler>()
            .AddRequestHandler<AssessComplianceIncidentHandler>()
            .AddRequestHandler<RecordComplianceIncidentResolutionHandler>()
            .AddRequestHandler<AmendTypeIIObservationPeriodHandler>()
            .AddRequestHandler<CancelTypeIIPeriodAmendmentHandler>()
            .AddRequestHandler<AcquireTypeIIPeriodRangeHandler>()
            .AddRequestHandler<MaterializeControlOccurrenceHandler>()
            .AddRequestHandler<ApplyTypeIIPeriodRangeHandler>()
            .AddRequestHandler<SettleTypeIIPeriodRangeHandler>()
            .AddRequestHandler<RejectTypeIIPeriodOpeningHandler>()
            .AddRequestHandler<RejectTypeIIPeriodAmendmentHandler>()
            .AddRequestHandler<GenerateDueControlOccurrencesHandler>()
            .AddRequestHandler<CreateSystemDescriptionDraftHandler>()
            .AddRequestHandler<ReviseSystemDescriptionDraftHandler>()
            .AddRequestHandler<BindSystemDescriptionSourcesHandler>()
            .AddRequestHandler<ReviewSystemDescriptionHandler>()
            .AddRequestHandler<ApproveSystemDescriptionHandler>()
            .AddRequestHandler<RecordSystemDescriptionNoChangeDecisionHandler>()
            .AddRequestHandler<BindSystemDescriptionToExaminationHandler>()
            .AddRequestHandler<GenerateSystemDescriptionExportHandler>()
            .AddRequestHandler<GetSystemDescriptionHandler>()
            .AddRequestHandler<ListSystemDescriptionVersionsHandler>()
            .AddRequestHandler<PreviewSystemDescriptionImpactHandler>()
            .AddRequestHandler<AnnotateReadinessGapHandler>()
            .AddRequestHandler<ListReadinessAnnotationsHandler>()
            .AddRequestAuthorizer<ReadinessAnnotationCompartmentAuthorizer>()
            .AddRequestHandler<ProposeControlOperatingPlanHandler>()
            .AddRequestHandler<PreviewControlOperatingPlanHandler>()
            .AddRequestHandler<ApproveControlOperatingPlanHandler>()
            .AddRequestHandler<GetControlOperatingPlanHandler>()
            .AddRequestHandler<ListControlOperatingBlockersHandler>()
            .AddRequestHandler<ListMyControlWorkHandler>()
            .AddRequestHandler<OpenControlOccurrenceHandler>()
            .AddRequestHandler<AttestControlOccurrenceHandler>()
            .AddRequestHandler<CorrectControlAttestationHandler>()
            .AddRequestHandler<ReviewControlOccurrenceHandler>()
            .AddRequestHandler<GetControlOccurrenceHandler>()
            .AddRequestHandler<ListControlOccurrencesHandler>()
            .AddRequestHandler<RaiseFindingHandler>()
            .AddRequestHandler<RequestWaiverHandler>()
            .AddRequestHandler<ReviewWaiverHandler>()
            .AddRequestHandler<RevokeWaiverHandler>()
            .AddRequestHandler<GetWaiverHandler>()
            .AddRequestAuthorizer<Badger.Features.Remediation.Authorizers.WaiverManagementAuthorizer>()
            .AddRequestHandler<RaiseOccurrenceFindingHandler>()
            .AddRequestHandler<ReviseFindingHandler>()
            .AddRequestHandler<ReviseFindingAnalysisHandler>()
            .AddRequestHandler<ProposeFindingClosureHandler>()
            .AddRequestHandler<ReviewFindingClosureHandler>()
            .AddRequestHandler<WithdrawFindingClosureHandler>()
            .AddRequestHandler<AddCorrectiveActionHandler>()
            .AddRequestHandler<CompleteCorrectiveActionHandler>()
            .AddRequestHandler<CancelCorrectiveActionHandler>()
            .AddRequestHandler<ChangeCorrectiveActionHandler>()
            .AddRequestHandler<RecordCorrectiveActionOutcomeHandler>()
            .AddRequestHandler<LinkFindingAcceptanceHandler>()
            .AddRequestHandler<CloseFindingHandler>()
            .AddRequestHandler<ReopenFindingHandler>()
            .AddRequestHandler<GetFindingHandler>()
            .AddRequestHandler<ListFindingsHandler>()
            .AddRequestHandler<MaterializeCorrectiveActionHandler>()
            .AddRequestHandler<AuthorizeCorrectiveActionFindingClosureUseHandler>()
            .AddRequestHandler<CompleteFindingClosureHandler>()
            .AddRequestHandler<SettleCorrectiveActionFindingClosureUseHandler>()
            .AddRequestHandler<AbortFindingClosureHandler>()
            .AddRequestAuthorizer<FindingReceiverAuthorizer>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.OpenEvidenceRequestHandler>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.FulfilEvidenceRequestHandler>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.CancelEvidenceRequestHandler>()
            .AddRequestHandler<CaptureEvidenceArtifactHandler>()
            .AddRequestAuthorizer<EvidenceArtifactDownloadAccess>()
            .AddRequestHandler<IssueArtifactDownloadHandler>()
            .AddRequestHandler<LinkEvidenceSupportHandler>()
            .AddRequestHandler<WithdrawEvidenceSupportHandler>()
            .AddRequestHandler<GetEvidenceSupportHandler>()
            .AddRequestHandler<ListEvidenceSupportsHandler>()
            .AddRequestAuthorizer<EvidenceArtifactInspectionAuthorizer>()
            .AddRequestHandler<RecordEvidenceArtifactInspectionHandler>()
            .AddRequestHandler<ReleaseEvidenceArtifactQuarantineHandler>()
            .AddRequestHandler<GetEvidenceRedactionHandler>()
            .AddRequestAuthorizer<EvidenceRedactionWaiverScopeAuthorizer>()
            .AddRequestHandler<ApproveEvidenceRedactionHandler>()
            .AddRequestHandler<PrepareEvidenceRedactionHandler>()
            .AddRequestAuthorizer<EvidenceRedactionAccess>()
            .AddRequestHandler<GetEvidenceArtifactMetadataHandler>()
            .AddRequestAuthorizer<EvidenceArtifactMetadataAuthorizer>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.GetEvidenceRequestHandler>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.ListEvidenceRequestsHandler>()
            .AddRequestHandler<ListWorkHandler>()
            .AddRequestHandler<GetWorkItemHandler>()
            .AddRequestHandler<ClaimWorkItemHandler>()
            .AddRequestHandler<AssignWorkItemHandler>()
            .AddRequestHandler<DelegateWorkItemHandler>()
            .AddRequestHandler<EscalateWorkItemHandler>()
            .AddRequestHandler<ListWorkRemindersHandler>()
            .AddRequestHandler<GetWorkDigestHandler>()
            .AddRequestHandler<GetWorkDigestDispatchStatusHandler>()
            .AddRequestHandler<AuthorizeWorkDigestUnknownRetryHandler>()
            .AddRequestHandler<SetWorkDigestPreferenceHandler>()
            .AddRequestHandler<GetWorkDigestPreferenceHandler>()
            .AddRequestHandler<ScheduleWeeklyWorkDigestHandler>()
            .AddRequestAuthorizer<ScheduleWeeklyWorkDigestAuthorizer>()
            .AddRequestHandler<DeliverWeeklyWorkDigestHandler>()
            .AddRequestAuthorizer<DeliverWeeklyWorkDigestAuthorizer>()
            .AddRequestHandler<RecordWorkDigestDeliveryHandler>()
            .AddRequestAuthorizer<RecordWorkDigestDeliveryAuthorizer>()
            .AddRequestAuthorizer<OperationsReactionAuthorizer>()
            .AddRequestHandler<AcceptAccessPopulationHandler>()
            .AddRequestHandler<ApproveAccessExpectationHandler>()
            .AddRequestHandler<ClassifyAccessPrincipalHandler>()
            .AddRequestHandler<CompleteAccessReviewCampaignHandler>()
            .AddRequestHandler<GetAccessPopulationHandler>()
            .AddRequestHandler<GetAccessReviewCampaignHandler>()
            .AddRequestHandler<GetAccessReviewCoverageHandler>()
            .AddRequestHandler<GetAccessVarianceHandler>()
            .AddRequestHandler<LaunchAccessReviewCampaignHandler>()
            .AddRequestHandler<ListAccessExpectationsHandler>()
            .AddRequestHandler<ListAccessPopulationsHandler>()
            .AddRequestHandler<ListAccessPrincipalsHandler>()
            .AddRequestHandler<ListAccessReviewCampaignsHandler>()
            .AddRequestHandler<OpenAccessPopulationHandler>()
            .AddRequestHandler<PreviewAccessPopulationHandler>()
            .AddRequestHandler<PreviewBulkAccessDecisionHandler>()
            .AddRequestHandler<ProposeAccessExpectationHandler>()
            .AddRequestHandler<RecordAccessDecisionHandler>()
            .AddRequestHandler<ExemptAccessExpectationHandler>()
            .AddRequestHandler<ExemptMissingAccessPopulationHandler>()
            .AddRequestHandler<RecordAccessPopulationFactsHandler>()
            .AddRequestHandler<RecordAccessRemediationChangeHandler>()
            .AddRequestHandler<ReassignAccessReviewResponsibilityHandler>()
            .AddRequestHandler<ExemptAccessRemediationHandler>()
            .AddRequestHandler<MaterializeAccessReviewItemHandler>()
            .AddRequestHandler<AuthorizeAccessReviewItemCampaignCompletionUseHandler>()
            .AddRequestHandler<SettleAccessReviewItemCampaignCompletionUseHandler>()
            .AddRequestHandler<CompleteAccessReviewCampaignClosureHandler>()
            .AddRequestHandler<AbortAccessReviewCampaignCompletionHandler>()
            .AddRequestHandler<RecordBulkAccessDecisionHandler>()
            .AddRequestHandler<MaterializeAccessReviewDecisionBatchHandler>()
            .AddRequestHandler<ReserveAccessReviewItemDecisionHandler>()
            .AddRequestHandler<ApplyAccessReviewItemDecisionHandler>()
            .AddRequestHandler<PublishAccessReviewDecisionBatchHandler>()
            .AddRequestHandler<SettleAccessReviewItemDecisionHandler>()
            .AddRequestHandler<FenceAccessReviewItemDecisionHandler>()
            .AddRequestHandler<CompleteAccessReviewDecisionBatchCancellationHandler>()
            .AddRequestHandler<CancelAccessReviewDecisionBatchHandler>()
            .AddRequestHandler<VerifyAccessRemediationHandler>()
            .AddRequestAuthorizer<AccessReviewAuthorizer>()
            .AddRequestHandler<DefineControlEvaluationPlanHandler>()
            .AddRequestHandler<GetControlEvaluationPlanVersionHandler>()
            .AddRequestHandler<ListControlEvaluationPlanVersionsHandler>()
            .AddRequestHandler<StartControlEvaluationHandler>()
            .AddRequestHandler<RecordControlEvaluationStepHandler>()
            .AddRequestHandler<DisposeControlEvaluationDeviationHandler>()
            .AddRequestHandler<SubmitControlEvaluationHandler>()
            .AddRequestHandler<ReviewControlEvaluationHandler>()
            .AddRequestHandler<GetControlEvaluationHandler>()
            .AddRequestHandler<ListControlEvaluationsHandler>()
            .AddRequestHandler<RaiseEvaluationDeviationFindingHandler>()
            .AddRequestHandler<ProposeControlSuccessorHandler>()
            .AddRequestHandler<ProposeControlRetirementHandler>()
            .AddRequestHandler<PreviewControlImpactHandler>()
            .AddRequestHandler<RetireControlHandler>()
            .AddRequestHandler<WithdrawControlProposalHandler>()
            .AddRequestHandler<DesignateControlOwnerPersonHandler>()
            .AddRequestHandler<CreateCommitmentDraftHandler>()
            .AddRequestHandler<ReviseCommitmentDraftHandler>()
            .AddRequestHandler<GetCommitmentDraftHandler>()
            .AddRequestHandler<ListCommitmentDraftsHandler>()
            .AddRequestHandler<ListCommitmentDraftRevisionsHandler>()
            .AddRequestHandler<GetCommitmentDraftRevisionHandler>()
            .AddRequestHandler<ReviewCommitmentDraftHandler>()
            .AddRequestHandler<ApproveCommitmentDraftHandler>()
            .AddRequestHandler<RetireCommitmentHandler>()
            .AddRequestHandler<PreviewCommitmentImpactHandler>()
            .AddRequestHandler<GetCommitmentVersionHandler>()
            .AddRequestHandler<GetEffectiveCommitmentVersionHandler>()
            .AddRequestHandler<ListCommitmentVersionsHandler>()
            .AddRequestHandler<ListCommitmentDecisionsHandler>()
            .AddRequestHandler<CreatePolicyDraftHandler>()
            .AddRequestHandler<RevisePolicyDraftHandler>()
            .AddRequestHandler<ProposePolicySuccessorHandler>()
            .AddRequestHandler<DiscardPolicyDraftHandler>()
            .AddRequestHandler<ReviewPolicyDraftHandler>()
            .AddRequestHandler<ApprovePolicyHandler>()
            .AddRequestHandler<ConfirmPolicyReviewHandler>()
            .AddRequestHandler<ProposePolicyRetirementHandler>()
            .AddRequestHandler<ApprovePolicyRetirementHandler>()
            .AddRequestHandler<GetPolicyHandler>()
            .AddRequestHandler<ListPoliciesHandler>()
            .AddRequestHandler<GetPolicyVersionHandler>()
            .AddRequestHandler<GetEffectivePolicyVersionHandler>()
            .AddRequestHandler<ListPolicyVersionsHandler>()
            .AddRequestHandler<ListPolicyDecisionsHandler>()
            .AddRequestHandler<PreviewPolicyImpactHandler>()
            .AddRequestHandler<DefineTrainingRequirementHandler>()
            .AddRequestHandler<ReviseTrainingRequirementHandler>()
            .AddRequestHandler<GetTrainingRequirementHandler>()
            .AddRequestHandler<ListTrainingRequirementsHandler>()
            .AddRequestHandler<LaunchPolicyCampaignHandler>()
            .AddRequestHandler<LaunchTrainingCampaignHandler>()
            .AddRequestHandler<ReconcileCampaignAudienceHandler>()
            .AddRequestHandler<AcknowledgePolicyHandler>()
            .AddRequestHandler<RecordTrainingCompletionHandler>()
            .AddRequestHandler<ApproveCampaignWaiverHandler>()
            .AddRequestHandler<CloseCampaignHandler>()
            .AddRequestHandler<GetCampaignHandler>()
            .AddRequestHandler<ListCampaignsHandler>()
            .AddRequestHandler<ListCampaignParticipantsHandler>()
            .AddRequestHandler<ListCampaignAmendmentsHandler>()
            .AddRequestHandler<ApplyPolicyParticipantResultHandler>()
            .AddRequestHandler<AuthorizePolicyCampaignParticipantCampaignClosureUseHandler>()
            .AddRequestHandler<SettlePolicyCampaignParticipantCampaignClosureUseHandler>()
            .AddRequestHandler<CompletePolicyCampaignClosureHandler>()
            .AddRequestHandler<AbortPolicyCampaignClosureHandler>()
            .AddRequestHandler<CreateRiskDraftHandler>()
            .AddRequestHandler<ReviseRiskDraftHandler>()
            .AddRequestHandler<GetRiskDraftHandler>()
            .AddRequestHandler<ListRiskDraftsHandler>()
            .AddRequestHandler<ListRiskDraftRevisionsHandler>()
            .AddRequestHandler<GetRiskDraftRevisionHandler>()
            .AddRequestHandler<PublishRiskMethodVersionHandler>()
            .AddRequestHandler<GetRiskMethodHandler>()
            .AddRequestHandler<GetRiskMethodVersionHandler>()
            .AddRequestHandler<RecordRiskAssessmentHandler>()
            .AddRequestHandler<ChooseRiskTreatmentHandler>()
            .AddRequestHandler<AcceptRiskHandler>()
            .AddRequestHandler<GetRiskEvaluationHandler>()
            .AddRequestHandler<ListRiskEvaluationHistoryHandler>()
            .AddRequestHandler<AssignRiskOwnerHandler>()
            .AddRequestHandler<ProposeRiskControlTreatmentHandler>()
            .AddRequestHandler<ReviewRiskControlTreatmentHandler>()
            .AddRequestHandler<RetireRiskControlTreatmentHandler>()
            .AddRequestHandler<GetRiskGovernanceHandler>()
            .AddRequestHandler<AddRiskTreatmentActionHandler>()
            .AddRequestHandler<ReviseRiskTreatmentActionHandler>()
            .AddRequestHandler<CancelRiskTreatmentActionHandler>()
            .AddRequestHandler<SubmitRiskTreatmentActionCompletionHandler>()
            .AddRequestHandler<ReviewRiskTreatmentActionCompletionHandler>()
            .AddRequestHandler<RaiseRiskReassessmentTriggersHandler>()
            .AddRequestAuthorizer<RiskReassessmentReactionAuthorizer>()
            .AddRequestHandler<CompleteRiskTreatmentActionReviewHandler>()
            .AddRequestHandler<AbortRiskTreatmentActionReviewHandler>()
            .AddRequestAuthorizer<RiskActionReceiverAuthorizer>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.AuthorizeEvidenceRequestActionCompletionUseHandler>()
            .AddRequestHandler<Badger.Features.Evidence.Handlers.SettleEvidenceRequestActionCompletionUseHandler>()
            .AddRequestAuthorizer<Badger.Features.Evidence.Authorizers.EvidenceRequestReceiverAuthorizer>()
            .AddRequestHandler<GetMethodologyTemplateVersionHandler>()
            .AddRequestHandler<ListMethodologyTemplatesHandler>()
            .AddRequestHandler<GetMethodologyTemplateLineHandler>()
            .AddRequestHandler<GetMethodologyTemplateVersionV2Handler>()
            .AddRequestHandler<ListMethodologyTemplatesV2Handler>()
            .AddRequestHandler<CreateMethodologyTemplateHandler>()
            .AddRequestHandler<ReviseMethodologyTemplateDraftHandler>()
            .AddRequestHandler<ReviseMethodologyTemplateDraftV3Handler>()
            .AddRequestHandler<ReviewMethodologyTemplateDraftHandler>()
            .AddRequestHandler<ApproveMethodologyTemplateDraftHandler>()
            .AddRequestHandler<DiscardMethodologyTemplateDraftHandler>()
            .AddRequestHandler<StartMethodologyTemplateDraftHandler>()
            .AddRequestHandler<PublishMethodologyTemplateVersionHandler>()
            .AddRequestHandler<CloseMethodologyTemplateDraftHandler>()
            .AddRequestAuthorizer<Badger.Features.MethodologyTemplates.Authorizers.MethodologyTemplateLineReactionAuthorizer>()
            .AddRequestAuthorizer<Badger.Features.MethodologyTemplates.Authorizers.MethodologyTemplateDraftCommandAuthorizer>()
            .AddRequestHandler<ReviewMethodologyTemplateHandler>()
            .AddRequestHandler<ApproveMethodologyTemplateVersionHandler>()
            .AddRequestHandler<RetireMethodologyTemplateHandler>()
            .AddRequestHandler<GetTemplateApplicationHandler>()
            .AddRequestHandler<ApplyMethodologyTemplateHandler>()
            .AddRequestHandler<OpenTemplateVersionApplicationHandler>()
            .AddRequestHandler<OpenMethodologyTemplateDraftHandler>()
            .AddRequestAuthorizer<Badger.Features.MethodologyTemplates.Authorizers.MethodologyTemplateDraftOpeningAuthorizer>()
            .AddRequestHandler<RecordTemplateEntryOutcomeHandler>()
            .AddRequestAuthorizer<Badger.Features.MethodologyTemplates.Authorizers.TemplateVersionApplicationAuthorizer>()
            .AddRequestHandler<ProposeTemplateSuccessorAdoptionHandler>()
            .AddRequestHandler<RecordTemplateSuccessorDispositionHandler>()
            .AddRequestHandler<ProposeDeidentifiedTemplateContributionHandler>()
            .AddRequestHandler<ReviewTemplateContributionHandler>()
            .AddRequestHandler<AcceptTemplateContributionHandler>()
            .AddRequestHandler<ReviseProgramHandler>()
            .AddRequestHandler<ProposeProgramRolloverHandler>()
            .AddRequestHandler<ApproveProgramRolloverHandler>()
            .AddRequestHandler<SelectProgramCriteriaEditionHandler>()
            .AddRequestHandler<GetProgramHandler>()
            .AddRequestHandler<ListProgramsHandler>()
            .AddRequestHandler<ListProgramRevisionsHandler>()
            .AddRequestHandler<GetProgramRevisionHandler>()
            .AddRequestHandler<GetProgramSetupWorkHandler>()
            .AddRequestHandler<CreateClientServiceHandler>()
            .AddRequestHandler<ReviseClientServiceHandler>()
            .AddRequestHandler<RetireClientServiceHandler>()
            .AddRequestHandler<GetClientServiceHandler>()
            .AddRequestHandler<ListClientServicesHandler>()
            .AddRequestHandler<ListProgramClientServicesHandler>()
            .AddRequestHandler<ListClientServiceRevisionsHandler>()
            .AddRequestHandler<GetClientServiceRevisionHandler>()
            .AddRequestHandler<CreateBoundaryHandler>()
            .AddRequestHandler<DraftBoundaryHandler>()
            .AddRequestHandler<ReviewBoundaryDraftHandler>()
            .AddRequestHandler<ReviseBoundaryDraftHandler>()
            .AddRequestHandler<DiscardBoundaryDraftHandler>()
            .AddRequestHandler<GetBoundaryHandler>()
            .AddRequestHandler<ListProgramBoundariesHandler>()
            .AddRequestHandler<GetBoundaryVersionHandler>()
            .AddRequestHandler<ListBoundaryVersionsHandler>()
            .AddRequestHandler<GetEffectiveBoundaryVersionHandler>()
            .AddRequestHandler<GetBoundaryDecisionHandler>()
            .AddRequestHandler<ListBoundaryDecisionsHandler>()
            .AddRequestHandler<PreviewBoundaryImpactHandler>()
            .AddRequestHandler<ReviewBoundaryHandler>()
            .AddRequestHandler<ApproveBoundaryHandler>()
            .AddRequestHandler<RecordSeparationOfDutiesWaiverHandler>()
            .AddRequestHandler<ApproveSeparationOfDutiesWaiverHandler>()
            .AddRequestHandler<GetSeparationOfDutiesWaiverHandler>()
            .AddRequestHandler<AssignResponsibilityHandler>()
            .AddRequestHandler<RevokeResponsibilityHandler>()
            .AddRequestHandler<ListResponsibilitiesHandler>()
            .AddRequestHandler<ListMemberResponsibilitiesHandler>()
            .AddRequestHandler<PreviewResponsibilityConflictsHandler>()
            .AddRequestHandler<ProposeBoundarySuccessorHandler>()
            .AddRequestHandler<FreezeProgramScopeSnapshotHandler>()
            .AddRequestHandler<AmendProgramScopeSnapshotHandler>()
            .AddRequestHandler<GetSnapshotHandler>()
            .AddRequestHandler<VerifyProgramScopeSnapshotHandler>()
            .AddRequestHandler<RegenerateProgramScopeSnapshotManifestHandler>()
            .AddRequestHandler<ListProgramSnapshotsHandler>()
            .AddRequestHandler<FreezeWorkforceRosterSnapshotHandler>()
            .AddRequestHandler<AmendWorkforceRosterSnapshotHandler>()
            .AddRequestHandler<GetWorkforceRosterSnapshotHandler>()
            .AddRequestHandler<GetWorkforceRosterSnapshotAsOfHandler>()
            .AddRequestHandler<ListWorkforceRosterSnapshotsHandler>()
            .AddRequestHandler<RegenerateWorkforceRosterSnapshotManifestHandler>()
            .AddRequestAuthorizer<ProgramManagementAuthorizer>()
            .AddRequestAuthorizer<ClientManagementMutationAuthorizer>()
            .AddRequestAuthorizer<RestrictedComplianceRecordMutationAuthorizer>()
            .AddRequestAuthorizer<ClientRbacMutationAuthorizer>()
            .AddRequestAuthorizer<SeparationOfDutiesWaiverAuthorizer>()
            .AddRequestHandler<RegisterTenantHandler>()
            .AddRequestAuthorizer<RegisterTenantAuthorizer>()
            .AddRequestHandler<GrantPlatformOperatorHandler>()
            .AddRequestHandler<RevokePlatformOperatorHandler>()
            .AddRequestHandler<DesignatePlatformPrimaryHandler>()
            .AddRequestHandler<ReleasePlatformPrimaryHandler>()
            .AddRequestHandler<GetPlatformOperatorStateHandler>()
            .AddRequestHandler<ReconcilePlatformPrimarySignalHandler>()
            .AddRequestAuthorizer<PlatformPrimarySignalAuthorizer>()
            .AddRequestHandler<ListPlatformOperatorsHandler>()
            .AddRequestHandler<SuspendTenantHandler>()
            .AddRequestHandler<ReactivateTenantHandler>()
            .AddRequestHandler<OffboardTenantHandler>()
            .AddRequestHandler<InviteTenantMemberHandler>()
            .AddRequestHandler<InviteOrganizationMemberHandler>()
            .AddRequestHandler<InviteGuestConsultantHandler>()
            .AddRequestHandler<ListTenantInvitationsHandler>()
            .AddRequestHandler<GetTeamMemberAccessHandler>()
            .AddRequestAuthorizer<GuestInvitationReactionAuthorizer>()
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
            .AddReactor<TenantInvitationReactor>("TenantInvitation", EventStreamPattern.ForTenant("tenant-invitations"), options =>
            {
                // Activation can wait for membership and permission projectors on another host.
                // Keep replay gaps short after the local transient retry window expires. A long
                // outage for one tenant must never fault the worker host (#430); permanent
                // failures are bounded by TenantActivationPolicy instead.
                options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
            })
            .AddReactor<TenantInvitationDeliveryProcessReactor>("TenantInvitationDeliveryProcessV1", EventStreamPattern.ForTenant("tenant-invitations"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<EvidenceArtifactInspectionEffectsReactor>(EvidenceArtifactInspectionEffectsReactor.WorkloadName, EventStreamPattern.ForTenant(EvidenceStreams.Area))
            .AddReactor<EmailReservationReactor>("EmailReservation", EventStreamPattern.ForPattern("bdgrz", "user-identities"))
            .AddReactor<EmailChallengeDeliveryReactor>("EmailChallengeDeliveryV1", EventStreamPattern.ForPattern("bdgrz", "email-addresses"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<IdentityRecoveryAcceptanceReactor>("IdentityRecoveryAcceptanceV1", EventStreamPattern.ForPattern("bdgrz", "email-addresses"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddProjector<MethodologyTemplateDirectoryProjector, IMethodologyTemplateDirectoryProjection>(new CheckpointIdentity(CassieMethodologyTemplateDirectory.ProjectorName, CassieMethodologyTemplateDirectory.Pattern))
            .AddReactor<Badger.Features.MethodologyTemplates.Reactors.MethodologyTemplateDraftOpeningReactor>(Badger.Features.MethodologyTemplates.Reactors.MethodologyTemplateDraftOpeningReactor.WorkloadName, EventStreamPattern.ForPattern(MethodologyTemplate.Realm, MethodologyTemplate.Area))
            .AddReactor<Badger.Features.MethodologyTemplates.Reactors.MethodologyTemplateDraftConclusionReactor>(Badger.Features.MethodologyTemplates.Reactors.MethodologyTemplateDraftConclusionReactor.WorkloadName, EventStreamPattern.ForPattern(MethodologyTemplate.Realm, MethodologyTemplateDraft.Area))
            .AddReactor<Badger.Features.Remediation.Reactors.CorrectiveActionOutcomeReactor>(Badger.Features.Remediation.Reactors.CorrectiveActionOutcomeReactor.WorkloadName, EventStreamPattern.ForTenant(CorrectiveAction.Area))
            .AddReactor<Badger.Features.MethodologyTemplates.Reactors.TemplateVersionApplicationOpeningReactor>(Badger.Features.MethodologyTemplates.Reactors.TemplateVersionApplicationOpeningReactor.WorkloadName, EventStreamPattern.ForTenant(TemplateApplication.Area))
            .AddProjector<ObservationPeriodDirectoryProjector, IObservationPeriodDirectoryProjection>(new CheckpointIdentity(FitzObservationPeriodDirectory.ProjectorName, EventStreamPattern.ForTenant(TypeIIPeriod.Area)))
            .AddProjector<AuditPackageDirectoryProjector, IAuditPackageDirectoryProjection>(new CheckpointIdentity(FitzAuditPackageDirectory.ProjectorName, EventStreamPattern.ForTenant(AuditPackageManifest.Area)))
            .AddProjector<AuditorRequestDirectoryProjector, IAuditorRequestDirectoryProjection>(new CheckpointIdentity(FitzAuditorRequestDirectory.ProjectorName, EventStreamPattern.ForTenant(AuditorRequest.Area)))
            .AddProjector<PlatformUserDirectoryProjector, IPlatformUserDirectoryProjection>(new CheckpointIdentity("PlatformUserDirectoryV2", EventStreamPattern.ForPattern("bdgrz", "user-identities")))
            .AddProjector<IdentityDirectoryProjector, IUserIdentityDirectoryProjection>(new CheckpointIdentity("UserIdentityDirectory", EventStreamPattern.ForPattern("bdgrz", "user-identities")))
            .AddProjector<EmailAddressDirectoryProjector, IEmailAddressDirectoryProjection>(new CheckpointIdentity("EmailAddressDirectory", EventStreamPattern.ForPattern("bdgrz", "email-addresses")))
            .AddReactor<PrimaryOrgAdminReactor>("PrimaryOrgAdminV1", EventStreamPattern.ForTenant("primary-org-admins"))
            .AddReactor<PrimaryMemberOutcomeReactor>("PrimaryMemberOutcomeV1", EventStreamPattern.ForTenant("rbac-members"))
            .AddReactor<TenantRbacBootstrapReactor>("TenantRbacBootstrap", EventStreamPattern.ForPattern("bdgrz", "tenants"))
            // Either the completed primary designation or confirmed slug may arrive last.
            .AddReactor<TenantSlugActivationReactor>("TenantSlugActivationV1", EventStreamPattern.ForPattern("bdgrz", "tenants"), options =>
                {
                    options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                    options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
                })
            // A primary activation failure cannot hold the global RBAC bootstrap cursor.
            .AddReactor<TenantSelfServiceActivationReactor>("TenantSelfServiceActivationV2", EventStreamPattern.ForTenant("primary-org-admins"), options =>
                {
                    options.MaximumFailureDelay = TimeSpan.FromSeconds(2);
                    options.FailureAttemptLimit = TenantActivationPolicy.WorkloadFailureAttemptLimit;
                })
            .AddReactor<FirmStaffRegistrationReactor>(FirmStaffRegistrationReactor.WorkloadName, EventStreamPattern.ForPattern(FirmStaffContent.Realm, FirmStaffRecord.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ProfessionalDutyChangeReactor>(ProfessionalDutyChangeReactor.WorkloadName, EventStreamPattern.ForPattern(ProfessionalDutyContent.Realm,
            FirmProfessionalDutyDesignation.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ClientIndependencePreviewReactor>(ClientIndependencePreviewReactor.WorkloadName, EventStreamPattern.ForTenant(ClientServiceIndependence.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<EngagementPersonalDecisionReactor>(EngagementPersonalDecisionReactor.WorkloadName, EventStreamPattern.ForTenant(ServiceEngagementIndependence.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<EngagementAcceptanceReactor>(EngagementAcceptanceReactor.WorkloadName, EventStreamPattern.ForTenant(ServiceEngagementIndependence.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<TypeIIRangeReactor>(TypeIIRangeReactor.WorkloadName, EventStreamPattern.ForTenant(TypeIIPeriod.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<TypeIIRangeReleaseReactor>(TypeIIRangeReleaseReactor.WorkloadName, EventStreamPattern.ForTenant(TypeIIPeriod.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ControlOccurrenceFanOutReactor>(ControlOccurrenceFanOutReactor.WorkloadName, EventStreamPattern.ForTenant(TypeIIPeriod.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ReadinessRunReactor>(ReadinessRunReactor.WorkloadName, EventStreamPattern.ForTenant(ProgramReadiness.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ReadinessDecisionReactor>(ReadinessDecisionReactor.WorkloadName, EventStreamPattern.ForTenant(ProgramReadiness.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewLaunchFanOutReactor>(AccessReviewLaunchFanOutReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewCompletionReactor>(AccessReviewCompletionReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewCompletionSettlementReactor>(AccessReviewCompletionSettlementReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditPackageBuildProcessReactor>(AuditPackageBuildProcessReactor.WorkloadName, EventStreamPattern.ForTenant(AuditPackageManifest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditPackageDeliveryAdmissionReactor>(AuditPackageDeliveryAdmissionReactor.WorkloadName, EventStreamPattern.ForTenant(AuditPackageManifest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<FindingClosureReactor>(FindingClosureReactor.WorkloadName, EventStreamPattern.ForTenant(FindingAggregate.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditorRequestResolutionReactor>(AuditorRequestResolutionReactor.WorkloadName, EventStreamPattern.ForTenant(AuditorRequest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditorResponseMaterializationReactor>(AuditorResponseMaterializationReactor.WorkloadName, EventStreamPattern.ForTenant(AuditorRequest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditorCommentMaterializationReactor>(AuditorCommentMaterializationReactor.WorkloadName, EventStreamPattern.ForTenant(AuditorRequest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AuditorSampleSelectionMaterializationReactor>(AuditorSampleSelectionMaterializationReactor.WorkloadName, EventStreamPattern.ForTenant(AuditorRequest.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<CorrectiveActionMaterializationReactor>(CorrectiveActionMaterializationReactor.WorkloadName, EventStreamPattern.ForTenant(FindingAggregate.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<PolicyParticipantResultReactor>(PolicyParticipantResultReactor.WorkloadName, EventStreamPattern.ForTenant(PolicyDistributionCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<PolicyCampaignClosureReactor>(PolicyCampaignClosureReactor.WorkloadName, EventStreamPattern.ForTenant(PolicyDistributionCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewBulkAdmissionReactor>(AccessReviewBulkAdmissionReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewCampaign.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewBulkCancellationReactor>(AccessReviewBulkCancellationReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewDecisionBatch.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewBulkCancellationCompletionReactor>(AccessReviewBulkCancellationCompletionReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewDecisionBatch.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AccessReviewBulkSettlementReactor>(AccessReviewBulkSettlementReactor.WorkloadName, EventStreamPattern.ForTenant(AccessReviewDecisionBatch.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AdvisorFeedbackMaterializationReactor>(AdvisorFeedbackMaterializationReactor.WorkloadName, EventStreamPattern.ForTenant(AdvisorHandoff.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<FirmStaffStatusReevaluationReactor>(FirmStaffStatusReevaluationReactor.WorkloadName, EventStreamPattern.ForPattern(FirmStaffContent.Realm, FirmStaffRecord.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<AcceptedStaffDirectoryReconciliationReactor>(AcceptedStaffDirectoryReconciliationReactor.WorkloadName, EventStreamPattern.ForTenant(ServiceEngagementIndependence.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ImportSourceAdmissionReactor>(ImportSourceAdmissionReactor.WorkloadName, EventStreamPattern.ForTenant(ApplicationImportBatch.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<ImportCancellationReactor>(ImportCancellationReactor.WorkloadName, EventStreamPattern.ForTenant(ApplicationImportBatch.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<TenantSlugReactor>("TenantSlug", EventStreamPattern.ForPattern("bdgrz", "tenant-slugs"))
            .AddReactor<RiskMethodReassessmentReactor>(RiskMethodReassessmentReactor.WorkloadName, EventStreamPattern.ForTenant("risk-methods"), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<BoundaryRiskReassessmentReactor>(BoundaryRiskReassessmentReactor.WorkloadName, EventStreamPattern.ForTenant("boundaries"), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<RiskActionCompletionReviewReactor>(RiskActionCompletionReviewReactor.WorkloadName, EventStreamPattern.ForTenant(RiskTreatmentAction.Area), options => { options.FailureAttemptLimit = int.MaxValue; options.MaximumFailureDelay = TimeSpan.FromSeconds(2); })
            .AddReactor<TeamCleanupReactor>("TeamCleanup", EventStreamPattern.ForTenant("rbac-teams"))
            .AddReactor<ProviderChangeAcceptedReactor>("ProviderChangeAcceptedV1", EventStreamPattern.ForTenant(Provider.Area), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<LocationChangeAcceptedReactor>("LocationChangeAcceptedV1", EventStreamPattern.ForTenant(InventoryRegisters.Area), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<OperationalProcessChangeAcceptedReactor>("OperationalProcessChangeAcceptedV1", EventStreamPattern.ForTenant(InventoryRegisters.Area), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<ProviderReviewReactor>(ProviderReviewReactor.WorkloadName, EventStreamPattern.ForTenant(ProviderAssuranceStreams.Area), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<ProviderRiskAcceptanceLinkReactor>(ProviderRiskAcceptanceLinkReactor.WorkloadName, EventStreamPattern.ForTenant(ProviderAssuranceStreams.Area), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorWithdrawalReactor>("AdministratorWithdrawalV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorAssignmentWithdrawalReactor>("AdministratorAssignmentWithdrawalV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorRestorationReactor>("AdministratorRestorationV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorAssignmentRestorationReactor>("AdministratorAssignmentRestorationV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorNeutralMemberMutationReactor>("AdministratorNeutralMemberMutationV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<AdministratorNeutralAssignmentMutationReactor>("AdministratorNeutralAssignmentMutationV1", EventStreamPattern.ForTenant("rbac-manager-guard"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<MemberRetirementReactor>("MemberRetirementV1", EventStreamPattern.ForTenant("rbac-members"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<RetiredTeamAssignmentReactor>("RetiredTeamAssignmentV1", EventStreamPattern.ForTenant("rbac-team-members"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<RetiredMemberGrantReactor>("RetiredMemberGrantV1", EventStreamPattern.ForTenant("access-grants"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddReactor<RoleCleanupReactor>("RoleCleanup", EventStreamPattern.ForTenant("rbac-roles"))
            .AddReactor<ControlOccurrenceFindingReactor>(ControlOccurrenceFindingReactor.WorkloadName, EventStreamPattern.ForTenant(ControlOccurrence.Area))
            .AddReactor<LinkImpactReviewWorkReactor>(LinkImpactReviewWorkReactor.WorkloadName, EventStreamPattern.ForTenant(SignificantChange.Area))
            .AddReactor<SystemDescriptionDecisionReactor>(SystemDescriptionDecisionReactor.WorkloadName, EventStreamPattern.ForTenant("system-descriptions"))
            .AddReactor<ControlEvaluationDeviationFindingReactor>(ControlEvaluationDeviationFindingReactor.WorkloadName, EventStreamPattern.ForTenant(ControlEvaluation.Area))
            .AddProjector<ActualStaffEngagementLocatorProjector, IActualStaffEngagementLocatorProjection>(new CheckpointIdentity(ActualStaffEngagementLocatorProjector.WorkloadName, EventStreamPattern.ForTenant(ServiceEngagementIndependence.Area)))
            .AddProjector<PermissionProjector, IPermissionProjection>(new CheckpointIdentity("PermissionProjection", EventStreamPattern.ForTenant()))
            .AddProjector<TeamDirectoryProjector, ITeamDirectoryProjection>(new CheckpointIdentity("TeamDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<TeamMemberDirectoryProjector, ITeamMemberDirectoryProjection>(new CheckpointIdentity("TeamMemberDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<RoleDirectoryProjector, IRoleDirectoryProjection>(new CheckpointIdentity("RoleDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<RolePermissionDirectoryProjector, IRolePermissionDirectoryProjection>(new CheckpointIdentity("RolePermissionDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<RoleTeamDirectoryProjector, IRoleTeamDirectoryProjection>(new CheckpointIdentity("RoleTeamDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<TeamRoleDirectoryProjector, ITeamRoleDirectoryProjection>(new CheckpointIdentity("TeamRoleDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<FirmStaffDirectoryProjector, IFirmStaffDirectoryProjection>(new CheckpointIdentity(FitzFirmStaffDirectory.ProjectorName, EventStreamPattern.ForPattern(FirmStaffContent.Realm, FirmStaffRecord.Area)))
            .AddProjector<FirmProfessionalDutyDirectoryProjector, IFirmProfessionalDutyDirectoryProjection>(new CheckpointIdentity(FitzFirmProfessionalDutyDirectory.ProjectorName, EventStreamPattern.ForPattern(ProfessionalDutyContent.Realm,
            FirmProfessionalDutyDesignation.Area)))
            .AddProjector<TenantDirectoryProjector, ITenantDirectoryProjection>(new CheckpointIdentity("TenantDirectory", EventStreamPattern.ForPattern("bdgrz", "tenants")))
            .AddProjector<TenantMembershipProjector, ITenantMembershipDirectoryProjection>(new CheckpointIdentity("TenantMembership", EventStreamPattern.ForTenant("rbac-members")))
            .AddProjector<TenantInvitationDirectoryProjector, ITenantInvitationDirectoryProjection>(new CheckpointIdentity("TenantInvitationDirectory", EventStreamPattern.ForTenant("tenant-invitations")))
            .AddProjector<ProgramDirectoryProjector, IProgramDirectoryProjection>(new CheckpointIdentity("ProgramDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<ExaminationEngagementDirectoryProjector, IExaminationEngagementDirectoryProjection>(new CheckpointIdentity(FitzExaminationEngagementDirectory.ProjectorName, EventStreamPattern.ForTenant("examinations")))
            .AddProjector<SignificantChangeDirectoryProjector, ISignificantChangeDirectoryProjection>(new CheckpointIdentity(SignificantChangeDirectoryProjector.ProjectorName, EventStreamPattern.ForTenant(SignificantChange.Area)))
            .AddProjector<ComplianceIncidentDirectoryProjector, IComplianceIncidentDirectoryProjection>(new CheckpointIdentity(ComplianceIncidentDirectoryProjector.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<AdvisorHandoffDirectoryProjector, IAdvisorHandoffDirectoryProjection>(new CheckpointIdentity(FitzAdvisorHandoffDirectory.ProjectorName, EventStreamPattern.ForTenant(AdvisorHandoff.Area)))
            .AddProjector<AdvisorFeedbackWorkItemProjector, IAdvisorFeedbackWorkItemProjection>(new CheckpointIdentity(FitzAdvisorFeedbackWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant(AdvisorFeedbackThread.Area)))
            .AddProjector<ControlDraftDirectoryV2Projector, IControlDraftDirectoryProjection>(new CheckpointIdentity(FitzControlDraftDirectoryV2.ProjectorName, EventStreamPattern.ForTenant(ControlDraft.Area)))
            .AddProjector<ControlDraftHistoryDirectoryV1Projector, IControlDraftHistoryDirectoryProjection>(new CheckpointIdentity(FitzControlDraftHistoryDirectoryV1.ProjectorName, EventStreamPattern.ForTenant(ControlDraft.Area)))
            .AddProjector<CommitmentDraftDirectoryProjector, ICommitmentDraftDirectoryProjection>(new CheckpointIdentity(FitzCommitmentDraftDirectory.ProjectorName, EventStreamPattern.ForTenant("commitment-drafts")))
            .AddProjector<PolicyDirectoryProjector, IPolicyDirectoryProjection>(new CheckpointIdentity(FitzPolicyDirectory.ProjectorName, EventStreamPattern.ForTenant("policies")))
            .AddProjector<PolicyDecisionWorkItemProjector, IPolicyDecisionWorkItemProjection>(new CheckpointIdentity(FitzPolicyDecisionWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("policies")))
            .AddProjector<PolicyCampaignWorkItemProjector, IPolicyCampaignWorkItemProjection>(new CheckpointIdentity(FitzPolicyCampaignWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<CampaignDirectoryProjector, ICampaignDirectoryProjection>(new CheckpointIdentity(FitzCampaignDirectory.ProjectorName, EventStreamPattern.ForTenant("policy-distribution-campaigns")))
            .AddProjector<TrainingRequirementDirectoryProjector, ITrainingRequirementDirectoryProjection>(new CheckpointIdentity(FitzTrainingRequirementDirectory.ProjectorName, EventStreamPattern.ForTenant(TrainingRequirement.Area)))
            .AddProjector<CommitmentDraftHistoryDirectoryProjectorV1, ICommitmentDraftHistoryDirectoryProjection>(new CheckpointIdentity(FitzCommitmentDraftHistoryDirectoryV1.ProjectorName, EventStreamPattern.ForTenant("commitment-drafts")))
            .AddProjector<RiskDraftDirectoryProjector, IRiskDraftDirectoryProjection>(new CheckpointIdentity(FitzRiskDraftDirectory.ProjectorName, EventStreamPattern.ForTenant("risks")))
            .AddProjector<PersonDirectoryProjector, IPersonDirectoryProjection>(new CheckpointIdentity("PersonDirectoryV2", EventStreamPattern.ForTenant("people")))
            .AddProjector<TechnologyInventoryDirectoryProjector, ITechnologyInventoryProjection>(new CheckpointIdentity(FitzTechnologyInventoryDirectory.ProjectorName, EventStreamPattern.ForTenant(TechnologyInventoryStreams.Area)))
            .AddProjector<InventoryRegisterProjector, IInventoryRegisterProjection>(new CheckpointIdentity(FitzInventoryRegisterDirectory.ProjectorName, EventStreamPattern.ForTenant(InventoryRegisters.Area)))
            .AddProjector<WorkRelationshipDirectoryProjector, IWorkRelationshipDirectoryProjection>(new CheckpointIdentity("WorkRelationshipDirectoryV1", EventStreamPattern.ForTenant("work-relationships")))
            .AddProjector<WorkforceObservationProjector, IWorkforceObservationProjection>(new CheckpointIdentity("WorkforceObservationsV1", EventStreamPattern.ForTenant("work-relationships")))
            .AddProjector<WorkforceObservationResolutionProjector, IWorkforceObservationResolutionProjection>(new CheckpointIdentity("WorkforceObservationResolutionsV1", EventStreamPattern.ForTenant("workforce-observation-resolutions")))
            .AddProjector<WorkforceSourceProjector, IWorkforceSourceProjection>(new CheckpointIdentity("WorkforceSourcesV1", EventStreamPattern.ForTenant("workforce-source-observations")))
            .AddProjector<ServiceIdentityDirectoryProjector, IServiceIdentityDirectoryProjection>(new CheckpointIdentity("ServiceIdentityDirectoryV1", EventStreamPattern.ForTenant("service-identities")))
            .AddProjector<RiskDraftHistoryProjectorV1, IRiskDraftHistoryDirectoryProjection>(new CheckpointIdentity(FitzRiskDraftHistoryDirectoryV1.ProjectorName, EventStreamPattern.ForTenant("risks")))
            .AddProjector<RiskEvaluationDirectoryProjectorV1, IRiskEvaluationDirectoryProjection>(new CheckpointIdentity(FitzRiskEvaluationDirectory.ProjectorName, EventStreamPattern.ForTenant("risk-evaluations")))
            .AddProjector<ControlMappingDirectoryV1Projector, IControlMappingDirectoryProjection>(new CheckpointIdentity(FitzControlMappingDirectoryV1.ProjectorName, EventStreamPattern.ForTenant("control-criterion-mappings")))
            .AddProjector<CriterionApplicabilityDirectoryV1Projector, ICriterionApplicabilityDirectoryProjection>(new CheckpointIdentity(FitzCriterionApplicabilityDirectoryV1.ProjectorName, EventStreamPattern.ForTenant("criterion-applicability")))
            .AddProjector<ApplicationDirectoryProjector, IApplicationDirectoryProjection>(new CheckpointIdentity("ApplicationDirectoryV2", EventStreamPattern.ForTenant()))
            .AddProjector<ApplicationImportProjector, IApplicationImportDirectoryProjection>(new CheckpointIdentity("ApplicationImportDirectoryV1", EventStreamPattern.ForTenant(ApplicationImportBatch.Area)))
            .AddProjector<AccessPopulationDirectoryProjector, IAccessPopulationDirectoryProjection>(new CheckpointIdentity(AccessReviewDirectorySchema.PopulationProjector, EventStreamPattern.ForTenant(AccessPopulation.Area)))
            .AddProjector<AccessReviewCampaignDirectoryProjector, IAccessReviewCampaignDirectoryProjection>(new CheckpointIdentity(AccessReviewDirectorySchema.CampaignProjector, EventStreamPattern.ForTenant(AccessReviewCampaign.Area)))
            .AddProjector<AccessReviewCampaignImpactProjector, IAccessReviewCampaignImpactProjection>(new CheckpointIdentity(AccessReviewCampaignImpactSchema.Projector, EventStreamPattern.ForTenant(AccessReviewCampaign.Area)))
            .AddProjector<AccessReviewCampaignWorkItemProjector, IAccessReviewCampaignWorkItemProjection>(new CheckpointIdentity(FitzAccessReviewCampaignWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant(AccessReviewItem.Area)))
            .AddProjector<AccessReviewScopeDirectoryProjector, IAccessReviewScopeDirectoryProjection>(new CheckpointIdentity(AccessReviewScopeStreams.ProjectorName, EventStreamPattern.ForTenant(AccessReviewScopeStreams.Area)))
            .AddProjector<ApplicationBoundaryReferenceProjector, IApplicationBoundaryReferenceProjection>(new CheckpointIdentity("ApplicationBoundaryReferencesV3", EventStreamPattern.ForTenant("boundaries")))
            .AddProjector<ApplicationRelationshipProjector, IApplicationRelationshipProjection>(new CheckpointIdentity("ApplicationRelationshipsV1", EventStreamPattern.ForTenant("applications")))
            .AddProjector<ApplicationIncomingRelationshipProjector, IApplicationIncomingRelationshipProjection>(new CheckpointIdentity(ApplicationIncomingRelationshipProjector.ProjectorName, EventStreamPattern.ForTenant("applications")))
            .AddProjector<ApplicationControlDraftReferenceProjector, IApplicationControlDraftReferenceProjection>(new CheckpointIdentity("ApplicationControlDraftReferencesV1", EventStreamPattern.ForTenant("controls")))
            .AddProjector<ApplicationControlVersionReferenceProjector, IApplicationControlVersionReferenceProjection>(new CheckpointIdentity(FitzApplicationControlVersionReferenceDirectory.ProjectorName, EventStreamPattern.ForTenant("controls")))
            .AddProjector<ApplicationPolicyReferenceProjector, IApplicationPolicyReferenceProjection>(new CheckpointIdentity(FitzApplicationPolicyReferenceDirectory.ProjectorName, EventStreamPattern.ForTenant("policies")))
            .AddProjector<ApplicationEvidenceSourceReferenceProjector, IApplicationEvidenceSourceReferenceProjection>(new CheckpointIdentity(FitzApplicationEvidenceSourceReferenceDirectory.ProjectorName, EventStreamPattern.ForTenant("evidence-support")))
            .AddProjector<ProviderProjector, IProviderProjection>(new CheckpointIdentity(FitzProviderDirectory.ProjectorName, EventStreamPattern.ForTenant(Provider.Area)))
            .AddProjector<AssuranceProjector, IAssuranceProjection>(new CheckpointIdentity(FitzAssuranceDirectory.ProjectorName, EventStreamPattern.ForTenant(ProviderAssuranceStreams.Area)))
            .AddProjector<ClientServiceDirectoryProjector, IClientServiceDirectoryProjection>(new CheckpointIdentity("ClientServiceDirectory", EventStreamPattern.ForTenant()))
            .AddProjector<BoundaryDirectoryProjector, IBoundaryDirectoryProjection>(new CheckpointIdentity("BoundaryDirectoryV3", EventStreamPattern.ForTenant()))
            .AddProjector<BoundaryDecisionWorkItemProjector, IBoundaryDecisionWorkItemProjection>(new CheckpointIdentity(FitzBoundaryDecisionWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("boundaries")))
            .AddProjector<CommitmentDecisionWorkItemProjector, ICommitmentDecisionWorkItemProjection>(new CheckpointIdentity(FitzCommitmentDecisionWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("commitment-drafts")))
            .AddProjector<ControlDecisionWorkItemProjector, IControlDecisionWorkItemProjection>(new CheckpointIdentity(FitzControlDecisionWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("controls")))
            .AddProjector<EvidenceWorkItemProjector, IEvidenceWorkItemProjection>(new CheckpointIdentity(FitzEvidenceWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("evidence-requests")))
            .AddProjector<FindingClosureWorkItemProjector, IFindingClosureWorkItemProjection>(new CheckpointIdentity(CassieFindingClosureWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<CorrectiveActionWorkItemProjector, ICorrectiveActionWorkItemProjection>(new CheckpointIdentity(CassieCorrectiveActionWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<ControlEvaluationWorkItemProjector, IControlEvaluationWorkItemProjection>(new CheckpointIdentity(FitzControlEvaluationWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("control-evaluations")))
            .AddProjector<ControlOperatingPlanWorkItemProjector, IControlOperatingPlanWorkItemProjection>(new CheckpointIdentity(FitzControlOperatingPlanWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant(ControlOperatingPlan.Area)))
            .AddProjector<ControlOccurrenceWorkItemProjector, IControlOccurrenceWorkItemProjection>(new CheckpointIdentity(FitzControlOccurrenceWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<ControlCriterionMappingWorkItemProjector, IControlCriterionMappingWorkItemProjection>(new CheckpointIdentity(FitzControlMappingWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("control-criterion-mappings")))
            .AddProjector<CriterionApplicabilityWorkItemProjector, ICriterionApplicabilityWorkItemProjection>(new CheckpointIdentity(FitzCriterionApplicabilityWorkItemDirectory.ProjectorName, EventStreamPattern.ForTenant("criterion-applicability")))
            .AddProjector<ResponsibilitySetProjector, IResponsibilitySetProjection>(new CheckpointIdentity("ResponsibilitySetsV1", EventStreamPattern.ForTenant()))
            .AddProjector<MemberResponsibilityProjector, IMemberResponsibilityProjection>(new CheckpointIdentity(FitzMemberResponsibilityIndex.ProjectorName, EventStreamPattern.ForTenant()))
            .AddProjector<AccessGrantProjector, IAccessGrantProjection>(new CheckpointIdentity("AccessGrantsV1", EventStreamPattern.ForTenant()))
            .AddProjector<SnapshotDirectoryProjector, ISnapshotDirectoryProjection>(new CheckpointIdentity("SnapshotDirectory", EventStreamPattern.ForTenant("snapshots")))
            .AddProjector<PopulationSnapshotDirectoryProjector, IPopulationSnapshotDirectoryProjection>(new CheckpointIdentity("PopulationSnapshotDirectoryV2", EventStreamPattern.ForTenant("population-snapshots")))
            .AddProjector<CriteriaTextOverlayDirectoryProjector, ICriteriaTextOverlayDirectoryProjection>(new CheckpointIdentity(FitzCriteriaTextOverlayDirectory.ProjectorName, EventStreamPattern.ForTenant(CriteriaTextOverlay.Area)))
            .AddProjector<PlatformOperatorDirectoryProjector, IPlatformOperatorDirectoryProjection>(new CheckpointIdentity("PlatformOperatorDirectory", EventStreamPattern.ForPattern("bdgrz", "platform-operators")))
            .AddReactor<PlatformPrimarySignalReactor>("PlatformPrimarySignalV1", EventStreamPattern.ForPattern("bdgrz"), options => options.FailureAttemptLimit = int.MaxValue)
            .AddBadgerFitz(configuration)
            .RequireAuthorization(options => options.AllowAnonymous<StartIdentityRecovery>());

        portia.AddCriteriaAuthoringServices();
        portia.AddCriteriaWorkers();

        services.AddPersistenceSafety();
        services.AddHostedService<CassieReadModelStartup>();
        services.AddHostedService<PlatformOperatorBootstrap>();
        return portia;
    }
}
