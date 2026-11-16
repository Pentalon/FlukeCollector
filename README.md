# FlukeCollector

Windows tool for the Fluke 8846A bench multimeter: reads measurements over LAN (SCPI, raw TCP port 3490), shows them in a front-panel style window, logs them to CSV at a configurable interval and plots them.

## Portable version

`PORTABLE/FlukeCollector.zip` holds the program as one file, `FlukeCollector.exe`, for Windows.
No installation and no .NET runtime needed: unpack and start.
It is published by hand with the profile `FolderProfile.pubxml` (Release, win-x86, self-contained, single file
including the native libraries) and is not rebuilt with every commit. Version in the zip: 1.3.0.
It runs on Windows 10 and 11, 32 and 64 bit.

## Status

Version 1.0.0: core functions and configuration of the meter through the keys are complete and checked on the meter.
Since then: four channels in the Analyze window with time offset, clear and hide (1.1.0 to 1.3.0); interval of each channel in the legend, points on the curves and a help window (1.4.0); legend that can be moved and minimised (1.5.0).

Working: connection with automatic reconnect, live reading in the front-panel window, logging to CSV and plot with CSV loading in the Analyze window (ANALYZE).
The Analyze window has four channels in one plot: CH1 follows the logging, saved CSV files of the same quantity can be loaded
into the other channels to compare recordings. The time axis shows the time since the start; the plot is dark or white.
A loaded curve can be shifted in time to lay events on top of each other, hidden or cleared (right click on its key).
Recordings with different logging intervals can be compared: every reading is drawn at its own time, the legend names the interval
of each channel, and `Points` marks the readings. The legend can be dragged to any place in the plot and folded with a click on its title.
The `?` button opens the help of the window.
Function keys and RANGE switch the meter.
ZERO works. Diagnostic SCPI trace can be switched on in the setup window.
MEAS SETUP opens a softkey menu like on the meter (resolution, trigger, temperature unit, dBm reference, beeper, input impedance).
Left of the display a list shows the last readings with time, value and remark.
Debug (setup window): errors the meter reports after a command appear as lines of their own in that list.
TRIG takes a measurement while the meter waits for an external trigger.
The softkeys of DC volts, AC volts, DC current, AC current, resistance, diode test,
frequency, period and temperature work like on the meter
(ratio, filters, dB, dBm, current input, aperture, RTD type, R0, alpha, second measurement).
INSTR SETUP and MEMORY are not remote controlled: the keys show a notice, these functions are used on the meter.

## Requirements

- Windows 10 or 11
- Visual Studio 2026 with the ".NET desktop development" workload
- .NET 10 SDK

## Build

Open `FlukeCollector.slnx` in Visual Studio and press F5.

## Tech

- C#, WinForms, .NET 10
- ScottPlot.WinForms (NuGet) for the plot window
