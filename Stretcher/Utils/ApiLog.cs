using System.Globalization;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Stretcher.Utils;

/// <summary>
///     Static class that provides logging functionality for the api.
///     This class uses Serilog to create and manage logs.
/// </summary>
public static class ApiLog
{
	/// <summary>
	///     Static property that holds the logging level switch.
	///     The switch is initialized based on an environment variable.
	/// </summary>
	private static LoggingLevelSwitch LoggingLevelSwitch { get; } = GetLoggingLevel();

	/// <summary>
	///     Static property that holds the Serilog logger instance.
	///     The logger is initialized with a default configuration that includes:
	///     - Minimum logging level controlled by an environment variable.
	///     - Console output with invariant culture formatting.
	///     - File output with daily rolling intervals and invariant culture formatting.
	/// </summary>
	internal static ILogger Log { private set; get; } = new LoggerConfiguration()
        .MinimumLevel.ControlledBy(LoggingLevelSwitch)
        .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
        .WriteTo.File("logs/stretcher-api-.log", rollingInterval: RollingInterval.Day,
            formatProvider: CultureInfo.InvariantCulture)
        .CreateLogger();

	/// <summary>
	///     Updates the logger instance with a new configuration.
	///     This allows dynamic reconfiguration of the logger at runtime.
	/// </summary>
	/// <param name="loggerConfiguration">
	///     A <see cref="LoggerConfiguration" /> instance used to create the new logger.
	/// </param>
	public static void SetLogger(LoggerConfiguration loggerConfiguration)
    {
        Log = loggerConfiguration.CreateLogger();
    }

	/// <summary>
	///     Sets the minimum logging level for the application.
	///     This method dynamically updates the logging level at runtime,
	///     allowing for more or less verbose logging as needed.
	/// </summary>
	/// <param name="level">
	///     The <see cref="LogEventLevel" /> to set as the minimum logging level.
	/// </param>
	public static void SetMinimumLoggingLevel(LogEventLevel level)
    {
        LoggingLevelSwitch.MinimumLevel = level;
    }

	/// <summary>
	///     Retrieves the logging level from the environment variable "LEVEL".
	///     If the environment variable is not set or invalid, defaults to Information level.
	/// </summary>
	/// <returns>
	///     A <see cref="LoggingLevelSwitch" /> configured with the determined logging level.
	/// </returns>
	private static LoggingLevelSwitch GetLoggingLevel()
    {
        var levelEnv = Environment.GetEnvironmentVariable("LEVEL");
        if (!Enum.TryParse<LogEventLevel>(levelEnv, true, out var level))
            level = LogEventLevel.Information;

        return new LoggingLevelSwitch(level);
    }
}