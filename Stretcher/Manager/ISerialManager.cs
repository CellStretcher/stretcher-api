using Stretcher.Models;

namespace Stretcher.Manager;

/// <summary>
///     Interface for managing serial communication.
///     Provides methods for connecting, sending messages, and closing the connection.
/// </summary>
public interface ISerialManager
{
    /// <summary>
    ///     A value indicating whether the serial port is currently connected.
    /// </summary>
    /// <value>
    ///     `true` if the serial port is open; otherwise, `false`.
    /// </value>
    public bool IsConnected { get; }

    /// <summary>
    ///     Sends a message over the serial connection.
    /// </summary>
    /// <param name="message">The message to send.</param>
    internal void SendMessage(string message);

    /// <summary>
    ///     Closes the serial connection.
    /// </summary>
    internal void Close();

    /// <summary>
    ///     Establishes a serial connection with the specified port name and baud rate.
    /// </summary>
    /// <param name="portName">The name of the serial port to connect to.</param>
    /// <param name="updateCallback">
    ///     Callback invoked when a response was parsed.
    ///     Parameters: response type, new motor positions, version string.
    /// </param>
    /// <param name="baudRate">The baud rate for the connection. Default is 115200.</param>
    internal void Connect(string portName, Action<char, MotorPositions, string> updateCallback, int baudRate = 115200);
}