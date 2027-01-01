using Cntryl.Fitz;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;

namespace Badger.Adapters.Fitz;

public static class FitzHostingExtensions
{
    public static PortiaBuilder AddBadgerFitz(this PortiaBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);
        return builder.AddFitz(
            configuration.GetSection("Fitz"),
            fitz => fitz.UseKvCheckpoints("kv://bdgrz/reactors/checkpoints", KvDurability.Sync));
    }
}
