using Newtonsoft.Json;
using Stretcher.Constant;
using Stretcher.Manager;
using Stretcher.Models;
using Xunit;

namespace Stretcher.Tests;

/// <summary>
///     Unit tests for the configuration management of the Stretcher application.
///     Tests loading, saving and reloading of the configuration.
/// </summary>
public class ConfigTests : IDisposable
{
    /// <summary>
    ///     Creates the directory for configuration files used by the tests.
    /// </summary>
    public ConfigTests()
    {
        Directory.CreateDirectory("config");
    }

    /// <summary>
    ///     Removes the test configuration directory after tests have run.
    /// </summary>
    public void Dispose()
    {
        Directory.Delete("config", true);

        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     Verifies that the default configuration is loaded when the configuration file is invalid.
    /// </summary>
    [Fact]
    public void LoadDefaultConfigIfInvalidTest()
    {
        const string invalidFile = "this is not valid";

        File.WriteAllText("config/stretcher_api_config.json", invalidFile);

        Assert.Equivalent(new ConfigManager().StretcherConfig, new StretcherConfig());
    }

    /// <summary>
    ///     Verifies that a valid configuration file is loaded correctly.
    /// </summary>
    [Fact]
    public void LoadCorrectConfigIfValidTest()
    {
        var config = new StretcherConfig
        {
            LeftArmXMax = 456,
            LeftArmXMin = 123,
            RightArmXMax = 789,
            RightArmXMin = 101,
            YMax = 500,
            YMin = 404
        };

        var validFile = JsonConvert.SerializeObject(config, JsonConfig.SerializerSettings);
        File.WriteAllText("config/stretcher_api_config.json", validFile);

        Assert.Equivalent(new ConfigManager().StretcherConfig, config);
    }

    /// <summary>
    ///     Verifies that the configuration is saved correctly to a file.
    /// </summary>
    [Fact]
    public void SaveConfigTest()
    {
        var configManager = new ConfigManager();
        var config = new StretcherConfig
        {
            LeftArmXMax = 5000,
            LeftArmXMin = 1000,
            RightArmXMax = 5000,
            RightArmXMin = 2000,
            YMax = 450,
            YMin = 250
        };

        configManager.SaveConfig(config);

        Assert.Equal(JsonConvert.SerializeObject(config, JsonConfig.SerializerSettings),
            File.ReadAllText("config/stretcher_api_config.json"));

        Assert.Equivalent(configManager.StretcherConfig, config);
    }

    /// <summary>
    ///     Verifies that a saved configuration can be reloaded and applied correctly.
    /// </summary>
    [Fact]
    public void SaveAndReloadConfigTest()
    {
        var configManager = new ConfigManager();
        var newConfig = new StretcherConfig
        {
            LeftArmXMax = 400,
            RightArmXMin = 600,
            YMax = 550,
            YMin = 450
        };

        var validFile = JsonConvert.SerializeObject(newConfig, JsonConfig.SerializerSettings);
        File.WriteAllText("config/stretcher_api_config.json", validFile);

        configManager.ReloadConfig();
        Assert.Equivalent(configManager.StretcherConfig, newConfig);
    }
}