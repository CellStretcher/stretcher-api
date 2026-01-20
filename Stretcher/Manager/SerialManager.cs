using System.IO.Ports;
using System.Management;
using System.Runtime.Versioning;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     The `SerialManager` class provides functionality to retrieve a list of serial ports
///     available on the system, along with their descriptions. It supports both Windows
///     and macOS platforms. Additionally, the `SerialManager` handles opening and closing
///     connections, as well as the communication with the device.
/// </summary>
public class SerialManager : IDisposable
{
    /// <summary>
    ///     Represents the serial port used for communication.
    /// </summary>
    private SerialPort? _serialPort;

    /// <summary>
    ///     Represents the output stream writer used for communication with the serial port.
    ///     This is initialized when a connection to the serial port is established.
    /// </summary>
    private StreamWriter? _osw;

    /// <summary>
    ///     A value indicating whether the serial port is currently connected.
    /// </summary>
    /// <value>
    ///     `true` if the serial port is open; otherwise, `false`.
    /// </value>
    public bool IsConnected => _serialPort?.IsOpen ?? false;
    
    /// <summary>
    ///     Establishes a connection to a serial port with the specified port name and baud rate.
    /// </summary>
    /// <param name="portName">
    ///     The name of the serial port to connect to (e.g., "COM1", "/dev/tty").
    /// </param>
    /// <param name="baudRate">
    ///     The baud rate for the connection. Defaults to 115200 if not specified.
    /// </param>
    /// <exception cref="System.InvalidOperationException">
    ///     Thrown when the serial port is already open.
    /// </exception>
    /// <exception cref="System.Exception">
    ///     Thrown when an error occurs while attempting to open the serial port.
    /// </exception>
    internal void Connect(string portName, int baudRate = 115200)
    {
        if (_serialPort is { IsOpen: true })
        {
            ApiLog.Log.Warning("Tried to connect to an already opened serial port.");
            throw new InvalidOperationException("The serial port is already open.");
        }

        try
        {
            _serialPort = new SerialPort(portName, baudRate);
            _serialPort.Open();
            _osw = new StreamWriter(_serialPort.BaseStream);

            ApiLog.Log.Information("Connected to serial port {0} at {1} baud.", portName, baudRate);
        }
        catch (Exception e)
        {
            ApiLog.Log.Error("While connecting to a serial port, an exception occurred: {0}", e.Message);
            throw;
        }
    }
    
    /// <summary>
    /// Sends a message to the connected device via the serial port.
    /// </summary>
    /// <param name="message"> The message to be sent. </param>
    /// <exception cref="System.InvalidOperationException">
    /// Thrown if the output stream is not initialized.
    /// </exception>
    internal void SendMessage(string message)
    {
        ApiLog.Log.Debug("Sending message: " + message);

        if (_osw is null) 
            throw new InvalidOperationException("Output stream not initialized.");
        
        // The message is wrapped with start (`\u0002`) and end (`\u0003`) markers as per protocol.
        _osw.Write("\u0002" + message + "\u0003");
        _osw.Flush();
    }
    
    /// <summary>
    /// Closes the serial port connection if it is open and releases the associated resources.
    /// </summary>
    internal void Close()
    {
        if (_serialPort is not { IsOpen: true }) 
            return;
        
        _serialPort.Close();
        _osw?.Close();
        ApiLog.Log.Information("Serial port closed.");
    }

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

    /// <summary>
    ///     Releases the resources used by the `SerialManager` instance, including the serial port,
    ///     and suppresses finalization to prevent redundant cleanup.
    /// </summary>
    void IDisposable.Dispose()
    {
        _serialPort?.Dispose();
        _osw?.Dispose();
        GC.SuppressFinalize(this);
    }
}