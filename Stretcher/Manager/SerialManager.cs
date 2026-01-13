using System.IO.Ports;
using System.Management;
using System.Runtime.Versioning;

namespace Stretcher.Manager;

/// <summary>
///     The `SerialManager` class provides functionality to retrieve a list of serial ports
///     available on the system, along with their descriptions. It supports both Windows
///     and macOS platforms. Additionally, the `SerialManager` handles opening and closing
///     connections, as well as the communication with the device.
/// </summary>
public class SerialManager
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
    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("macos")]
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
                    var ports = searcher.Get().Cast<ManagementBaseObject>().ToList()
                        .Select(p => p["Caption"].ToString());

                    portNames.ToList()
                        .ForEach(n => res.Add(n, ports.FirstOrDefault(s => s?.Contains(n) ?? false) ?? n));
                }

                break;
            default:
                SerialPort.GetPortNames().ToList().ForEach(p => res.Add(p, p));
                break;
        }

        return res;
    }
}