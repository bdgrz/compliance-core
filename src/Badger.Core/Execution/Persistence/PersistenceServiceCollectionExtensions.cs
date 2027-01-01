using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.AuditPopulations.Readers;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Readers;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.Operations.Readers;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.Providers.Projections;
using Badger.Features.Providers.Readers;
using Badger.Features.SourceUse.Readers;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Work.Readers;
using Badger.Features.Workforce.Readers;
namespace Badger.Execution.Persistence;

static class PersistenceServiceCollectionExtensions
{
    public static void AddPersistenceSafety(this IServiceCollection services)
    {
        Decorate<IEventStore>(services, (provider, inner) =>
            new PersistenceEventStore(inner, provider.GetRequiredService<IDomainEventSerializer>()));
        Decorate<IKvClient>(services, (_, inner) => new PersistenceKvClient(inner));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new TypeIICalendarAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new SourceUseAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new MappingLineAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new AdvisorAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new AuditorRequestAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new AuditPackageManifestAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new AccessReviewAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new EvaluationAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ExaminationEngagementAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new PolicyCampaignAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ApplicationImportSourceAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ApplicationImportBatchAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new FirmStaffAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ProviderGapAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ProfessionalDutyAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new WorkDigestAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>(),
                provider.GetRequiredService<ISourceFactResolver>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new PracticeCommitmentAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new TemplateVersionApplicationAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ClientServiceAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ServiceEngagementAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new IdentityOwnerAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new WorkAssignmentAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new EvidenceRedactionAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>(),
                provider.GetRequiredService<IImmutableContentStore>(), provider.GetRequiredService<ISourceFactResolver>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ProgramAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new TenantManagerGuardAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>(),
                provider.GetRequiredService<IImmutableContentStore>(), provider.GetRequiredService<TimeProvider>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new WorkPreferenceAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new AuditPopulationAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>(),
                provider.GetRequiredService<IImmutableContentStore>(), provider.GetRequiredService<ISourceFactResolver>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new ProductClientServiceAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IAggregateReader>(services, (provider, inner) =>
            new Badger.Features.Workforce.Readers.PersonAggregateReader(inner, provider.GetRequiredService<IDomainEventReader>()));
        Decorate<IRequestBus>(services, (_, inner) => new PersistenceValidationRequestBus(inner));
    }

    // Keep the original registration keyed so DI still owns its lifetime/disposal, including custom stores.
    static void Decorate<T>(IServiceCollection services, Func<IServiceProvider, T, T> wrap) where T : class
    {
        var original = services.Last(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(T));
        var key = new object();
        services.Remove(original);
        if (original.ImplementationInstance is { } instance)
            services.Add(ServiceDescriptor.KeyedSingleton(typeof(T), key, instance));
        else if (original.ImplementationFactory is { } factory)
            services.Add(ServiceDescriptor.DescribeKeyed(typeof(T), key, (provider, _) => factory(provider), original.Lifetime));
        else
            services.Add(ServiceDescriptor.DescribeKeyed(typeof(T), key,
                original.ImplementationType ?? throw new InvalidOperationException("A persistence service requires an implementation."),
                original.Lifetime));
        services.Add(ServiceDescriptor.Describe(typeof(T),
            provider => wrap(provider, provider.GetRequiredKeyedService<T>(key)), original.Lifetime));
    }
}
