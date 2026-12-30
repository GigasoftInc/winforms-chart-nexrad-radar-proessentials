# NEXRAD WSR-88D Radar Reflectivity — WinForms

ProEssentials v10 **WinForms .NET 8** — real NEXRAD Level II radar data from KFWS
(Dallas/Fort Worth) rendered as an 800×450 2D contour chart with the official NWS
standard reflectivity color table, a geographic map background, and a custom XYZ
tooltip. Direct3D + ComputeShader.

![NEXRAD Radar WinForms](docs/winforms-chart-2d-contour-nexrad-radar-proessentials.png)

## What This Demonstrates
- **360,000 reflectivity values** (dBZ) on an ~1 km/pixel Cartesian grid.
- **NWS standard color table** — 43 bands from -10 to 76 dBZ, built by anchor
  interpolation into `SubsetColors` (not a preset ramp).
- **NullDataValueZ transparency** — out-of-range pixels show the map through.
- **Geographic map background** (`GraphBmpFilename` + `BitBltZooming`) at 70% opacity.
- **Custom XYZ tooltip** (`PeCustomTrackingDataText`) + title-bar dBZ readout.
- **Code-built UI** — single chart in `MainForm.cs`; no `.Designer.cs` / `.resx`.

## WinForms vs WPF
The binary loader, the NWS color interpolation, the tracking-text handler, and the
entire chart configuration (including `GraphBmpFilename`) are identical to the WPF
version. Host changes: WinForms `MessageBox`/`Application.Exit()`/`System.Drawing.
Color`; the MouseMove handler uses `System.Drawing.Point`/`Rectangle` and writes
`this.Text` (was `this.Title`); events wired with plain `+=`.

➡️ WPF version: [wpf-chart-nexrad-radar-reflectivity-proessentials](https://github.com/GigasoftInc/wpf-chart-nexrad-radar-reflectivity-proessentials)

- [React 3D weather radar](https://github.com/GigasoftInc/react-nexrad-3d-weather-radar-viewer-proessentials), live in the browser, with storms in 3D

## Data Files
`radar_background.png` is included. `sweep_ref_800x450.bin` (~1.4 MB) is **not**
included — place it in the project root (or regenerate from the included
`KFWS...V06` raw file via the Python scripts or the `NexradConverter/` C# project).
Both copy next to the executable on build.

## How to Run
1. Clone; place `sweep_ref_800x450.bin` in the root
2. Open `NexradRadar.sln` in Visual Studio 2022
3. Build → Rebuild Solution; press F5. Hover for the dBZ tooltip; middle-drag to pan.

## NuGet
References `ProEssentials.Chart.Net80.x64.Winforms` (>= 10.0.0.28).

## License
Example code is MIT licensed. ProEssentials requires a commercial license. Radar data: NOAA NEXRAD public archive.
