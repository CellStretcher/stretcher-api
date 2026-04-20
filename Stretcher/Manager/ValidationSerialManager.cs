using System.Globalization;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     An implementation of <see cref="ISerialManager" /> used for validation and testing purposes.
/// </summary>
/// <remarks>
///     This manager simulates serial communication without actually communicating with a physical device.
///     It allows direct manipulation of motor positions and message parsing for testing and validation.
///     Unlike the real <see cref="SerialManager" />, this implementation does not open actual serial ports
///     or handle real hardware communication.
/// </remarks>
public class ValidationSerialManager : ISerialManager
{
    /// <summary>
    ///     A reference to the <see cref="Stretcher" /> instance being tested.
    /// </summary>
    /// <remarks>
    ///     This reference is used to update the motor positions when messages are sent.
    /// </remarks>
    public Stretcher? Stretcher { get; set; }

    /// <summary>
    ///     Indicates whether the serial connection is established.
    /// </summary>
    /// <remarks>
    ///     For this implementation, this flag can be manually set.
    /// </remarks>
    public bool IsConnected { get; set; } = true;

    /// <summary>
    ///     Processes a movement message and updates the motor positions accordingly.
    /// </summary>
    /// <remarks>
    ///     This method simulates the response from the device by parsing the movement command
    ///     and updating the internal motor position state. In a real scenario, this would
    ///     correspond to the device reporting its new position after executing a movement.
    /// </remarks>
    /// <param name="message">
    ///     The movement message in the format "M;MODE;rightX;leftX;y;time"
    ///     where rightX, leftX, and y are position deltas.
    /// </param>
    /// <param name="withTimeout">Indicates if the message should have a timeout, default is <c>true</c>.</param>
    public void SendMessage(string message, bool withTimeout = true)
    {
        if (Stretcher == null)
            return;

        try
        {
            var positions = message.Split(';');
            var rightArm = Stretcher.MotorPositions.RightArmX + int.Parse(positions[2], CultureInfo.InvariantCulture);
            var leftArm = Stretcher.MotorPositions.LeftArmX + int.Parse(positions[3], CultureInfo.InvariantCulture);
            var yAxis = Stretcher.MotorPositions.Y + int.Parse(positions[4], CultureInfo.InvariantCulture);

            var newPositions = new MotorPositions(rightArm, leftArm, yAxis);
            Stretcher.HandleResponse('R', newPositions, string.Empty);
        }
        catch (Exception e)
        {
            ApiLog.Log.Error("ValidationSerialManager: Unexpected message: {Message}. Error: {Error}",
                message, e.Message);
        }
    }

    /// <summary>
    ///     Sets up the stretcher with the provided configuration and motor positions.
    ///     This method is used to initialize the stretcher state for validation purposes.
    /// </summary>
    /// <param name="stretcher">The <see cref="Stretcher"/> used.</param>
    /// <param name="motorPositions">The <see cref="Models.MotorPositions"/> the stretcher is set to.</param>
    /// <param name="config">The optional <see cref="Models.StretcherConfig"/> the stretcher should use, if not provided the <see cref="Models.StretcherConfig"/> of the given <see cref="Manager.ConfigManager"/> is used.</param>
    public void SetUpStretcher(Stretcher stretcher, MotorPositions motorPositions, StretcherConfig? config = null)
    {
        Stretcher = stretcher;

        Stretcher.OverrideStretcherConfig = config;
        Stretcher.State.SetState(OperationalState.Initialized);
        Stretcher.MotorPositions = motorPositions;
        stretcher.SetHundredPercent();
    }

    /// <summary>
    ///     Closes the serial connection (no-op for test implementation).
    /// </summary>
    /// <remarks>
    ///     This method is provided for compatibility with the <see cref="ISerialManager" /> interface
    ///     but does nothing in the test implementation since no actual serial port is opened.
    /// </remarks>
    public void Close()
    {
    }

    /// <summary>
    ///     Establishes a serial connection (no-op for test implementation).
    /// </summary>
    /// <remarks>
    ///     This method is provided for compatibility with the <see cref="ISerialManager" /> interface
    ///     but does nothing in this implementation since no actual serial port communication occurs.
    /// </remarks>
    /// <param name="stretcher">The stretcher using this serial manager.</param>
    /// <param name="portName">The name of the serial port (ignored in test implementation).</param>
    /// <param name="baudRate">The baud rate for the connection (ignored in test implementation, default: 115200).</param>
    public void Connect(Stretcher stretcher, string portName, int baudRate = 115200)
    {
    }
}