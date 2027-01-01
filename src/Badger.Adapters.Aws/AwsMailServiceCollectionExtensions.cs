using Amazon.SimpleEmailV2;
using Cntryl.Portia.Communications.Aws;
using Badger.Features.UserIdentities.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Badger.Adapters.Aws;

public static class AwsMailServiceCollectionExtensions
{
    public static IServiceCollection AddBadgerAwsMail(
        this IServiceCollection services,
        EmailChallengeDeliverySettings settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(settings);

        var sesClient = new AmazonSimpleEmailServiceV2Client(new AmazonSimpleEmailServiceV2Config
        {
            MaxErrorRetry = 0,
        });
        services.AddSingleton<IAmazonSimpleEmailServiceV2>(sesClient);
        services.AddSingleton<IAwsMailTenantResolver, PortiaAwsMailTenantResolver>();
        services.AddAwsMail(options => options.UseClient(sesClient));
        return services;
    }
}
