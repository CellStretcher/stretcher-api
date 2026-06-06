using System.Globalization;
using Stretcher.Models;
using Stretcher.Utils;

namespace Stretcher.Manager;

/// <summary>
///     An implementation of <see cref="ISerialManager" /> used for validation and testing purposes.
/// </summary>
/// <remarks>
///     This manager simulates serial communication without actually communicating with a physical device.
/// </remarks>
public class SimulationSerialManager(bool realisticSimulation = false) : ISerialManager 
{
    /// <summary>
    ///     A reference to the <see cref="Stretcher" /> using this simulation serial manager.
    /// </summary>
    public Stretcher? Stretcher { get; set; }

    /// <summary>
    ///     Indicates whether the serial connection is established.
    /// </summary>
    public bool IsConnected { get; set; }
    
    /// <summary>
    ///     Indicates whether stretcher is initialized and ready to process movement commands.
    /// </summary>
    public bool IsInitialized { get; set; }
    
    /// <summary>
    ///     Predefined port name simulating an uninitialized stretcher.
    /// </summary>
    public const string PortNameUninitialized = "SimulatedPort-Uninitialized";

    /// <summary>
    ///     Predefined port name simulating an initialized stretcher.
    /// </summary>
    public const string PortNameInitialized = "SimulatedPort-Initialized";

    /// <summary>
    ///     A cancellation token source used to cancel ongoing simulated movements when a stop command is received.
    /// </summary>
    public CancellationTokenSource CancellationTokenSource { get; set; } = new();
    
    /// <summary>
    ///     Processes a movement message and updates the motor positions accordingly.
    /// </summary>
    /// <param name="message">
    ///     The movement message in the format "M;MODE;rightX;leftX;y;time"
    ///     where rightX, leftX, and y are position deltas.
    /// </param>
    /// <param name="withTimeout">
    ///     Indicates if the message should have a timeout, default is <c>true</c>.
    ///     Not used in this implementation.
    /// </param>
    public void SendMessage(string message, bool withTimeout = true)
    {
        ApiLog.Log.Verbose("SimulationSerialManager received message: {Message}", message);
        
        if (Stretcher == null)
            return;

        try
        {
            switch (message[0])
            {
                case 'I':
                    var initPosition = new MotorPositions(2500, 2500, 200);
                    if (realisticSimulation)
                    {
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            Thread.Sleep(2000);
                            Stretcher.HandleResponse('R', initPosition, string.Empty);
                        });
                    }
                    else
                    {
                        Stretcher.HandleResponse('R', initPosition, string.Empty);
                    }
                    break;
                case 'v':
                    Stretcher.HandleResponse('v',null, realisticSimulation ? "Simulation" : "Debug");
                    break;
                case 's':
                    Stretcher.HandleResponse('s', Stretcher.MotorPositions, string.Empty);
                    break;
                case 'H':
                    CancellationTokenSource.Cancel();
                    IsInitialized = false;
                    break;
                case 'M':
                    if (!IsInitialized && Stretcher.State.OperationalState < OperationalState.Initialized)
                        return;
                    
                    var positions = message.Split(';');
                    var rightArm = Stretcher.MotorPositions.RightArmX + int.Parse(positions[2], CultureInfo.InvariantCulture);
                    var leftArm = Stretcher.MotorPositions.LeftArmX + int.Parse(positions[3], CultureInfo.InvariantCulture);
                    var yAxis = Stretcher.MotorPositions.Y + int.Parse(positions[4], CultureInfo.InvariantCulture);
                    var newPositions = new MotorPositions(rightArm, leftArm, yAxis);

                    if (realisticSimulation)
                    {
                        var duration = TimeSpan.FromMilliseconds(int.Parse(positions[5], CultureInfo.InvariantCulture));
                        SimulateMovement(newPositions, duration);
                    }
                    else
                    {
                        Stretcher.HandleResponse('R', newPositions, string.Empty);
                    }
                    break;
            }        
        }
        catch (Exception e)
        {
            ApiLog.Log.Error("SimulationSerialManager: Unexpected message: {Message}. Error: {Error}",
                message, e.Message);
        }
    }

    /// <summary>
    ///     Simulates a movement to the given target positions over a given duration by progressively
    ///     reporting intermediate motor positions.
    /// </summary>
    /// <param name="targetPositions">The <see cref="MotorPositions"/> the stretcher should reach at the end of the movement.</param>
    /// <param name="duration">The time the simulated movement should take.</param>
    public void SimulateMovement(MotorPositions targetPositions, TimeSpan duration)
    {
        if (Stretcher == null)
            return;

        const int updatesPerSecond = 100;

        var startPositions = Stretcher.MotorPositions;
        CancellationTokenSource = new CancellationTokenSource();
        var token = CancellationTokenSource.Token;

        ThreadPool.QueueUserWorkItem(_ =>
        {
            var totalUpdates = Math.Max(1, (int)Math.Round(duration.TotalSeconds * updatesPerSecond));
            var interval = TimeSpan.FromSeconds(1.0 / updatesPerSecond);

            for (var step = 1; step < totalUpdates; step++)
            {
                if (token.IsCancellationRequested)
                    return;

                var progress = (double)step / totalUpdates;
                var intermediate = new MotorPositions(
                    (int)Math.Round(startPositions.RightArmX + (targetPositions.RightArmX - startPositions.RightArmX) * progress),
                    (int)Math.Round(startPositions.LeftArmX + (targetPositions.LeftArmX - startPositions.LeftArmX) * progress),
                    (int)Math.Round(startPositions.Y + (targetPositions.Y - startPositions.Y) * progress));

                Stretcher.HandleResponse('A', intermediate, string.Empty);

                if (step < totalUpdates)
                    Thread.Sleep(interval);
            }

            // Acknowledge the completed movement so the stretcher leaves the moving state.
            Stretcher.HandleResponse('R', targetPositions, string.Empty);
        });
    }

    /// <summary>
    ///     Sets up the stretcher with the provided configuration and motor positions.
    ///     This method is used to initialize the stretcher and serial manager state
    ///     for validation purposes.
    /// </summary>
    /// <param name="stretcher">The <see cref="Stretcher"/> used.</param>
    /// <param name="motorPositions">The <see cref="Models.MotorPositions"/> the stretcher is set to.</param>
    /// <param name="config">
    ///     The optional <see cref="Models.StretcherConfig"/> the stretcher should use, if not provided
    ///     the <see cref="Models.StretcherConfig"/> of the given <see cref="Manager.ConfigManager"/> is used.
    /// </param>
    public void SetUpForValidation(Stretcher stretcher, MotorPositions motorPositions, StretcherConfig? config = null)
    {
        IsConnected = true;
        IsInitialized = true;
        Stretcher = stretcher;
        Stretcher.OverrideStretcherConfig = config;
        Stretcher.State.SetState(OperationalState.Initialized);
        Stretcher.MotorPositions = motorPositions;
        stretcher.SetHundredPercent();
    }

    /// <summary>
    ///     Closes the serial connection.
    /// </summary>
    public void Close()
    {
        IsConnected = false;
    }

    /// <summary>
    ///     Establishes a serial connection.
    /// </summary>
    /// <param name="stretcher">The stretcher using this serial manager.</param>
    /// <param name="portName">The name of the serial port.</param>
    /// <param name="baudRate">The baud rate for the connection (ignored in this implementation, default: 115200).</param>
    public void Connect(Stretcher stretcher, string portName, int baudRate = 115200)
    {
        IsConnected = true;
        IsInitialized = portName == PortNameInitialized;
        Stretcher = stretcher;
    }
}