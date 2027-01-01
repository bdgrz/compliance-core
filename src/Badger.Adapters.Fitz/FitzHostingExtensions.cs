using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Badger.Adapters.Fitz;

public static class FitzHostingExtensions
{
    public static PortiaBuilder AddBadgerFitz(this PortiaBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);
        var application = builder.AddFitz(
            configuration.GetSection("Fitz"),
            fitz => fitz.UseKvCheckpoints("kv://bdgrz/reactors/checkpoints", KvDurability.Sync));
        builder.Services.TryAddSingleton<IKvClient>(provider =>
            provider.GetRequiredService<IFitzClientAccessor>().Client.Kv);
        builder.Services.TryAddSingleton<IStreamClient>(provider =>
            provider.GetRequiredService<IFitzClientAccessor>().Client.Stream);
        return application;
    }
}
