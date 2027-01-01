using Badger.Execution.Persistence;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;

namespace Badger.Adapters.Cassie;

public static class CassieHostingExtensions
{
    public static PortiaBuilder AddBadgerCassie(this PortiaBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);
        return builder.AddCassie(CassieReadModelSettings.ConnectionString(configuration));
    }
}
