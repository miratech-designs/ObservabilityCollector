using ObservabilityCollector.Contracts.Models;
using Xunit;

namespace ObservabilityCollector.Contracts.Tests;

public class AppIdentityTests
{
    [Fact]
    public void CreateDefault_ReturnsValidIdentity()
    {
        // Arrange & Act
        var identity = AppIdentity.CreateDefault("TestApp", "instance1");

        // Assert
        Assert.NotNull(identity.AppId);
        Assert.EndsWith("-instance1", identity.AppId);
        Assert.Equal("TestApp", identity.AppName);
        Assert.Equal("instance1", identity.InstanceId);
        Assert.NotNull(identity.MachineName);
    }

    [Fact]
    public void CreateDefault_WithoutInstanceId_UsesDefault()
    {
        // Arrange & Act
        var identity = AppIdentity.CreateDefault("TestApp");

        // Assert
        Assert.NotNull(identity.AppId);
        Assert.EndsWith("-default", identity.AppId);
        Assert.Equal("TestApp", identity.AppName);
    }

    [Fact]
    public void ToString_ReturnsExpectedFormat()
    {
        // Arrange
        var identity = new AppIdentity
        {
            AppId = "SERVER01-1234-default",
            AppName = "CustomerImporter"
        };

        // Act
        var str = identity.ToString();

        // Assert
        Assert.Equal("CustomerImporter (SERVER01-1234-default)", str);
    }
}