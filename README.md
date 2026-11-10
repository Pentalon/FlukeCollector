# FlukeCollector

Windows tool for the Fluke 8846A bench multimeter: reads measurements over LAN (SCPI, raw TCP port 3490), shows them in a front-panel style window, logs them to CSV at a configurable interval and plots them.

## Status

Working: connection with automatic reconnect, live reading in the front-panel window, logging to CSV and plot with CSV loading in the Analyze window (ANALYZE).
Function keys and RANGE switch the meter.
ZERO works. Diagnostic SCPI trace can be switched on in the setup window.
Open: MEAS SETUP, softkeys, TRIG, MEMORY.

## Requirements

- Windows
- Visual Studio 2026 with the ".NET desktop development" workload
- .NET 10 SDK

## Build

Open `FlukeCollector.slnx` in Visual Studio and press F5.

## Tech

- C#, WinForms, .NET 10
- ScottPlot.WinForms (NuGet) for the plot window
