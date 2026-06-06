using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Gigasoft.ProEssentials;
using Gigasoft.ProEssentials.Enums;

namespace NexradRadar
{
    /// <summary>
    /// ProEssentials WinForms NEXRAD Radar Reflectivity — 2D Contour Chart  (.NET 8)
    ///
    /// Code-built WinForms port. Real NEXRAD WSR-88D Level II radar data from
    /// KFWS (Dallas/Fort Worth) rendered as an 800×450 = 360,000-value 2D contour
    /// chart with the official NWS standard reflectivity color table (43 bands,
    /// -10..76 dBZ), a geographic map background overlay, NullDataValueZ
    /// transparency, and a custom XYZ tooltip. Direct3D + ComputeShader.
    ///
    /// PORT NOTES (only host pieces changed; the binary loader, the NWS color
    /// interpolation, the PeCustomTrackingDataText handler, and the entire chart
    /// configuration — including GraphBmpFilename — are IDENTICAL to the WPF
    /// code-behind):
    ///   - MessageBox / MessageBoxButton.OK -> WinForms MessageBox / MessageBoxButtons.OK
    ///   - Application.Current.Shutdown()    -> Application.Exit()
    ///   - System.Windows.Media.Color        -> System.Drawing.Color
    ///   - PesgoWpf control                  -> Pesgo
    ///   - events wired with WPF delegate types (MouseEventHandler /
    ///     PesgoWpf.CustomTrackingDataTextEventHandler) -> plain += in code
    ///   - MouseMove geometry: System.Windows.Point/Rect -> System.Drawing
    ///     Point/Rectangle (LastMouseMove/GetRectGraph return Drawing types;
    ///     Rectangle.Contains(Point) exists); this.Title -> this.Text.
    /// </summary>
    public class MainForm : Form
    {
        private Pesgo Pesgo1;

        public MainForm()
        {
            Pesgo1 = new Pesgo();
            Pesgo1.Dock = DockStyle.Fill;
            Controls.Add(Pesgo1);

            // Wire events (WPF wired these in the constructor with delegate types)
            Pesgo1.MouseMove                += Pesgo1_MouseMove;
            Pesgo1.PeCustomTrackingDataText += Pesgo1_PeCustomTrackingDataText;

            Text = "ProEssentials — NEXRAD WSR-88D Radar Reflectivity";
            ClientSize = new Size(1400, 900);
            MinimumSize = new Size(900, 500);
            StartPosition = FormStartPosition.CenterScreen;

            this.Load += MainForm_Load;
            this.FormClosing += MainForm_FormClosing;
        }

        // -----------------------------------------------------------------------
        // MainForm_Load — chart initialization (WinForms Form.Load)
        // -----------------------------------------------------------------------
        private void MainForm_Load(object sender, EventArgs e)
        {
            // Step 1 — Data dimensions
            int nSubsets = 450;  // grid rows — Y (south to north)
            int nPoints  = 800;  // grid columns — X (west to east)
            int nTotal   = nSubsets * nPoints;

            Pesgo1.PeData.Subsets = nSubsets;
            Pesgo1.PeData.Points  = nPoints;

            // Step 2 — Load sweep_ref_800x450.bin (pure .NET — IDENTICAL to WPF)
            float[] pMyZData = new float[nTotal];
            string binPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sweep_ref_800x450.bin");

            try
            {
                using (var fs = new FileStream(binPath, FileMode.Open))
                using (var reader = new BinaryReader(fs))
                {
                    for (int i = 0; i < nTotal; i++)
                    {
                        float v = reader.ReadSingle();
                        pMyZData[i] = float.IsNaN(v) ? -999.0f : v;
                    }
                }
            }
            catch
            {
                MessageBox.Show(
                    "sweep_ref_800x450.bin not found.\n\nMake sure the .bin file is in the same folder as the executable.",
                    "File Not Found", MessageBoxButtons.OK);
                Application.Exit();
                return;
            }

            // Step 3 — Build coordinate arrays and transfer data
            float[] pMyXData = new float[nPoints];
            float[] pMyYData = new float[nSubsets];
            for (int p = 0; p < nPoints;  p++) pMyXData[p] = (float)(p + 1);
            for (int s = 0; s < nSubsets; s++) pMyYData[s] = (float)(s + 1);

            Pesgo1.PeData.DuplicateDataX = DuplicateData.PointIncrement;
            Pesgo1.PeData.DuplicateDataY = DuplicateData.SubsetIncrement;

            Pesgo1.PeData.X.FastCopyFrom(pMyXData, nPoints);
            Pesgo1.PeData.Y.FastCopyFrom(pMyYData, nSubsets);
            Pesgo1.PeData.Z.FastCopyFrom(pMyZData, nTotal);

            Pesgo1.PeData.NullDataValueZ = -999.0;

            // Step 4 — NWS WSR-88D Standard Radar Reflectivity Color Table
            Pesgo1.PeGrid.Configure.ManualScaleControlZ = ManualScaleControl.MinMax;
            Pesgo1.PeGrid.Configure.ManualMinZ          = -10.0F;
            Pesgo1.PeGrid.Configure.ManualMaxZ          =  76.0F;

            int[,] anchors = {
                { -10,   8,   8,  12 },
                {  -5,  60,  60,  72 },
                {   0, 100, 100, 110 },
                {   5,   0, 236, 236 },
                {  10,   1, 160, 246 },
                {  15,   0,  60, 246 },
                {  20,   0, 255,   0 },
                {  25,   0, 200,   0 },
                {  30,   0, 139,   0 },
                {  35, 255, 255,   0 },
                {  40, 231, 192,   0 },
                {  45, 255, 144,   0 },
                {  50, 255,   0,   0 },
                {  55, 190,   0,   0 },
                {  60, 255,   0, 255 },
                {  65, 153,  85, 201 },
                {  70, 200, 200, 255 },
                {  76, 255, 255, 255 },
            };

            int   nAnchors = anchors.GetLength(0);
            int   nColors  = 43;
            float dBZMin   = -10.0F;
            float dBZMax   =  76.0F;
            float dBZStep  = (dBZMax - dBZMin) / nColors;

            Pesgo1.PeColor.SubsetColors.Clear();

            for (int c = 0; c < nColors; c++)
            {
                float dBZ = dBZMin + (c + 0.5F) * dBZStep; // midpoint of band

                int lo = 0, hi = 1;
                for (int a = 0; a < nAnchors - 1; a++)
                {
                    if (dBZ >= anchors[a, 0] && dBZ <= anchors[a + 1, 0])
                    {
                        lo = a; hi = a + 1; break;
                    }
                    if (a == nAnchors - 2) { lo = a; hi = a + 1; }
                }

                float span = anchors[hi, 0] - anchors[lo, 0];
                float t    = (span > 0) ? (dBZ - anchors[lo, 0]) / span : 0;
                t = Math.Max(0, Math.Min(1, t));

                int r = Math.Max(0, Math.Min(255, (int)(anchors[lo, 1] + t * (anchors[hi, 1] - anchors[lo, 1]))));
                int g = Math.Max(0, Math.Min(255, (int)(anchors[lo, 2] + t * (anchors[hi, 2] - anchors[lo, 2]))));
                int b = Math.Max(0, Math.Min(255, (int)(anchors[lo, 3] + t * (anchors[hi, 3] - anchors[lo, 3]))));

                Pesgo1.PeColor.SubsetColors[c] = Color.FromArgb(255, (byte)r, (byte)g, (byte)b);
            }

            // SubsetShades: 55% darker version of each color
            Pesgo1.PeColor.SubsetShades.Clear();
            for (int c = 0; c < nColors; c++)
            {
                Color sc = Pesgo1.PeColor.SubsetColors[c];
                Pesgo1.PeColor.SubsetShades[c] = Color.FromArgb(255,
                    (byte)(sc.R * 0.55), (byte)(sc.G * 0.55), (byte)(sc.B * 0.55));
            }

            // Step 5 — Contour color plotting method
            Pesgo1.PeLegend.ContourLegendPrecision = ContourLegendPrecision.ZeroDecimals;
            Pesgo1.PeLegend.ContourStyle           = true;
            Pesgo1.PeLegend.Location               = LegendLocation.Left;

            Pesgo1.PePlot.Allow.ContourColors        = true;
            Pesgo1.PePlot.Allow.ContourColorsShadows = true;
            Pesgo1.PePlot.Method                     = SGraphPlottingMethod.ContourColors;
            Pesgo1.PeUserInterface.Menu.DataShadow   = MenuControl.Hide;

            Pesgo1.PePlot.Allow.Line             = false;
            Pesgo1.PePlot.Allow.Point            = false;
            Pesgo1.PePlot.Allow.Bar              = false;
            Pesgo1.PePlot.Allow.Area             = false;
            Pesgo1.PePlot.Allow.Spline           = false;
            Pesgo1.PePlot.Allow.SplineArea       = false;
            Pesgo1.PePlot.Allow.PointsPlusLine   = false;
            Pesgo1.PePlot.Allow.PointsPlusSpline = false;
            Pesgo1.PePlot.Allow.BestFitCurve     = false;
            Pesgo1.PePlot.Allow.BestFitLine      = false;
            Pesgo1.PePlot.Allow.Stick            = false;

            // Step 6 — Visual styling
            Pesgo1.PeColor.BitmapGradientMode = true;
            Pesgo1.PeColor.QuickStyle         = QuickStyle.DarkShadow;
            Pesgo1.PeConfigure.BorderTypes    = TABorder.NoBorder;
            Pesgo1.PeColor.GridBold           = true;

            // Step 7 — Grid
            Pesgo1.PeGrid.InFront                     = true;
            Pesgo1.PeGrid.LineControl                 = GridLineControl.Both;
            Pesgo1.PeGrid.Style                       = GridStyle.Dot;
            Pesgo1.PeGrid.GridBands                   = false;
            Pesgo1.PeGrid.Configure.AutoMinMaxPadding = 0;

            // Step 8 — Zoom and interaction (HorzAndVertMb: zoom box + middle-button pan)
            Pesgo1.PeUserInterface.Scrollbar.MouseDraggingX           = true;
            Pesgo1.PeUserInterface.Scrollbar.MouseDraggingY           = true;
            Pesgo1.PeUserInterface.Allow.ZoomStyle                    = ZoomStyle.Ro2Not;
            Pesgo1.PeUserInterface.Allow.Zooming                      = AllowZooming.HorzAndVertMb;
            Pesgo1.PeUserInterface.Scrollbar.MouseWheelFunction       = MouseWheelFunction.HorizontalVerticalZoom;
            Pesgo1.PeUserInterface.Scrollbar.MouseWheelZoomSmoothness = 3;
            Pesgo1.PeUserInterface.Scrollbar.MouseWheelZoomFactor     = 1.2F;
            Pesgo1.PeUserInterface.Scrollbar.ScrollingVertZoom        = true;
            Pesgo1.PeUserInterface.Scrollbar.ScrollingHorzZoom        = true;

            // Step 9 — Titles and fonts
            Pesgo1.PeString.MainTitle  = "NEXRAD Radar Reflectivity (dBZ)";
            Pesgo1.PeString.SubTitle   = "NWS Standard Color Table  |  KFWS Dallas/Fort Worth  |  800\u00d7450 Grid  |  ~1 km/pixel";
            Pesgo1.PeString.YAxisLabel = "Range (km)";
            Pesgo1.PeString.XAxisLabel = "Range (km)";

            Pesgo1.PeFont.FontSize = Gigasoft.ProEssentials.Enums.FontSize.Medium;
            Pesgo1.PeFont.Fixed    = true;

            Pesgo1.PeConfigure.TextShadows = TextShadows.BoldText;
            Pesgo1.PeFont.MainTitle.Bold   = true;
            Pesgo1.PeFont.SubTitle.Bold    = true;
            Pesgo1.PeFont.Label.Bold       = true;

            Pesgo1.PeUserInterface.Dialog.Axis    = false;
            Pesgo1.PeUserInterface.Dialog.Style   = false;
            Pesgo1.PeUserInterface.Dialog.Subsets = false;

            // Step 10 — Performance
            Pesgo1.PeConfigure.PrepareImages = true;
            Pesgo1.PeConfigure.CacheBmp      = true;

            // Step 11 — Cursor tooltip
            Pesgo1.PeUserInterface.HotSpot.Data                  = true;
            Pesgo1.PeUserInterface.Cursor.PromptTracking         = true;
            Pesgo1.PeUserInterface.Cursor.PromptStyle            = CursorPromptStyle.ZValue;
            Pesgo1.PeUserInterface.Cursor.PromptLocation         = CursorPromptLocation.ToolTip;
            Pesgo1.PeUserInterface.Cursor.TrackingCustomDataText = true;
            Pesgo1.PeUserInterface.Cursor.TrackingTooltipTitle   = "KFWS — Dallas/Fort Worth";
            Pesgo1.PeUserInterface.Cursor.Hand                   = (int)MouseCursorStyles.Arrow;
            Pesgo1.PeUserInterface.Cursor.HourGlassThreshold     = 9999999;

            // Step 12 — Geographic map background
            Pesgo1.PeColor.GraphBmpAlways     = true;
            Pesgo1.PeColor.GraphGradientStyle = GradientStyle.Horizontal;
            Pesgo1.PeColor.GraphGradientStart = Color.FromArgb(255, 255, 255, 255);
            Pesgo1.PeColor.GraphGradientEnd   = Color.FromArgb(255, 255, 255, 255);
            Pesgo1.PeColor.GraphBackground    = Color.FromArgb(0, 1, 0, 0);
            Pesgo1.PeColor.GraphBmpFilename   = "radar_background.png";
            Pesgo1.PeColor.GraphBmpStyle      = BitmapStyle.BitBltZooming;
            Pesgo1.PeColor.GraphBmpOpacity    = 70;

            // Step 13 — Export defaults
            Pesgo1.PeSpecial.DpiX = 600;
            Pesgo1.PeSpecial.DpiY = 600;
            Pesgo1.PeUserInterface.Dialog.ExportSizeDef  = ExportSizeDef.NoSizeOrPixel;
            Pesgo1.PeUserInterface.Dialog.ExportTypeDef  = ExportTypeDef.Png;
            Pesgo1.PeUserInterface.Dialog.ExportDestDef  = ExportDestDef.Clipboard;
            Pesgo1.PeUserInterface.Dialog.ExportUnitXDef = "1280";
            Pesgo1.PeUserInterface.Dialog.ExportUnitYDef = "768";
            Pesgo1.PeUserInterface.Dialog.ExportImageDpi = 300;
            Pesgo1.PeUserInterface.Dialog.AllowEmfExport = false;
            Pesgo1.PeUserInterface.Dialog.AllowWmfExport = false;

            // Step 14 — Rendering engine
            Pesgo1.PeConfigure.Composite2D3D         = Composite2D3D.Foreground;
            Pesgo1.PeConfigure.RenderEngine          = RenderEngine.Direct3D;
            Pesgo1.PeData.ComputeShader              = true;
            Pesgo1.PeConfigure.AntiAliasGraphics     = true;
            Pesgo1.PeFunction.Force3dxNewColors      = true;
            Pesgo1.PeFunction.Force3dxVerticeRebuild = true;

            Pesgo1.PeFunction.ReinitializeResetImage();
            Pesgo1.Invalidate();
        }

        // -----------------------------------------------------------------------
        // Pesgo1_MouseMove — show Z value in the title bar on hover.
        // PORT NOTE: WPF System.Windows.Point/Rect -> System.Drawing Point/Rectangle
        // (LastMouseMove/GetRectGraph return Drawing types on the WinForms build).
        // this.Title -> this.Text.
        // -----------------------------------------------------------------------
        private void Pesgo1_MouseMove(object sender, MouseEventArgs e)
        {
            System.Drawing.Point     pt   = Pesgo1.PeUserInterface.Cursor.LastMouseMove;
            System.Drawing.Rectangle rect = Pesgo1.PeFunction.GetRectGraph();

            if (rect.Contains(pt))
            {
                if (Pesgo1.PeUserInterface.HotSpot.Data == false)
                {
                    this.Text = "Interpolated dBZ: " +
                        String.Format("{0:0.0}", Pesgo1.PeUserInterface.Cursor.CursorValueZ);
                }
                else
                {
                    Gigasoft.ProEssentials.Structs.HotSpotData ds = Pesgo1.PeFunction.GetHotSpot();
                    if (ds.Type == HotSpotType.DataPoint)
                    {
                        float z = Pesgo1.PeData.Z[ds.Data1, ds.Data2];
                        this.Text = z <= -998
                            ? "No radar data"
                            : "dBZ: " + z.ToString("0.0");
                    }
                }
            }
        }

        // -----------------------------------------------------------------------
        // Pesgo1_PeCustomTrackingDataText — custom tooltip content.
        // IDENTICAL to WPF (chart event; args type and members unchanged).
        // -----------------------------------------------------------------------
        private void Pesgo1_PeCustomTrackingDataText(object sender,
            Gigasoft.ProEssentials.EventArg.CustomTrackingDataTextEventArgs e)
        {
            float z = (float)Pesgo1.PeUserInterface.Cursor.CursorValueZ;
            string zStr = z <= -998 ? "No data" : String.Format("{0:0.0} dBZ", z);

            string s  = String.Format("X : {0:0.0} km\n", Pesgo1.PeUserInterface.Cursor.CursorValueX);
            s        += String.Format("Y : {0:0.0} km\n", Pesgo1.PeUserInterface.Cursor.CursorValueY);
            s        += String.Format("Z : {0}", zStr);

            e.TrackingText = s;
        }

        // WPF Window.Closing -> WinForms FormClosing
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
        }
    }
}
