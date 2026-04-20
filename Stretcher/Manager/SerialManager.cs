using System.Collections.Concurrent;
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
    ///     Per-command-type timeout timers used to monitor unresponsiveness
    ///     independently for each kind of outgoing message (e.g. 'M' for
    ///     movement, 's' for status). Keyed by the leading character of the
    ///     message so a status poll cannot cancel or be canceled by an
    ///     in-flight movement timeout.
    /// </summary>
    private readonly ConcurrentDictionary<char, Timer> _timeoutTimers = new();

    /// <summary>
    ///     The timestamp of the last received frame from the serial port.
    ///     Used to calculate timeouts and detect communication issues.
    /// </summary>
    private DateTime _lastFrameReceivedTime;

    /// <summary>
    ///     Lock guarding <see cref="_statusResponseStatus"/> transitions to
    ///     avoid race conditions.
    /// </summary>
    private readonly object _statusResponseLock = new();

    /// <summary>
    ///     Lifecycle state of the most recent status request. A new status command is
    ///     only written to the port while this is <see cref="StatusResponseStatus.NotSent"/>,
    ///     which provides a simple rate limit on outgoing status polls.
    /// </summary>
    private StatusResponseStatus _statusResponseStatus = StatusResponseStatus.NotSent;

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
    void ISerialManager.Connect(Stretcher stretcher, string portName, int baudRate)
    {
        lock (_lifecycleLock)
        {
            if (_serialPort is { IsOpen: true })
            {
                ApiLog.Log.Warning("Tried to connect to an already opened serial port.");
                return;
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
                Stretcher?.HandleResponse(messageType, null, version);
                break;
            // status response
            case 's':
                lock (_statusResponseLock)
                {
                    if (_statusResponseStatus is StatusResponseStatus.WaitingForResponse)
                        _statusResponseStatus = StatusResponseStatus.WaitingToBeProcessed;
                }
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
                Stretcher?.HandleResponse(messageType, null, string.Empty);
                break;
        }
    }

    /// <summary>
    ///     Sends a message to the connected device via the serial port.
    /// </summary>
    /// <param name="message"> The message to be sent. </param>
    /// <param name="withTimeout">Indicates if the message should have a timeout, default is <c>true</c>.</param>
    void ISerialManager.SendMessage(string message, bool withTimeout)
    {
        ApiLog.Log.Debug("Sending message: {message}", message);
        lock (_lifecycleLock)
        {
            if (_serialPort is null || !IsConnected)
            {
                ApiLog.Log.Error(
                    "The message '{msg}' could not be sent because the serial port has not been initialized or is not connected.",
                    message);
                return;
            }

            var type = message.Length > 0 ? message[0] : '\0';

            // Rate-limit status commands: send only when the previous
            // request/response cycle has been fully processed.
            if (type is 's' && withTimeout)
            {
                lock (_statusResponseLock)
                {
                    if (_statusResponseStatus is not StatusResponseStatus.NotSent)
                    {
                        ApiLog.Log.Warning("Skipping status command; previous request still {State}.",
                            _statusResponseStatus.ToString());
                        return;
                    }

                    _statusResponseStatus = StatusResponseStatus.WaitingForResponse;
                }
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
            if (type is not ('M' or 's') || !withTimeout)
                return;

            var timeout = TimeSpan.FromMilliseconds(250);

            DisposeTimeoutTimer(type);
            var newTimer = new Timer(
                _ => OnTimeoutTick(type, message, timeout),
                null,
                timeout,
                TimeSpan.FromMilliseconds(100));

            if (!_timeoutTimers.TryAdd(type, newTimer))
                newTimer.Dispose();
        }
    }

    /// <summary>
    ///     Handles a single tick of the timeout timer registered in
    ///     <see cref="_timeoutTimers"/>. Dispatches to a command-specific
    ///     handler based on the message type that armed the timer.
    /// </summary>
    /// <param name="type">Leading character of the original message ('s' or 'M').</param>
    /// <param name="message">The original message, used for diagnostics.</param>
    /// <param name="timeout">Timeout window used for movement responses.</param>
    private void OnTimeoutTick(char type, string message, TimeSpan timeout)
    {
        switch (type)
        {
            case 's':
                HandleStatusTimeoutTick();
                break;
            case 'M':
                HandleMovementTimeoutTick(message, timeout);
                break;
        }
    }

    /// <summary>
    ///     Handles a timer tick following a status ('s') command.
    ///     If the response has been received the state is reset to
    ///     <see cref="StatusResponseStatus.NotSent"/> and the timer is stopped,
    ///     re-enabling the next poll. Otherwise, the connection is considered lost.
    /// </summary>
    private void HandleStatusTimeoutTick()
    {
        lock (_statusResponseLock)
        {
            if (_statusResponseStatus is StatusResponseStatus.WaitingToBeProcessed)
            {
                _statusResponseStatus = StatusResponseStatus.NotSent;
                DisposeTimeoutTimer('s');
                return;
            }
        }

        ApiLog.Log.Error("No status response received within timeout period after sending status command.");
        ((ISerialManager)this).Close();
    }

    /// <summary>
    ///     Handles a timer tick following a movement ('M') command.
    ///     Stops the timer as soon as the stretcher leaves the moving state,
    ///     and closes the connection if no frame has been observed within the
    ///     configured timeout window.
    /// </summary>
    /// <param name="message">The original movement message, used for diagnostics.</param>
    /// <param name="timeout">Maximum gap allowed between received frames.</param>
    private void HandleMovementTimeoutTick(string message, TimeSpan timeout)
    {
        if (Stretcher?.State.OperationalState is not OperationalState.Moving)
        {
            DisposeTimeoutTimer('M');
            return;
        }

        if (DateTime.UtcNow - _lastFrameReceivedTime <= timeout)
            return;

        ApiLog.Log.Error("No response received within timeout period after sending message: {Message}", message);
        ((ISerialManager)this).Close();
    }

    /// <summary>
    ///     Disposes and removes the timeout timer associated with the given
    ///     command type, if one is registered. No-op if no timer is present.
    /// </summary>
    /// <param name="type">Message type key ('M' or 's').</param>
    private void DisposeTimeoutTimer(char type)
    {
        if (_timeoutTimers.TryRemove(type, out var timer))
            timer.Dispose();
    }

    /// <summary>
    ///     Disposes and removes all registered timeout timers.
    /// </summary>
    private void DisposeAllTimeoutTimers()
    {
        foreach (var key in _timeoutTimers.Keys.ToArray())
        {
            if (_timeoutTimers.TryRemove(key, out var timer))
                timer.Dispose();
        }
    }

    /// <summary>
    ///     Closes the serial port connection if it is open and releases the associated resources.
    /// </summary>
    void ISerialManager.Close()
    {
        lock (_lifecycleLock)
        {
            if (_serialPort is { IsOpen: true })
                _serialPort.Close();

            Cleanup();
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
            Cleanup();
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     Shared teardown logic for <see cref="ISerialManager.Close"/> and
    ///     <see cref="IDisposable.Dispose"/>. Must be invoked while holding
    ///     <see cref="_lifecycleLock"/>. Stops the read loop, disposes the
    ///     serial port and timers, clears buffered state, and resets the
    ///     status-response lifecycle so the manager can be reused.
    /// </summary>
    private void Cleanup()
    {
        Stretcher?.State.SetState(OperationalState.Disconnected);

        DisposeAllTimeoutTimers();

        StopReadLoop();

        _serialPort?.Dispose();
        _serialPort = null;

        lock (_responseBufferLock)
        {
            _responseBuffer.Clear();
        }

        lock (_statusResponseLock)
        {
            _statusResponseStatus = StatusResponseStatus.NotSent;
        }

        _lastFrameReceivedTime = default;
        Stretcher = null;
    }
}
