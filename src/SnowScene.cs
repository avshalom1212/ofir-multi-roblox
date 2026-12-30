using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace OfirMultiRoblox;

/// <summary>A snowy dusk with one lit cabin per running Roblox client.</summary>
public sealed class SnowScene : FrameworkElement
{
    public const double Skyline = 290;
    private const int FlakeCount = 170;
    private const int MaxCabins = 6;
    // Snow fades behind the headline and its text so they stay easy to read.
    private static readonly Rect Words = new(24, 58, 440, 112);
    private const double CabinSpacing = 0.093;
    private const double FirstCabinAt = 0.945;
    private static readonly TimeSpan ActiveFrame = TimeSpan.FromMilliseconds(33);
    private static readonly TimeSpan InactiveFrame = TimeSpan.FromMilliseconds(66);

    private sealed class Flake { public double X, Y, Depth, Phase; }
    private sealed class Cabin { public int Id, Slot; public double Rise; public bool Leaving; }

    private readonly DrawingVisual _sky = new(), _far = new(), _near = new(), _life = new(), _ground = new(), _snow = new();
    private readonly Visual[] _layers;
    private readonly List<Flake> _flakes = [];
    private readonly List<Cabin> _cabins = [];
    private readonly Random _random = new(7);
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render) { Interval = ActiveFrame };
    private readonly Stopwatch _clock = new();
    private readonly Drawing _litCabin = DrawCabin(true), _darkCabin = DrawCabin(false);
    private double _time, _gust, _lean, _leanTarget;
    private bool _lit = true;

    public SnowScene()
    {
        _layers = [_sky, _far, _near, _life, _ground, _snow];
        foreach (var layer in _layers) AddVisualChild(layer);
        IsHitTestVisible = false;
        ClipToBounds = true;
        for (var i = 0; i < FlakeCount; i++)
            _flakes.Add(new Flake { X = _random.NextDouble(), Y = _random.NextDouble(), Depth = Math.Pow(_random.NextDouble(), 1.8), Phase = _random.NextDouble() * 6.3 });
        _timer.Tick += (_, _) =>
        {
            var seconds = Math.Min(_clock.Elapsed.TotalSeconds, 0.1);
            _clock.Restart();
            Advance(seconds);
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Stops when hidden and slows down in the background, so games keep the CPU.</summary>
    public void SetActivity(bool visible, bool focused)
    {
        _timer.Interval = focused ? ActiveFrame : InactiveFrame;
        if (visible && SystemParameters.ClientAreaAnimation) { _clock.Restart(); _timer.Start(); }
        else _timer.Stop();
    }

    public void ShowClients(IEnumerable<int> clientIds, bool lit)
    {
        var ids = clientIds.ToHashSet();
        _lit = lit;
        foreach (var cabin in _cabins) cabin.Leaving = !ids.Contains(cabin.Id);
        foreach (var id in ids.Where(id => _cabins.All(c => c.Id != id)))
        {
            var slot = Enumerable.Range(0, MaxCabins).FirstOrDefault(s => _cabins.All(c => c.Slot != s), -1);
            if (slot >= 0) _cabins.Add(new Cabin { Id = id, Slot = slot });
        }
        if (SystemParameters.ClientAreaAnimation) return;
        _cabins.RemoveAll(c => c.Leaving);
        foreach (var cabin in _cabins) cabin.Rise = 1;
        Advance(0);
    }

    /// <summary>A burst of wind, used when an account is opened.</summary>
    public void Gust() => _gust = 1;

    /// <param name="across">Mouse position across the window, 0 to 1.</param>
    public void LeanTowards(double across) => _leanTarget = 0.5 - across;

    private void Advance(double seconds)
    {
        if (ActualWidth <= 0) return;
        _time += seconds;
        _gust *= Math.Exp(-1.6 * seconds);
        _lean += (_leanTarget - _lean) * Math.Min(1, 4 * seconds);
        _far.Offset = new Vector(_lean * 10, 0);
        _near.Offset = new Vector(_lean * 20, 0);

        foreach (var cabin in _cabins) cabin.Rise = Math.Clamp(cabin.Rise + (cabin.Leaving ? -1.1 : 0.75) * seconds, 0, 1);
        _cabins.RemoveAll(c => c.Leaving && c.Rise <= 0);
        DrawLife();
        DrawSnow(seconds);
    }

    private void DrawSnow(double seconds)
    {
        using var dc = _snow.RenderOpen();
        var fallHeight = Skyline + 30;
        foreach (var flake in _flakes)
        {
            var speed = 16 + 50 * flake.Depth;
            flake.Y += speed * seconds / fallHeight;
            flake.X += (Math.Sin(_time * 0.7 + flake.Phase) * 7 + 6 + _gust * (260 + 420 * flake.Depth)) * seconds / ActualWidth;
            if (flake.Y > 1) { flake.Y -= 1; flake.X = _random.NextDouble(); }
            flake.X -= Math.Floor(flake.X);
            var size = 0.8 + 2.2 * flake.Depth;
            var spot = new Point(flake.X * ActualWidth, flake.Y * fallHeight - 5);
            var brush = Words.Contains(spot) ? FaintWhite : flake.Depth > 0.4 ? Brushes.White : HazyWhite;
            dc.DrawEllipse(brush, null, spot, size, size);
        }
    }

    private void DrawLife()
    {
        using var dc = _life.RenderOpen();
        foreach (var cabin in _cabins)
        {
            var x = ActualWidth * (FirstCabinAt - cabin.Slot * CabinSpacing);
            var sink = (1 - Settle(cabin.Rise)) * 84;
            dc.PushTransform(new TranslateTransform(x, Ridge(x) + 5 + sink));
            if (_lit)
                for (var i = 0; i < 4; i++)
                {
                    var age = (_time * 0.24 + i / 4.0 + cabin.Slot * 0.13) % 1;
                    dc.PushOpacity(0.55 * (1 - age) * Math.Min(1, age * 6) * cabin.Rise);
                    dc.DrawEllipse(Brushes.White, null, new Point(16 + age * age * 22 + _gust * age * 40, -66 - age * 38), 2.5 + age * 6, 2.5 + age * 6);
                    dc.Pop();
                }
            dc.DrawDrawing(_lit ? _litCabin : _darkCabin);
            dc.Pop();
        }
    }

    // Overshoots a little before resting.
    private static double Settle(double t) => 1 + 2.2 * Math.Pow(t - 1, 3) + 1.2 * Math.Pow(t - 1, 2);

    private double Ridge(double x) => Skyline - 16 + 9 * Math.Sin(x / 170 + 0.6) + 4 * Math.Sin(x / 61);

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        DrawStillLayers();
        Advance(0);
    }

    private void DrawStillLayers()
    {
        double width = ActualWidth, height = ActualHeight;
        using (var dc = _sky.RenderOpen())
            dc.DrawRectangle(Freeze(new LinearGradientBrush(new GradientStopCollection
            {
                new(Hex("#1B3F59"), 0), new(Hex("#3D6883"), 0.55), new(Hex("#97939B"), 0.69), new(Hex("#EDB98F"), 0.8),
            }, new Point(0, 0), new Point(0, 1))), null, new Rect(0, 0, width, Skyline));

        using (var dc = _far.RenderOpen())
        {
            dc.DrawGeometry(Paint("#6C90A6"), null, Land(width, height, x => 226 - 20 * Math.Abs(Math.Sin(x / 118 + 1)) - 9 * Math.Abs(Math.Sin(x / 43))));
            dc.DrawGeometry(Paint("#9AB6C6"), null, Land(width, height, x => 250 + 10 * Math.Sin(x / 131 + 2) + 4 * Math.Sin(x / 47)));
        }
        using (var dc = _near.RenderOpen())
        {
            var trees = new Random(21);
            for (var x = -20.0; x < width + 20; x += 15 + trees.NextDouble() * 34)
                DrawPine(dc, x, Ridge(x) + 6, 26 + trees.NextDouble() * 34 * (0.35 + 0.65 * Math.Clamp(x / width, 0, 1)));
        }
        using (var dc = _ground.RenderOpen())
        {
            dc.DrawGeometry(Paint("#F1F6F8"), null, Land(width, height, Ridge));
            dc.DrawGeometry(Paint("#E3ECF1"), null, Land(width, height, x => height - 62 + 16 * Math.Sin(x / 210 + 2)));
        }
    }

    private static Geometry Land(double width, double height, Func<double, double> top)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(new Point(-30, height + 5), true, true);
            for (var x = -30.0; x <= width + 36; x += 6) path.LineTo(new Point(x, top(x)), false, true);
            path.LineTo(new Point(width + 36, height + 5), false, false);
        }
        return Freeze(shape);
    }

    private static void DrawPine(DrawingContext dc, double x, double bottom, double size)
    {
        dc.DrawRectangle(Paint("#2B2A2E"), null, new Rect(x - size * 0.04, bottom - size * 0.2, size * 0.08, size * 0.2));
        for (var tier = 0; tier < 3; tier++)
        {
            var half = size * (0.32 - tier * 0.075);
            var foot = bottom - size * (0.14 + tier * 0.25);
            var tip = foot - size * 0.42;
            dc.DrawGeometry(Paint("#1D4048"), null, Shape((x - half, foot), (x, tip), (x + half, foot)));
            dc.DrawGeometry(Paint("#DCE8EE"), null, Shape((x, tip), (x + half * 0.62, foot - size * 0.16), (x + half * 0.2, foot - size * 0.2), (x - half * 0.1, foot - size * 0.13), (x - half * 0.42, foot - size * 0.24)));
        }
    }

    // Origin is the middle of the cabin's base.
    private static Drawing DrawCabin(bool lit)
    {
        var cabin = new DrawingGroup();
        using (var dc = cabin.Open())
        {
            dc.DrawRectangle(Paint("#5A4B47"), null, new Rect(11, -62, 10, 24));
            dc.DrawRectangle(Paint("#F7FAFB"), null, new Rect(9.5, -65, 13, 5));
            dc.DrawGeometry(Paint("#A63A2E"), null, Shape((-27, 0), (-27, -30), (0, -52), (27, -30), (27, 0)));
            for (var y = -7; y > -36; y -= 7) dc.DrawRectangle(Paint("#8A2D23"), null, new Rect(-27, y, 54, 1.4));
            dc.DrawGeometry(Paint("#C9D9E2"), null, Shape((-35, -25), (0, -55), (35, -25), (35, -30), (0, -60), (-35, -30)));
            dc.DrawGeometry(Paint("#F7FAFB"), null, Shape((-35, -29), (0, -58), (35, -29), (33, -36), (0, -65), (-33, -36)));
            dc.DrawRectangle(Paint("#3A2522"), null, new Rect(5, -22, 13, 22));
            if (lit)
                dc.DrawEllipse(Freeze(new RadialGradientBrush(Color.FromArgb(150, 255, 199, 90), Color.FromArgb(0, 255, 199, 90))), null, new Point(-10, -17), 24, 22);
            dc.DrawRectangle(Paint("#F7FAFB"), null, new Rect(-18.5, -25.5, 17, 16));
            dc.DrawRectangle(Paint(lit ? "#FFC75A" : "#31505F"), null, new Rect(-17, -24, 14, 13));
            dc.DrawRectangle(Paint("#F7FAFB"), null, new Rect(-10.7, -24, 1.4, 13));
            dc.DrawRectangle(Paint("#F7FAFB"), null, new Rect(-17, -18.2, 14, 1.4));
        }
        return Freeze(cabin);
    }

    private static Geometry Shape(params (double X, double Y)[] points)
    {
        var shape = new StreamGeometry();
        using (var path = shape.Open())
        {
            path.BeginFigure(new Point(points[0].X, points[0].Y), true, true);
            path.PolyLineTo(points.Skip(1).Select(p => new Point(p.X, p.Y)).ToList(), false, true);
        }
        return Freeze(shape);
    }

    private static readonly Brush HazyWhite = Freeze(new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)));
    private static readonly Brush FaintWhite = Freeze(new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)));
    private static Color Hex(string color) => (Color)ColorConverter.ConvertFromString(color);
    private static Brush Paint(string color) => Freeze(new SolidColorBrush(Hex(color)));
    private static T Freeze<T>(T item) where T : Freezable { item.Freeze(); return item; }

    protected override int VisualChildrenCount => _layers.Length;
    protected override Visual GetVisualChild(int index) => _layers[index];
}
