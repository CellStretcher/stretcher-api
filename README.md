<div align="center">

# StretcherAPI

[![CI](https://github.com/CellStretcher/stretcher-api/actions/workflows/ci.yml/badge.svg?event=pull_request)](https://github.com/CellStretcher/stretcher-api/actions/workflows/ci.yml)
[![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/download/dotnet/9.0)
[![NuGet](https://img.shields.io/badge/NuGet-Stretcher-004880?logo=nuget&logoColor=white)](https://github.com/orgs/CellStretcher/packages/nuget/package/Stretcher)

.NET library for controlling a cell stretcher, a device that stretches and contracts a membrane, over a serial port. It powers the desktop app [StretcherUI](https://github.com/CellStretcher/stretcher-ui).

</div>

## Features

- Serial connection to the device on Windows and macOS
- Stretch, contract and move with linear or sinusoidal motion
- Balanced stretching that keeps the current membrane position
- Distances in steps or percent, durations in milliseconds or percent of the maximum speed
- Validation and automatic correction of movements that exceed the device limits
- Device limits configurable through a JSON file
- Simulation for developing without a device

## Installation

The `Stretcher` package is hosted on [GitHub Packages](https://github.com/orgs/CellStretcher/packages/nuget/package/Stretcher), which always requires authentication.

1. Create a [personal access token (classic)](https://github.com/settings/tokens) with the `read:packages` scope.
2. Add the package source. On macOS, also append `--store-password-in-clear-text`, because .NET can only encrypt the token on Windows.

   ```sh
   dotnet nuget add source https://nuget.pkg.github.com/CellStretcher/index.json --name github --username <github user> --password <token>
   ```

3. Add the package to your project:

   ```sh
   dotnet add package Stretcher
   ```

## Getting started

> [!WARNING]
> Clear the stretcher arms before initializing the device. Anything left on them can cause permanent damage.

```csharp
using Stretcher.Manager;
using Stretcher.Models;

var stretcher = new Stretcher.Stretcher(new SerialManager(), new ConfigManager());
stretcher.ErrorHandler = Console.Error.WriteLine;

// StretcherUtils.GetSerialPorts() in Stretcher.Utils lists the available ports
stretcher.Connect("COM3");

stretcher.Initialize();
WaitUntilReady();

// Move to an absolute position and use it as the 100% reference
stretcher.GoTo(new MotorPositions(5000, 5000, 900), Time.FromSpeedPercentage(50));
WaitUntilReady();
stretcher.SetHundredPercent();

// Stretch by 10% within two seconds
var result = stretcher.Stretch(Distance.FromPercentage(10), Time.FromMilliseconds(2000));
Console.WriteLine(result.Status);
WaitUntilReady();

stretcher.Disconnect();

// Commands return immediately, so wait until the device has finished
void WaitUntilReady()
{
    if (!SpinWait.SpinUntil(
            () => stretcher.State.OperationalState is OperationalState.Initialized,
            TimeSpan.FromMinutes(1)))
        throw new TimeoutException("The stretcher is not ready.");
}
```

Percentages of X distances refer to the 100% reference, so set it before using them.

### Commands

| Method | Action |
| --- | --- |
| `Stretch` / `Contract` | Move both arms apart or together |
| `StretchBalanced` / `ContractBalanced` | Same, but keep the current membrane position |
| `MoveLeft` / `MoveRight` / `MoveForward` / `MoveBackward` | Move the arms in one direction |
| `Move` | Move by individual distances |
| `GoTo` | Go to motor positions, a stretch percentage or a point on the membrane |
| `Stop` | Stop the movement, the device must be initialized again afterwards |

Each movement returns a `MovementResult` with its status, the validation errors and the executed movement.

### Simulation

Use a `SimulationSerialManager` to run your code without a device:

```csharp
var stretcher = new Stretcher.Stretcher(new SimulationSerialManager(true), new ConfigManager());
stretcher.Connect(SimulationSerialManager.PortNameUninitialized);
```

With `true`, movements take as long as on a real device. Without it, they finish immediately.

### Configuration

`ConfigManager` reads the device limits from `config/stretcher_api_config.json` or the path you pass to it, and uses the defaults if the file is missing or invalid. Logs are written to the console and the `logs` folder. Set the environment variable `LEVEL` to change the log level, for example to `Debug`.

## Development

You need the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).

```sh
dotnet build                                                   # build the library
dotnet test                                                    # run the tests
dotnet tool restore                                            # install the linter
dotnet tool run roslynator analyze --severity-level hidden     # lint, any finding fails the CI
```

To release a new version, update `<Version>` in [`Stretcher.csproj`](Stretcher/Stretcher.csproj) and push a matching tag, for example `v1.0.0`. The [release workflow](.github/workflows/release.yml) then publishes the package to GitHub Packages.

## Documentation

Usage and technical details are covered in the [documentation](https://stretcher.pndl.net/).

## License

StretcherAPI is licensed under the [GNU General Public License v3.0](LICENSE).
