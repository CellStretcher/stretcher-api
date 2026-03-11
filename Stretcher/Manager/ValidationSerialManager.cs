using System.Globalization;
using System.IO.Ports;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     An implementation of <see cref="ISerialManager"/> used for validation and testing purposes.
/// </summary>
/// <remarks>
///     This manager simulates serial communication without actually communicating with a physical device.
///     It allows direct manipulation of motor positions and message parsing for testing and validation.
///     Unlike the real <see cref="SerialManager"/>, this implementation does not open actual serial ports
///     or handle real hardware communication.
/// </remarks>
public class ValidationSerialManager() : ISerialManager
{
    /// <summary>
    ///     Indicates whether the serial connection is established.
    /// </summary>
    /// <remarks>
    ///     For this implementation, this flag can be manually set.
    /// </remarks>
    public bool IsConnected => false;

    /// <summary>
    ///     A reference to the <see cref="Stretcher"/> instance being tested.
    /// </summary>
    /// <remarks>
    ///     This reference is used to update the motor positions when messages are sent.
    /// </remarks>
    public Stretcher? Stretcher { get; set; }

    /// <summary>
    ///     Processes a movement message and updates the motor positions accordingly.
    /// </summary>
    /// <remarks>
    ///     This method simulates the response from the device by parsing the movement command
    ///     and updating the internal motor position state. In a real scenario, this would
    ///     correspond to the device reporting its new position after executing a movement.
    /// </remarks>
    /// <param name="message">The movement message in the format "M;MODE;rightX;leftX;y;time"
    ///     where rightX, leftX, and y are position deltas.</param>
    /// <exception cref="Exception">Thrown if the message format is invalid or cannot be parsed.</exception>
    public void SendMessage(string message)
    {
        if (Stretcher == null)
            return;
        
        try
        {
            var positions = message.Split(';');
            Stretcher.RightArm = int.Parse(positions[1], CultureInfo.InvariantCulture);
            Stretcher.LeftArm = int.Parse(positions[2], CultureInfo.InvariantCulture);
            Stretcher.YAxis = int.Parse(positions[3], CultureInfo.InvariantCulture);
        }
        catch (Exception e)
        {
            ApiLog.Log.Error("ValidationSerialManager: Unexpected message: {Message}. Error: {Error}",
                message, e.Message);
            throw;
        }
    }
    
    /// <summary>
    ///     Manually sets the motor positions for testing or validation purposes.
    /// </summary>
    /// <remarks>
    ///     This method allows tests to directly set the motor positions without going through
    ///     the message parsing logic. This is useful for setting up specific validation scenarios.
    /// </remarks>
    /// <param name="rightArm">The position of the right arm in steps.</param>
    /// <param name="leftArm">The position of the left arm in steps.</param>
    /// <param name="yAxis">The position of the Y-axis in steps.</param>
    public void SetMotorPositions(int rightArm, int leftArm, int yAxis)
    {
        if (Stretcher == null)
            return;
        
        Stretcher.RightArm = rightArm;
        Stretcher.LeftArm = leftArm;
        Stretcher.YAxis = yAxis;
    }

    /// <summary>
    ///     Closes the serial connection (no-op for test implementation).
    /// </summary>
    /// <remarks>
    ///     This method is provided for compatibility with the <see cref="ISerialManager"/> interface
    ///     but does nothing in the test implementation since no actual serial port is opened.
    /// </remarks>
    public void Close() {}

    /// <summary>
    ///     Establishes a serial connection (no-op for test implementation).
    /// </summary>
    /// <remarks>
    ///     This method is provided for compatibility with the <see cref="ISerialManager"/> interface
    ///     but does nothing in the test implementation since no actual serial port communication occurs.
    /// </remarks>
    /// <param name="portName">The name of the serial port (ignored in test implementation).</param>
    /// <param name="callback">The callback handler for serial data reception (not used in test implementation).</param>
    /// <param name="baudRate">The baud rate for the connection (ignored in test implementation, default: 115200).</param>
    public void Connect(string portName, SerialDataReceivedEventHandler callback, int baudRate = 115200) {}
}