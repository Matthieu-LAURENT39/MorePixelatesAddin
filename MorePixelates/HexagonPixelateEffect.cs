using System;

using Cairo;
using Mono.Addins;

using Pinta.Core;
using Pinta.Gui.Widgets;

namespace MorePixelates
{
    public class HexagonPixelateEffect : BaseEffect
    {
        public override string Name => AddinManager.CurrentLocalizer.GetString("Hexagon Pixelate");

        public override string EffectMenuCategory => Translations.GetString("Distort");

        // TODO: Add icon

        public override bool IsConfigurable => true;

        public sealed override bool IsTileable => false;

        private readonly IChromeService chrome;
        private readonly IWorkspaceService workspace;
        public HexagonPixelateEffect(IServiceProvider services)
        {
            chrome = services.GetService<IChromeService>();
            workspace = services.GetService<IWorkspaceService>();
            EffectData = new HexagonPixelateData();
        }

        public override Task<bool> LaunchConfiguration()
            => chrome.LaunchSimpleEffectDialog(workspace, this, AddinManager.CurrentLocalizer);


        // Guaranteed to not be null, EffectData is set in the constructor
        HexagonPixelateData Data => (HexagonPixelateData)EffectData!;

        #region Rendering
        protected override void Render(
            ImageSurface source,
            ImageSurface destination,
            RectangleI roi)
        {
            // Parameters
            double radius = Data.Radius;
            CenterOffset<double> offset = Data.Offset;
            int borderWidth = Data.BorderWidth;
            ColorBgra borderColor = Data.BorderColor.ToColorBgra();

            // Get the image sizes
            RectangleI src_size = source.GetBounds();
            RectangleI dest_size = destination.GetBounds();

            // Calculate hexagon size and how much space to put between them
            // Also note that we use pointy-topped hexagons
            double hex_width = Math.Sqrt(3) * radius;
            double hex_height = 2.0 * radius;
            double horizontal_spacing = hex_width;
            double vertical_spacing = 0.75 * hex_height;

            // Calculate how many hexagons we need to draw to cover the whole image
            double offset_x = offset.Horizontal * (dest_size.Width / 2.0);
            double offset_y = offset.Vertical * (dest_size.Height / 2.0);

            int start_row = (int)Math.Floor((dest_size.Top - hex_height - offset_y) / vertical_spacing);
            int end_row = (int)Math.Ceiling((dest_size.Bottom + hex_height - offset_y) / vertical_spacing);
            int start_col = (int)Math.Floor((dest_size.Left - hex_width - offset_x) / horizontal_spacing);
            int end_col = (int)Math.Ceiling((dest_size.Right + hex_width - offset_x) / horizontal_spacing);

            var ctx = new Context(destination);
            // We need to disable antialiasing, otherwise the hexagons' borders will blend
            // TODO: Sadly this also makes the edges of the hexagons quite rough, maybe there's a better way?
            ctx.Antialias = Antialias.None;

            // Draw the hexagons
            var src_data = source.GetReadOnlyPixelData();
            for (int row = start_row; row <= end_row; row++)
            {
                for (int col = start_col; col <= end_col; col++)
                {
                    // Calculate the center position of the hexagon
                    double x_offset = (row % 2 == 0) ? 0.0 : horizontal_spacing / 2.0;
                    double x_center = col * horizontal_spacing + x_offset + (hex_width / 2.0) + offset_x;
                    double y_center = row * vertical_spacing + radius + offset_y;

                    ColorBgra color = Data.SampleMode == SampleMode.Average
                        ? SampleAverageColor(src_data, src_size, x_center, y_center, radius)
                        : SampleCenterColor(src_data, src_size, x_center, y_center);

                    DrawHexagon(ctx, x_center, y_center, radius, color, borderWidth, borderColor);
                }
            }
        }

        private static void DrawHexagon(
            Context g,
            double cx,
            double cy,
            double radius,
            ColorBgra color,
            int borderWidth,
            ColorBgra borderColor)
        {
            // We need an offset for the first angle so that the hexagon is pointy-topped
            // With an offset of 0, the first point is at (radius, 0) which is flat-topped
            // With -Math.PI / 2, we're rotating by -90°.
            // It's a bit hard to explain with comments, but you can visualize it easily by 
            // drawing it, and by remembering we're drawing lines between points from a circle.
            const double angle_offset = -Math.PI / 2.0;
            // Just in case we want to support different polygon shapes later
            const int sides = 6;

            // Draw the outer path
            g.NewPath();
            for (int i = 0; i < sides; i++)
            {
                double angle = angle_offset + (i * 2.0 * Math.PI / sides);
                double x = cx + radius * Math.Cos(angle);
                double y = cy + radius * Math.Sin(angle);
                g.LineTo(x, y);
            }
            g.ClosePath();

            // Fill with the sampled color
            g.SetSourceColor(new Color(
                color.R / 255.0,
                color.G / 255.0,
                color.B / 255.0,
                color.A / 255.0));

            g.FillPreserve();
            g.SetSourceColor(new Color(
                borderColor.R / 255.0,
                borderColor.G / 255.0,
                borderColor.B / 255.0,
                borderColor.A / 255.0));
            g.LineWidth = borderWidth;
            g.Stroke();
        }
        #endregion

        #region Sampling
        private static ColorBgra SampleCenterColor(
            ReadOnlySpan<ColorBgra> src_data,
            RectangleI src_size,
            double x_center,
            double y_center)
        {
            int sample_x = (int)Math.Clamp(Math.Round(x_center), 0, src_size.Width - 1);
            int sample_y = (int)Math.Clamp(Math.Round(y_center), 0, src_size.Height - 1);
            return src_data[sample_y * src_size.Width + sample_x];
        }

        // Check if (dx, dy) relative to the center of the hexagon is inside said hexagon
        // Adapted from: https://stackoverflow.com/questions/5193331/is-a-point-inside-regular-hexagon
        private static bool IsPointInHexagon(double dx, double dy, double radius)
        {
            double d = radius * 2.0;
            double scaled_x = Math.Abs(dx) / d;
            double scaled_y = Math.Abs(dy) / d;

            double a = 0.25 * Math.Sqrt(3.0);

            return (scaled_y <= a) && (a * scaled_x + 0.25 * scaled_y <= 0.5 * a);
        }

        private static ColorBgra SampleAverageColor(
            ReadOnlySpan<ColorBgra> src_data,
            RectangleI src_size,
            double x_center,
            double y_center,
            double radius)
        {
            // Get the bounds of pixels to check
            double hex_width = Math.Sqrt(3) * radius;
            double half_width = hex_width / 2.0;
            int min_x = (int)Math.Clamp(Math.Floor(x_center - half_width), 0, src_size.Width - 1);
            int max_x = (int)Math.Clamp(Math.Ceiling(x_center + half_width), 0, src_size.Width - 1);
            int min_y = (int)Math.Clamp(Math.Floor(y_center - radius), 0, src_size.Height - 1);
            int max_y = (int)Math.Clamp(Math.Ceiling(y_center + radius), 0, src_size.Height - 1);

            // We average RGB, but not A
            // TODO: maybe we should? or lower the weight of trasnparent pixels?
            long sum_b = 0;
            long sum_g = 0;
            long sum_r = 0;
            long count = 0;

            for (int y = min_y; y <= max_y; y++)
            {
                double dy = (y + 0.5) - y_center;
                int row_start = y * src_size.Width;
                for (int x = min_x; x <= max_x; x++)
                {
                    double dx = (x + 0.5) - x_center;
                    if (!IsPointInHexagon(dx, dy, radius))
                    {
                        continue;
                    }

                    ColorBgra color = src_data[row_start + x];
                    sum_b += color.B;
                    sum_g += color.G;
                    sum_r += color.R;
                    count++;
                }
            }

            // Needed as some hexagons near the edges can have no pixels
            if (count == 0)
            {
                return SampleCenterColor(src_data, src_size, x_center, y_center);
            }

            return ColorBgra.FromBgra(
                b: (byte)(sum_b / count),
                g: (byte)(sum_g / count),
                r: (byte)(sum_r / count),
                a: 255);
        }
        #endregion
    }

    #region Effect Data
    public sealed class HexagonPixelateData : EffectData
    {
        [Caption("Radius")]
        [MinimumValue(5), MaximumValue(200)]
        public int Radius { get; set; } = 20;

        [Caption("Sample mode")]
        public SampleMode SampleMode { get; set; } = SampleMode.Average;

        [Caption("Offset")]
        public CenterOffset<double> Offset { get; set; } = new(0, 0);

        [Caption("Border Width")]
        [MinimumValue(0), MaximumValue(50)]
        public int BorderWidth { get; set; } = 0;

        [Caption("Border Color")]
        public Color BorderColor { get; set; } = Color.Black;
    }

    public enum SampleMode
    {
        Average,
        Center,
    }
    #endregion
}

