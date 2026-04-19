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
    ///     <c>true</c> if the serial port is open; otherwise, <c>false</c>.
    /// </value>
    public bool IsConnected => _serialPort?.IsOpen ?? false;

    /// <summary>
    ///     A lock object used to synchronize access to the response buffer.
    /// </summary>
    private readonly object _responseBufferLock = new();

    /// <summary>
    ///     A buffer that accumulates incoming data from the serial port.
    ///     This buffer is used to assemble complete protocol frames.
    /// </summary>
    private readonly StringBuilder _responseBuffer = new();

    /// <summary>
    ///     A lock object used to synchronize lifecycle operations such as connecting,
    ///     disconnecting, and managing the serial port state.
    /// </summary>
    private readonly object _lifecycleLock = new();

    /// <summary>
    ///     A cancellation token source used to signal and manage the termination
    ///     of the background read loop.
    /// </summary>
    private CancellationTokenSource? _readCts;

    /// <summary>
    ///     A task representing the background read loop that continuously reads
    ///     data from the serial port.
    /// </summary>
    private Task? _readTask;

    /// <summary>
    ///     The maximum number of characters that can be stored in the response buffer.
    ///     If this limit is exceeded, the buffer is cleared to prevent memory issues.
    /// </summary>
    private const int MaxBufferedResponseChars = 8192;

    /// <summary>
    ///     A timer used to monitor timeouts for specific operations, such as detecting
    ///     unresponsiveness or disconnection of the stretcher.
    /// </summary>
    private Timer? _timeoutTimer;

    /// <summary>
    ///     The timestamp of the last received frame from the serial port.
    ///     Used to calculate timeouts and detect communication issues.
    /// </summary>
    private DateTime _lastFrameReceivedTime;

    /// <summary>
    ///     A flag indicating whether a status response has been received
    ///     from the stretcher after sending a status command.
    /// </summary>
    private bool StatusResponseReceived { get; set; }

    /// <summary>
    ///     The stretcher instance associated with this serial manager.
    /// </summary>
    private Stretcher? Stretcher { get; set; }

    /// <summary>
    ///     Establishes a connection to a serial port with the specified port name and baud rate.
    /// </summary>
    /// <param name="stretcher">The stretcher using this serial manager.</param>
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
    void ISerialManager.Connect(Stretcher stretcher, string portName, int baudRate)
    {
        lock (_lifecycleLock)
        {
            if (_serialPort is { IsOpen: true })
            {
                ApiLog.Log.Warning("Tried to connect to an already opened serial port.");
                throw new InvalidOperationException("The serial port is already open.");
            }

            try
            {
                Stretcher = stretcher;
                _serialPort = new SerialPort(portName, baudRate);
                _serialPort.Open();

                StartReadLoop();
                ApiLog.Log.Information("Connected to serial port {0} at {1} baud.", portName, baudRate);
            }
            catch (Exception e)
            {
                ApiLog.Log.Error("While connecting to a serial port, an exception occurred: {0}", e.Message);
                StopReadLoop();
                _serialPort?.Dispose();
                _serialPort = null;
                throw;
            }
        }
    }

    /// <summary>
    ///     Starts the background read loop that continuously consumes bytes from
    ///     <see cref="SerialPort.BaseStream"/> and assembles protocol frames.
    /// </summary>
    private void StartReadLoop()
    {
        StopReadLoop();
        _readCts = new CancellationTokenSource();
        var token = _readCts.Token;
        _readTask = Task.Run(() => ReadLoopAsync(token), token);
    }

    /// <summary>
    ///     Requests cancellation of the background read loop and waits briefly for shutdown.
    /// </summary>
    private void StopReadLoop()
    {
        var cts = _readCts;
        var task = _readTask;
        _readCts = null;
        _readTask = null;

        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
            task?.Wait(TimeSpan.FromMilliseconds(250));
        }
        catch (Exception ex)
        {
            ApiLog.Log.Warning("Read loop shutdown encountered: {0}", ex.Message);
        }
        finally
        {
            cts.Dispose();
        }
    }

    /// <summary>
    ///     Continuously reads incoming bytes from the serial stream and dispatches complete frames.
    /// </summary>
    /// <param name="cancellationToken">
    ///     Token used to stop the loop during close/dispose operations.
    /// </param>
    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        var readBuffer = new byte[512];

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var port = _serialPort;
                if (port is null || !port.IsOpen)
                {
                    await Task.Delay(50, cancellationToken);
                    continue;
                }

                var bytesRead = await port.BaseStream.ReadAsync(readBuffer, cancellationToken);

                if (bytesRead <= 0)
                    continue;

                var chunk = Encoding.ASCII.GetString(readBuffer, 0, bytesRead);

                var frames = new List<string>();
                lock (_responseBufferLock)
                {
                    _responseBuffer.Append(chunk);
                    ExtractFrames(_responseBuffer, frames);
                }

                foreach (var frame in frames)
                {
                    try
                    {
                        ProcessFrame(frame);
                    }
                    catch (Exception ex)
                    {
                        ApiLog.Log.Error("Unhandled exception during frame processing: {0}", ex.Message);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (InvalidOperationException ex)
            {
                ApiLog.Log.Warning("Serial read loop invalid operation: {0}", ex.Message);
                await Task.Delay(50, cancellationToken);
            }
            catch (IOException ex)
            {
                ApiLog.Log.Error("Serial read loop I/O error: {0}", ex.Message);
                await Task.Delay(100, cancellationToken);
            }
            catch (Exception ex)
            {
                ApiLog.Log.Error("Unhandled serial read loop exception: {0}", ex.Message);
                await Task.Delay(100, cancellationToken);
            }
        }
    }

    /// <summary>
    ///     Extracts complete protocol frames from the shared response buffer.
    /// </summary>
    /// <param name="buffer">
    ///     Character buffer containing accumulated serial data. Consumed frames are removed from the buffer.
    /// </param>
    /// <param name="frames">
    ///     Destination list that receives complete frames in arrival order.
    ///     Already present data is preserved; new frames are appended.
    /// </param>
    private static void ExtractFrames(StringBuilder buffer, List<string> frames)
    {
        while (true)
        {
            // The protocol defines frames as being delimited by the ETX character (`\u0003`).
            var etxIndex = IndexOf(buffer, '\u0003');
            if (etxIndex < 0)
            {
                if (buffer.Length > MaxBufferedResponseChars)
                    buffer.Clear();

                return;
            }

            var rawFrame = buffer.ToString(0, etxIndex);
            buffer.Remove(0, etxIndex + 1);

            if (rawFrame.Length == 0)
                continue;

            // Remove all leading control characters (UTF-16 < 32) and
            // question marks (are sometimes sent by the stretcher).
            var startIndex = 0;

            while (startIndex < rawFrame.Length && (rawFrame[startIndex] < 32 || rawFrame[startIndex] == '?'))
                startIndex++;

            rawFrame = startIndex < rawFrame.Length ? rawFrame[startIndex..] : string.Empty;

            if (!string.IsNullOrWhiteSpace(rawFrame))
                frames.Add(rawFrame);

        }
    }

    /// <summary>
    ///     Returns the first index of a character in a <see cref="StringBuilder"/>.
    /// </summary>
    /// <param name="buffer">The buffer to search.</param>
    /// <param name="value">The character to locate.</param>
    /// <returns>
    ///     Zero-based index of the first occurrence, or <c>-1</c> if the character is not present.
    /// </returns>
    private static int IndexOf(StringBuilder buffer, char value)
    {
        for (var i = 0; i < buffer.Length; i++)
        {
            if (buffer[i] == value)
                return i;
        }

        return -1;
    }

    /// <summary>
    ///     Parses a single protocol frame and dispatches it to the configured response callback.
    /// </summary>
    /// <param name="frame">
    ///     The raw payload of one completed frame (without STX/ETX delimiters).
    ///     The frame is trimmed before processing.
    /// </param>
    private void ProcessFrame(string frame)
    {
        var data = frame.Trim();
        if (data.Length == 0)
        {
            return;
        }

        ApiLog.Log.Debug("Received data from device: {0}", data);
        _lastFrameReceivedTime = DateTime.UtcNow;

        var messageType = data[0];
        switch (messageType)
        {
            // Device version/firmware information
            case 'v':
                var version = data.Length > 1 ? data[1..].Trim() : string.Empty;
                ApiLog.Log.Information("Device version: {0}", version);
                Stretcher?.HandleResponse(messageType, default, version);
                break;
            // status response
            case 's':
                StatusResponseReceived = true;
                break;
            // position updates during movement
            case 'A':
            // final position response after movement completion
            case 'R':
                try
                {
                    var payload = data.Length > 1 ? data[1..].Trim() : string.Empty;
                    // Motor position triplet is formatted as "rightX;leftX;y".
                    var motorPositions = payload.Split(';');
                    if (motorPositions.Length < 3)
                    {
                        ApiLog.Log.Fatal("Invalid motor position response format: {0}", data);
                        return;
                    }

                    var rightArm = int.Parse(motorPositions[0], CultureInfo.InvariantCulture);
                    var leftArm = int.Parse(motorPositions[1], CultureInfo.InvariantCulture);
                    var yAxis = int.Parse(motorPositions[2], CultureInfo.InvariantCulture);

                    Stretcher?.HandleResponse(messageType, new MotorPositions(rightArm, leftArm, yAxis), string.Empty);
                }
                catch (Exception)
                {
                    ApiLog.Log.Fatal("Error parsing motor positions: {0}", data);
                }
                break;
            // error notification
            case 'E':
                ApiLog.Log.Fatal("The stretcher reported an error: {0}", data);
                Stretcher?.HandleResponse(messageType, default, string.Empty);
                break;
        }
    }

    /// <summary>
    ///     Sends a message to the connected device via the serial port.
    /// </summary>
    /// <param name="message"> The message to be sent. </param>
    /// <param name="withTimeout">Indicates if the message should have a timeout, default is <c>true</c></param>
    void ISerialManager.SendMessage(string message, bool withTimeout)
    {
        ApiLog.Log.Debug("Sending message: {message}", message);
        lock (_lifecycleLock)
        {
            if (_serialPort is null || !IsConnected)
            {
                ApiLog.Log.Error(
                    "The message could not be sent because the serial port has not been initialized or is not connected.");
                return;
            }
            // The message is wrapped with start (`\u0002`) and end (`\u0003`) markers as per protocol.
            try
            {
                _serialPort?.Write("\u0002" + message + "\u0003");
            }
            catch (Exception e)
            {
                ApiLog.Log.Error("Error while writing message to serial port. Exception: {Error}", e.Message);
            }

            // If the message is a movement or status command (starts with 'M' or 's'), a timeout is used to detect
            // if the stretcher is disconnected or unresponsive.
            var type = message.Length > 0 ? message[0] : '\0';
            if (type is not ('M' or 's') || !withTimeout)
                return;

            if (type is 's')
                StatusResponseReceived = false;

            var timeout = TimeSpan.FromMilliseconds(250);

            _timeoutTimer?.Dispose();
            _timeoutTimer = new Timer(_ =>
            {
                switch (type)
                {
                    case 'M' when (Stretcher?.State.OperationalState is not OperationalState.Moving):
                    case 's' when StatusResponseReceived:
                        _timeoutTimer?.Dispose();
                        _timeoutTimer = null;
                        return;
                    case 'M' when DateTime.UtcNow - _lastFrameReceivedTime <= timeout:
                        return;
                    case 'M':
                        ApiLog.Log.Error("No response received within timeout period after sending message: {Message}", message);
                        break;
                    case 's':
                        ApiLog.Log.Error("No status response received within timeout period after sending status command.");
                        break;
                }

                ((ISerialManager)this).Close();
            }, null, timeout, TimeSpan.FromMilliseconds(100));
        }
    }

    /// <summary>
    ///     Closes the serial port connection if it is open and releases the associated resources.
    /// </summary>
    void ISerialManager.Close()
    {
        lock (_lifecycleLock)
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;

            StopReadLoop();

            if (_serialPort is { IsOpen: true })
            {
                _serialPort.Close();
            }

            _serialPort?.Dispose();
            _serialPort = null;

            lock (_responseBufferLock)
            {
                _responseBuffer.Clear();
            }

            if (Stretcher != null)
                Stretcher.State.OperationalState = OperationalState.Disconnected;

            Stretcher = null;
            ApiLog.Log.Information("Serial port closed.");
        }
    }

    /// <summary>
    ///     Releases the resources used by the `SerialManager` instance, including the serial port,
    ///     and suppresses finalization to prevent redundant cleanup.
    /// </summary>
    void IDisposable.Dispose()
    {
        lock (_lifecycleLock)
        {
            _timeoutTimer?.Dispose();
            _timeoutTimer = null;

            StopReadLoop();

            _serialPort?.Dispose();
            _serialPort = null;

            lock (_responseBufferLock)
            {
                _responseBuffer.Clear();
            }

            if (Stretcher != null)
                Stretcher.State.OperationalState = OperationalState.Disconnected;

            Stretcher = null;
            GC.SuppressFinalize(this);
        }
    }
}
