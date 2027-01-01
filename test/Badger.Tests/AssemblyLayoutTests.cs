using Badger;
namespace Badger.Tests;

public sealed class AssemblyLayoutTests
{
    [Fact]
    public void ShouldExposeDistinctAssemblyNamesGivenLayeredProjects()
    {
        // Arrange
        var expectedNames = new[]
        {
            "Badger.Common",
            "Badger.Core",
            "Badger.Host.Api",
        };

        // Act
        var actualNames = new[]
        {
            typeof(CommonAssembly).Assembly.GetName().Name,
            typeof(CoreAssembly).Assembly.GetName().Name,
            typeof(Program).Assembly.GetName().Name,
        };

        // Assert
        Assert.Equal(expectedNames, actualNames);
    }
}
