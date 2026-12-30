using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Measures what every graphics setting costs. "--map base:freibad" chooses the place, "--views 2" how many views of it, "--parts"
/// also takes each setting by itself. Only useful with a real graphics card.
/// </summary>
internal sealed partial class Tour
{
    private const double SettleSeconds = 0.8;
    private const double MeasureSeconds = 0.8;

    private void PlanSpeed(Action<string> screenshot)
    {
        string map = (AutoTest.Argument("--map") ?? "base:arena").Split(':')[^1];
        int most = int.Parse(AutoTest.Argument("--views") ?? "3", CultureInfo.InvariantCulture);
        (string Name, Godot.Vector3 From, Godot.Vector3 To)[] views = [.. MapViews[map].Take(most)];
        List<(string Name, GraphicsChoice Graphics)> choices = SpeedChoices(AutoTest.Switch("--parts"));
        List<double> times = [];
        List<double> cardTimes = [];
        long last = 0;
        Godot.Rid viewport = default;
        void Note()
        {
            long now = Stopwatch.GetTimestamp();
            times.Add(Stopwatch.GetElapsedTime(last, now).TotalMilliseconds);
            cardTimes.Add(Godot.RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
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
        foreach ((string name, GraphicsChoice graphics) in choices)
        {
            List<string> results = [];
            foreach ((string view, Godot.Vector3 from, Godot.Vector3 to) in views)
            {
                m_Steps.Enqueue((SettleSeconds, () =>
                {
                    main.Session!.SetGraphics(graphics);
                    main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up);
                }));
                m_Steps.Enqueue((MeasureSeconds, () =>
                {
                    times.Clear();
                    cardTimes.Clear();
                    last = Stopwatch.GetTimestamp();
                    main.GetTree().ProcessFrame += Note;
                }));
                m_Steps.Enqueue((0.2, () =>
                {
                    main.GetTree().ProcessFrame -= Note;
                    results.Add(times.Count == 0 ? $"{view}: nothing" : string.Create(CultureInfo.InvariantCulture, $"{view}: {1000 / times.Average():0} fps, card {cardTimes.Average():0.00} ms, slowest {times.Max():0.0} ms"));
                    screenshot($"{name}-{view}");
                }));
            }

            m_Steps.Enqueue((0, () => Godot.GD.Print($"SPEED {name} | {string.Join(" | ", results)}")));
        }
    }

    private static List<(string Name, GraphicsChoice Graphics)> SpeedChoices(bool parts)
    {
        string[] qualities = ["low", "medium", "high", "ultra"];
        List<(string, GraphicsChoice)> choices = [.. qualities.Select((name, quality) => (name, new GraphicsChoice(quality)))];
        foreach (int upscaling in (int[])[1, 2])
        {
            for (int scale = upscaling == 1 ? 3 : 4; scale >= 0; scale--)
            {
                choices.Add(($"high-fsr{upscaling}-{GraphicsParts.ScaleOf(scale) * 100:0}", new GraphicsChoice(2).With(GraphicsParts.Upscaling, upscaling).With(GraphicsParts.Scale, scale)));
            }
        }

        if (parts)
        {
            // Every other level by itself, compared with high quality.
            choices.AddRange(GraphicsParts.All.Where(part => !part.IsFree && part != GraphicsParts.Textures)
                .SelectMany(part => Enumerable.Range(0, part.Names.Length).Where(level => level != part.Presets[2]).Select(level => ($"high-{part.Id}-{level}", new GraphicsChoice(2).With(part, level)))));
        }

        return choices;
    }
}
