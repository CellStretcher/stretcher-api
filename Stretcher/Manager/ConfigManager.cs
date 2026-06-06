using Newtonsoft.Json;
using NJsonSchema;
using NJsonSchema.NewtonsoftJson.Generation;
using Stretcher.Constant;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     Manages the configuration for the Stretcher application.
///     Provides functionality to load, save, and reload the configuration.
/// </summary>
public class ConfigManager
{
    /// <summary>
    ///     JSON schema generated from <see cref="StretcherConfig"/> used to validate
    ///     configuration files on load and before saving.
    /// </summary>
    private static readonly JsonSchema StretcherConfigSchema = NewtonsoftJsonSchemaGenerator.FromType<StretcherConfig>(
        new NewtonsoftJsonSchemaGeneratorSettings { SerializerSettings = JsonConfig.SerializerSettings });

    /// <summary>
    ///     Initializes a new instance of the <see cref="ConfigManager" /> class and loads the
    ///     configuration from the given path during initialization.
    /// </summary>
    /// <param name="path">
    ///     Path to the JSON configuration file. Defaults to <c>config/stretcher_api_config.json</c>.
    ///     If the file does not exist or fails schema validation, a default <see cref="StretcherConfig"/> is used.
    /// </param>
    public ConfigManager(string path = "config/stretcher_api_config.json")
    {
        ConfigFilePath = path;
        StretcherConfig = LoadConfig();
    }

    /// <summary>
    ///     The file path of the configuration file.
    /// </summary>
    private string ConfigFilePath { get; }

    /// <summary>
    ///     The current Stretcher configuration.
    /// </summary>
    public StretcherConfig StretcherConfig { get; private set; }

    /// <summary>
    ///     Reloads the configuration from the configuration file.
    /// </summary>
    public void ReloadConfig()
    {
        StretcherConfig = LoadConfig();
    }

    /// <summary>
    ///     Saves the provided configuration to the configuration file.
    ///     Validates the configuration before saving.
    /// </summary>
    /// <param name="config">The configuration to save.</param>
    /// <exception cref="ArgumentException">Thrown if the configuration is invalid.</exception>
    /// <exception cref="Exception">Thrown if an error occurs during saving.</exception>
    public void SaveConfig(StretcherConfig config)
    {
        var configJson = JsonConvert.SerializeObject(config, JsonConfig.SerializerSettings);

        var errors = StretcherConfigSchema.Validate(configJson);
        if (errors.Count > 0)
        {
            ApiLog.Log.Warning("Tried to save invalid stretcher config: {Errors}", errors);
            throw new ArgumentException("Invalid stretcher config.");
        }

        try
        {
            File.WriteAllText(ConfigFilePath, configJson);
        }
        catch (Exception e)
        {
            ApiLog.Log.Error(e, "Error saving stretcher config file at {Path}.", ConfigFilePath);
            throw;
        }

        StretcherConfig = config with { };
    }

    /// <summary>
    ///     Loads the configuration from the configuration file.
    ///     If the file does not exist or is invalid, loads the default configuration.
    /// </summary>
    /// <returns>The loaded <see cref="Models.StretcherConfig" />.</returns>
    private StretcherConfig LoadConfig()
    {
        var defaultConfig = new StretcherConfig();
        if (!File.Exists(ConfigFilePath))
        {
            ApiLog.Log.Warning("Stretcher config file not found at {Path}. Loading default configuration.",
                ConfigFilePath);

            return defaultConfig;
        }

        try
        {
            var configFile = File.ReadAllText(ConfigFilePath);

            var errors = StretcherConfigSchema.Validate(configFile);
            if (errors.Count == 0)
                return JsonConvert.DeserializeObject<StretcherConfig>(
                    configFile,
                    JsonConfig.SerializerSettings
                ) ?? defaultConfig;

            ApiLog.Log.Warning(
                "Invalid stretcher config file found at {Path}. Loading default configuration. Errors: {Errors}",
                ConfigFilePath, errors);

            return defaultConfig;
        }
        catch (Exception e)
        {
            ApiLog.Log.Error(e, "Error loading stretcher config file at {Path}. Loading default configuration.",
                ConfigFilePath);
        }

        return defaultConfig;
    }
}
