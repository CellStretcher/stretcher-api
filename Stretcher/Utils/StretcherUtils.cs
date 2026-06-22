using System.Diagnostics.CodeAnalysis;
using System.IO.Ports;
using System.Management;
using Stretcher.Models;

namespace Stretcher.Utils;

/// <summary>
///     Provides utility methods for working with serial ports, including retrieving
///     available serial ports and their descriptions.
/// </summary>
public static class StretcherUtils
{
    /// <summary>
    ///     Retrieves a dictionary of available serial ports on the system, where the key is the port name
    ///     and the value is the port description. On Windows, it includes detailed descriptions
    ///     retrieved from the system's management objects. On other platforms, the port name is used
    ///     as both the key and value.
    /// </summary>
    /// <returns>
    ///     A dictionary containing the serial port names as keys and their descriptions as values if a name is found.
    /// </returns>
    [SuppressMessage("Interoperability", "CA1416:Validate platform compatibility",
        Justification = "The windows only method is used in a switch case only accessible on windows.")]
    public static Dictionary<string, string> GetSerialPorts()
    {
        var res = new Dictionary<string, string>();

        // ReSharper disable once SwitchStatementHandlesSomeKnownEnumValuesWithDefault
        switch (Environment.OSVersion.Platform)
        {
            case PlatformID.Win32NT:
                using (var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_PnPEntity"))
                {
                    var portNames = SerialPort.GetPortNames();
                    var queryResults = searcher.Get();
                    var ports = queryResults?
                        .Cast<ManagementBaseObject?>()
                        .Select(p => p?["Caption"]?.ToString())
                        .Where(s => !string.IsNullOrEmpty(s))
                        .ToList() ?? [];

                    foreach (var n in portNames)
                    {
                        var match = ports.FirstOrDefault(s =>
                            s?.Contains(n, StringComparison.OrdinalIgnoreCase) ?? false);
                        res.Add(n, match ?? n);
                    }
                }

                break;
            default:
                SerialPort.GetPortNames().ToList().ForEach(p => res.Add(p, p));
                break;
        }

        return res;
    }
    
    /// <summary>
    ///     Calculates the maximum time allowed for a movement to achieve the minimum speed constraint.
    ///     This is derived from the stretcher firmware's minimum speed limitations.
    /// </summary>
    /// <param name="steps">The number of steps to move.</param>
    /// <param name="isLinearMode">Indicates whether to use linear (true) or sinusoidal (false) motion profile.</param>
    /// <param name="config">The stretcher configuration containing firmware constants.</param>
    /// <param name="clamp">
    ///     If <c>true</c>, the calculated time will be clamped to the range between 0 and
    ///     the maximum allowable firmware overflow value minus 1. If <c>false</c>, the
    ///     calculated time will not be clamped (default: <c>true</c>).
    /// </param>
    /// <returns>The maximum time in milliseconds that allows the movement to stay within minimum speed limits.</returns>
    public static int GetMinSpeedTime(int steps, bool isLinearMode, StretcherConfig config, bool clamp = true)
    {
        steps = Math.Abs(steps);
        int time;
        if (steps == 0)
        {
            time = int.MaxValue;
        }
        else
        {
            var v = config.FirmwareOverflowValue - 1 -
                    (isLinearMode ? config.FirmwareLinearModeSpeedOffset : config.FirmwareSinusoidalModeSpeedOffset);

            time = (int)Math.Floor(v * (config.FirmwareTimeBase * steps) + config.FirmwareMinStepTime * steps);
        }

        return clamp ? Math.Clamp(time, 0, config.FirmwareOverflowValue - 1) : time;
    }

    /// <summary>
    ///     Calculates the minimum time required for a movement based on the maximum speed constraint.
    ///     This ensures the movement does not exceed the maximum allowable speed.
    /// </summary>
    /// <param name="steps">The number of steps to move.</param>
    /// <param name="config">The stretcher configuration containing firmware constants.</param>
    /// <param name="clamp">
    ///     If <c>true</c>, the calculated time will be clamped to the range between 0 and
    ///     the maximum allowable firmware overflow value minus 1. If <c>false</c>, the
    ///     calculated time will not be clamped (default: <c>true</c>).
    /// </param>
    /// <param name="isYAxis">
    ///     If <c>true</c> the max speed time minds the <see cref="StretcherConfig.YAxisMaxSpeedPercentage"/>.
    /// </param>
    /// <returns>The minimum time in milliseconds required to keep the movement within maximum speed limits.</returns>
    public static int GetMaxSpeedTime(int steps, StretcherConfig config, bool clamp = true, bool isYAxis = false)
    {
        // Derived from stretcher firmware
        var maxSpeedTime = (int)Math.Floor(config.FirmwareMinStepTime * Math.Abs(steps) + 0.2f - 1e-5f);
        
        if (isYAxis && config.YAxisMaxSpeedPercentage > 0)
            maxSpeedTime = (int)Math.Ceiling(maxSpeedTime * (1 / (config.YAxisMaxSpeedPercentage / 100f)));
        
        return clamp ? Math.Clamp(maxSpeedTime, 0, config.FirmwareOverflowValue - 1) : maxSpeedTime;
    }
}