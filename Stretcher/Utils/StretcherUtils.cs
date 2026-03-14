using System.Diagnostics.CodeAnalysis;
using System.IO.Ports;
using System.Management;

namespace Stretcher.Utils;

/// <summary>
///     Provides utility methods for working with serial ports, including retrieving
///     available serial ports and their descriptions.
/// </summary>
public class StretcherUtils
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
}