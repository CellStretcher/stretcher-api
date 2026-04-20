namespace Stretcher.Models;

/// <summary>
///     Represents the lifecycle state of a status request/response exchange.
///     Used to rate-limit outgoing status commands so a new request is only
///     issued after the previous one has been fully handled.
/// </summary>
internal enum StatusResponseStatus
{
    /// <summary>
    ///     No status request is currently pending. A new status command may be sent.
    ///     This state is entered from the timeout timer callback after a response
    ///     has been processed.
    /// </summary>
    NotSent,

    /// <summary>
    ///     A status command has been sent and the manager is waiting for the
    ///     device to reply. Further status requests are suppressed while
    ///     in this state.
    /// </summary>
    WaitingForResponse,

    /// <summary>
    ///     A status response has been received from the device but has not yet
    ///     been processed by the timer callback. Further status requests are
    ///     suppressed while in this state.
    /// </summary>
    WaitingToBeProcessed
}
