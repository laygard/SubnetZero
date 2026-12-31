using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Measures what every graphics setting costs. "--map base:freibad" chooses the place, "--views 2" how many views of it or "--views fence,road" which ones, "--parts"
/// also takes each setting by itself, "--only high" measures only that level, and "--lamp-shadows 0" goes without the shadows of lamps in rooms.
/// "--weather 0,1,2,0" measures everything dry, in the rain, in a storm and dry once more,
/// "--rain-parts" the rain without each of its parts. Only useful with a real graphics card.
/// </summary>
internal sealed partial class Tour
{
    private const double SettleSeconds = 0.8;
    private const double MeasureSeconds = 0.8;
    private const double WeatherMeasureSeconds = 4;

    private void PlanSpeed(Action<string> screenshot)
    {
        string map = (AutoTest.Argument("--map") ?? "base:arena").Split(':')[^1];
        string wanted = AutoTest.Argument("--views") ?? "3";
        IEnumerable<(string Name, double? Clock, Godot.Vector3 From, Godot.Vector3 To)> all = MapViews[map].Select(view => (view.Name, (double?)null, view.From, view.To));
        (string Name, double? Clock, Godot.Vector3 From, Godot.Vector3 To)[] views = int.TryParse(wanted, CultureInfo.InvariantCulture, out int most) ? [.. all.Take(most)]
            : [.. all.Concat(WaterViews.GetValueOrDefault(map, []).Select(view => (view.Name, (double?)view.Clock, view.From, view.To))).Where(view => wanted.Split(',').Contains(view.Name))];
        Weather[] weathers = [.. (AutoTest.Argument("--weather") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(number => (Weather)int.Parse(number, CultureInfo.InvariantCulture))];
        // Between two flashes of lightning it is as bright as in the rain, a storm takes longer to be measured.
        double measured = weathers.Length > 0 ? WeatherMeasureSeconds : MeasureSeconds;
        List<(string Name, GraphicsChoice Graphics)> choices = SpeedChoices(AutoTest.Switch("--parts"));
        if (AutoTest.Argument("--only") is string only)
        {
            choices = [.. choices.Where(choice => only.Split(',').Contains(choice.Name))];
        }

        List<double> times = [];
        List<double> cardTimes = [];
        // What is drawn only for shadows, in millions of triangles
        List<double> shadows = [];
        long last = 0;
        Godot.Rid viewport = default;
        void Note()
        {
            long now = Stopwatch.GetTimestamp();
            times.Add(Stopwatch.GetElapsedTime(last, now).TotalMilliseconds);
            cardTimes.Add(Godot.RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
            shadows.Add(main.GetViewport().GetRenderInfo(Godot.Viewport.RenderInfoType.Shadow, Godot.Viewport.RenderInfo.PrimitivesInFrame) / 1e6);
            last = now;
        }

        m_Steps.Enqueue((3, () =>
        {
            main.Session!.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 65 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
            viewport = main.GetViewport().GetViewportRid();
            Godot.RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            Godot.GD.Print($"SPEED {map}, {main.GetViewport().GetVisibleRect().Size} on {Godot.DisplayServer.WindowGetSize()}, {Godot.RenderingServer.GetVideoAdapterName()}");
        }));
        void Measure(string title)
        {
            foreach ((string name, GraphicsChoice graphics) in choices)
            {
                List<string> results = [];
                foreach ((string view, double? clock, Godot.Vector3 from, Godot.Vector3 to) in views)
                {
                    m_Steps.Enqueue((SettleSeconds, () =>
                    {
                        m_WaterClock = clock;
                        main.Session!.SetGraphics(graphics);
                        main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up);
                    }));
                    m_Steps.Enqueue((measured, () =>
                    {
                        times.Clear();
                        cardTimes.Clear();
                        shadows.Clear();
                        last = Stopwatch.GetTimestamp();
                        main.GetTree().ProcessFrame += Note;
                    }));
                    m_Steps.Enqueue((0.2, () =>
                    {
                        main.GetTree().ProcessFrame -= Note;
                        results.Add(times.Count == 0 ? $"{view}: nothing" : string.Create(CultureInfo.InvariantCulture, $"{view}: {1000 / times.Average():0} fps, card {cardTimes.Average():0.00} ms, slowest {times.Max():0.0} ms, shadows {shadows.Average():0.00} to {shadows.Max():0.00} M triangles"));
                        screenshot($"{title}{name}-{view}");
                    }));
                }

                m_Steps.Enqueue((0, () => Godot.GD.Print($"SPEED {title}{name} | {string.Join(" | ", results)}")));
            }
        }

        if (weathers.Length == 0)
        {
            Measure("");
        }

        for (int i = 0; i < weathers.Length; i++)
        {
            Weather weather = weathers[i];
            m_Steps.Enqueue((3, () => ChooseWeather(weather)));
            Measure($"{i + 1}-{weather.ToString().ToLowerInvariant()}-");
        }

        // Which part of the rain costs how much, always compared with "with-all"
        foreach (string part in AutoTest.Switch("--rain-parts") ? (string[])["all", "drops", "sky", "shadows", "ground", "water", "all"] : [])
        {
            m_Steps.Enqueue((1, () => ChooseWeather(Weather.Dry)));
            m_Steps.Enqueue((3, () =>
            {
                Rain.Left = part == "all" ? [] : [part];
                ChooseWeather(Weather.Rain);
            }));
            Measure(part == "all" ? "rain-with-all-" : $"rain-without-{part}-");
        }

        m_Steps.Enqueue((0, () => Rain.Left = []));
    }

    private void ChooseWeather(Weather weather) => main.Session!.Host!.Ask(server =>
    {
        server.ChangeSettings(server.Settings with { Weather = WeatherChoice.Dry + (int)weather });
        server.ApplySettings();
        return true;
    });

    private static List<(string Name, GraphicsChoice Graphics)> SpeedChoices(bool parts)
    {
        string[] qualities = ["low", "medium", "high", "ultra"];
        // Without FSR as well, everything else is compared with that.
        GraphicsChoice plain = new GraphicsChoice(2).With(GraphicsParts.Upscaling, 0);
        List<(string, GraphicsChoice)> choices = [.. qualities.Select((name, quality) => (name, new GraphicsChoice(quality))), ("high-plain", plain)];
        foreach (int upscaling in (int[])[1, 2])
        {
            for (int scale = upscaling == 1 ? 3 : 4; scale >= 0; scale--)
            {
                choices.Add(($"high-fsr{upscaling}-{GraphicsParts.ScaleOf(scale) * 100:0}", new GraphicsChoice(2).With(GraphicsParts.Upscaling, upscaling).With(GraphicsParts.Scale, scale)));
            }
        }

        // As many players have it
        GraphicsChoice usual = new GraphicsChoice(3).With(GraphicsParts.Upscaling, 2).With(GraphicsParts.Scale, 2);
        choices.Add(("ultra-fsr2-67", usual));
        // The blur only costs something while it is seen, or with "--lens-always".
        foreach (GraphicsPart part in (GraphicsPart[])[GraphicsParts.SoftLamps, GraphicsParts.AimBlur, GraphicsParts.MotionBlur])
        {
            choices.AddRange(Enumerable.Range(0, part.Presets[3]).Select(level => ($"ultra-fsr2-67-{part.Id}-{level}", usual.With(part, level))));
        }

        choices.Add(("ultra-fsr2-67-before", usual.With(GraphicsParts.SoftLamps, 0).With(GraphicsParts.AimBlur, 0).With(GraphicsParts.MotionBlur, 0)));

        // What the wires of fences need below FSR 2
        choices.AddRange(((int[])[1, 2]).Select(wires => ($"high-fsr2-100-wires-{wires}", new GraphicsChoice(2).With(GraphicsParts.Wires, wires))));

        if (parts)
        {
            // Every other level by itself, compared with high quality.
            choices.AddRange(GraphicsParts.All.Where(part => !part.IsFree && part != GraphicsParts.Textures)
                .SelectMany(part => Enumerable.Range(0, part.Names.Length).Where(level => level != part.Presets[2]).Select(level => ($"high-plain-{part.Id}-{level}", plain.With(part, level)))));
        }

        return choices;
    }
}
