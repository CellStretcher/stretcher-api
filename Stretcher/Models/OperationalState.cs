namespace Stretcher.Models;

/// <summary>
///     Defines the operational states of the stretcher device.
/// </summary>
public enum OperationalState
{
    /// <summary>
    ///     The stretcher is not connected to a serial port.
    ///     No communication with the device is possible.
    /// </summary>
    Disconnected,

    /// <summary>
    ///     The stretcher is connected via serial port but not yet initialized.
    ///     Only <see cref="Stretcher.GetVersion"/>, <see cref="Stretcher.GetStatus"/> and
    ///     <see cref="Stretcher.Initialize"/> commands can be executed.
    /// </summary>
    Connected,

    /// <summary>
    ///     The stretcher has been initialized via the <see cref="Stretcher.Initialize"/> command.
    ///     All commands can be executed, but no movement command is currently being executed.
    /// </summary>
    Initialized,

    /// <summary>
    ///     A movement command is currently being executed.
    ///     New movement commands cannot be issued until this state is exited.
    /// </summary>
    Moving
}
