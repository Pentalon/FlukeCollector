# FlukeCollector

Windows tool for the Fluke 8846A bench multimeter: reads measurements over LAN (SCPI, raw TCP port 3490), shows them in a front-panel style window, logs them to CSV at a configurable interval and plots them.

## Status

Project skeleton. No functionality yet.

## Requirements

- Windows
- Visual Studio 2026 with the ".NET desktop development" workload
- .NET 10 SDK

## Build

Open `FlukeCollector.slnx` in Visual Studio and press F5.

## Tech

- C#, WinForms, .NET 10
- ScottPlot (planned, for the plot window)
