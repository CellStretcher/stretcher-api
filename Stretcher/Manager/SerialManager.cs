using System.Globalization;
using System.IO.Ports;
using System.Text;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     The `SerialManager` class provides functionality to retrieve a list of serial ports
///     available on the system, along with their descriptions. It supports both Windows
///     and macOS platforms. Additionally, the `SerialManager` handles opening and closing
///     connections, as well as the communication with the device.
/// </summary>
public class SerialManager : IDisposable, ISerialManager
{
    /// <summary>
    ///     Represents the serial port used for communication.
    /// </summary>
    private SerialPort? _serialPort;

    /// <summary>
    ///     A value indicating whether the serial port is currently connected.
    /// </summary>
    /// <value>
    ///     `true` if the serial port is open; otherwise, `false`.
    /// </value>
    public bool IsConnected => _serialPort?.IsOpen ?? false;

    private readonly Lock _responseBufferLock = new();
    private readonly StringBuilder _responseBuffer = new();
    private const int MaxBufferedResponseChars = 8192;
    private Action<char, MotorPositions, string> ResponseCallback { get; set; } = (_, _, _) => { };

    /// <summary>
    ///     Establishes a connection to a serial port with the specified port name and baud rate.
    /// </summary>
    /// <param name="portName">
    ///     The name of the serial port to connect to (e.g., "COM1", "/dev/tty").
    /// </param>
    /// <param name="responseCallback">
    ///     The callback that will be invoked when the stretcher receives a message.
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
    void ISerialManager.Connect(string portName, Action<char, MotorPositions, string> responseCallback, int baudRate)
    {
        if (_serialPort is { IsOpen: true })
        {
            ApiLog.Log.Warning("Tried to connect to an already opened serial port.");
            throw new InvalidOperationException("The serial port is already open.");
        }

        try
        {
            ResponseCallback = responseCallback;
            _serialPort = new SerialPort(portName, baudRate);
            _serialPort.DataReceived += HandleResponse;
            _serialPort.Open();
            
            ApiLog.Log.Information("Connected to serial port {0} at {1} baud.", portName, baudRate);
        }
        catch (Exception e)
        {
            ApiLog.Log.Error("While connecting to a serial port, an exception occurred: {0}", e.Message);
            throw;
        }
    }

    private void HandleResponse(object? _, SerialDataReceivedEventArgs __)
    {
        if (_serialPort is null)
        {
            return;
        }

        var chunk = _serialPort.ReadExisting();
        if (string.IsNullOrEmpty(chunk))
        {
            return;
        }

        var frames = new List<string>();
        lock (_responseBufferLock)
        {
            _responseBuffer.Append(chunk);
            ExtractFrames(_responseBuffer, frames);
        }

        foreach (var frame in frames)
        {
            ProcessFrame(frame);
        }
    }

    private static void ExtractFrames(StringBuilder buffer, List<string> frames)
    {
        while (true)
        {
            var etxIndex = IndexOf(buffer, '\u0003');
            if (etxIndex < 0)
            {
                if (buffer.Length > MaxBufferedResponseChars)
                {
                    buffer.Clear();
                }
                return;
            }

            var rawFrame = buffer.ToString(0, etxIndex);
            buffer.Remove(0, etxIndex + 1);

            if (rawFrame.Length == 0)
            {
                continue;
            }

            if (rawFrame[0] == '\u0002')
            {
                rawFrame = rawFrame[1..];
            }

            if (!string.IsNullOrWhiteSpace(rawFrame))
            {
                frames.Add(rawFrame);
            }
        }
    }

    private static int IndexOf(StringBuilder buffer, char value)
    {
        for (var i = 0; i < buffer.Length; i++)
        {
            if (buffer[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    private void ProcessFrame(string frame)
    {
        var data = frame.Trim();
        if (data.Length == 0)
        {
            return;
        }

        ApiLog.Log.Debug("Received data from device: {0}", data);

        var messageType = data[0];
        switch (messageType)
        {
            case 'v':
                var version = data.Length > 1 ? data[1..].Trim() : string.Empty;
                ApiLog.Log.Information("Device version: {0}", version);
                ResponseCallback(messageType, default, version);
                break;
            case 's':
            case 'A':
            case 'R':
                try
                {
                    var payload = data.Length > 1 ? data[1..].Trim() : string.Empty;
                    var motorPositions = payload.Split(';');
                    if (motorPositions.Length < 3)
                    {
                        throw new IOException("Invalid motor positions format.");
                    }

                    var rightArm = int.Parse(motorPositions[0], CultureInfo.InvariantCulture);
                    var leftArm = int.Parse(motorPositions[1], CultureInfo.InvariantCulture);
                    var yAxis = int.Parse(motorPositions[2], CultureInfo.InvariantCulture);

                    ResponseCallback(messageType, new MotorPositions(rightArm, leftArm, yAxis), string.Empty);
                }
                catch (Exception)
                {
                    ApiLog.Log.Fatal("Error parsing motor positions: {0}", data);
                }
                break;
            case 'E':
                ApiLog.Log.Fatal("The stretcher reported an error: {0}", data);
                ResponseCallback(messageType, default, string.Empty);
                break;
        }
    }

    /// <summary>
    ///     Sends a message to the connected device via the serial port.
    /// </summary>
    /// <param name="message"> The message to be sent. </param>
    /// <exception cref="System.InvalidOperationException">
    ///     Thrown if the serial port is not initialized.
    /// </exception>
    void ISerialManager.SendMessage(string message)
    {
        ApiLog.Log.Debug("Sending message: {message}", message);
        if (_serialPort is null)
            throw new InvalidOperationException("Serial port not initialized.");

        // The message is wrapped with start (`\u0002`) and end (`\u0003`) markers as per protocol.
        _serialPort.Write("\u0002" + message + "\u0003");
    }

    /// <summary>
    ///     Closes the serial port connection if it is open and releases the associated resources.
    /// </summary>
    void ISerialManager.Close()
    {
        if (_serialPort is not { IsOpen: true })
            return;

        _serialPort.Close();
        ResponseCallback = (_, _, _) => { };
        ApiLog.Log.Information("Serial port closed.");
    }

    /// <summary>
    ///     Releases the resources used by the `SerialManager` instance, including the serial port,
    ///     and suppresses finalization to prevent redundant cleanup.
    /// </summary>
    void IDisposable.Dispose()
    {
        _serialPort?.Dispose();
        ResponseCallback = (_, _, _) => { };
        GC.SuppressFinalize(this);
    }
}