using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
namespace Badger.Tests.Testing;

/// <summary>The development host environment that a composed application receives from its real host builder.</summary>
sealed class TestHostEnvironment : IHostEnvironment
{
    public string ApplicationName { get; set; } = "Badger.Tests";

    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    public string EnvironmentName { get; set; } = Environments.Development;

    /// <summary>Supplies the logging and environment services that every production host provides.</summary>
    public static void AddTo(IServiceCollection services)
    {
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new TestHostEnvironment());
    }
}
