using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Grenades next to windows, breakable walls and furniture. Prints how long the pictures take after each of them.</summary>
internal sealed partial class Tour
{
    private void PlanBlast(Action<string> screenshot) => m_Steps.Enqueue((0.1, () => PlanBlast(main.Session!.Client.Map.Original)));

    private void PlanBlast(GameMap map)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        int most = int.Parse(AutoTest.Argument("--places") ?? "4", System.Globalization.CultureInfo.InvariantCulture);
        List<double> pictures = [];
        long last = 0;
        TimeSpan cleaning = default;
        double serverTime = 0;
        void Note()
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            pictures.Add(System.Diagnostics.Stopwatch.GetElapsedTime(last, now).TotalMilliseconds);
            last = now;
        }

        Step(3, () =>
        {
            var camera = new Godot.Camera3D { Fov = 75 };
            main.Session!.AddChild(camera);
            camera.MakeCurrent();
            if (AutoTest.Argument("--quality") == "high")
            {
                main.Session.SetQuality(2);
            }
        });
        DecorField things = main.Session!.Client.Decor;
        List<(string Name, System.Numerics.Vector3 Place, System.Numerics.Vector3 Way)> places =
        [
            .. Spread([.. map.Panes.Where(pane => !map.IsOutside(pane.Center))]).Select(pane => ("window", pane.Center + (pane.Normal * 1.2f), pane.Normal)),
            .. Spread([.. map.Breaches.Where(breach => !breach.IsCeiling)]).Select(breach => ("wall", breach.ToMap(new(0, -0.4f), breach.HalfDepth + 0.5f), System.Numerics.Vector3.Normalize(breach.ToMap(default, 1) - breach.Center))),
            .. Spread([.. Enumerable.Range(0, things.Count).Select(index => things[index]).DistinctBy(piece => piece.Type.Id)]).Select(piece => (piece.Type.Id, piece.Center + new System.Numerics.Vector3(0.5f, 0.3f, 0.5f), System.Numerics.Vector3.UnitX)),
            .. map.Things.GroupBy(thing => thing.Kind).SelectMany(kind => Spread([.. kind])).Select(thing => (thing.Kind.ToString(), new System.Numerics.Vector3(thing.Bounds.Max.X + 0.5f, (thing.Bounds.Min.Y + thing.Bounds.Max.Y) / 2, (thing.Bounds.Min.Z + thing.Bounds.Max.Z) / 2), System.Numerics.Vector3.UnitX)),
        ];
        if (AutoTest.Argument("--at") is string at)
        {
            float[] numbers = [.. at.Split(',').Select(number => float.Parse(number, System.Globalization.CultureInfo.InvariantCulture))];
            places = [("place", new(numbers[0], numbers[1], numbers[2]), new(numbers[3], 0, numbers[4]))];
        }

        foreach ((string name, System.Numerics.Vector3 place, System.Numerics.Vector3 way) in places)
        {
            Step(1.5, () => main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(place + (way * 5) + new System.Numerics.Vector3(0.1f, 1.2f, 0.1f)), WorldView.ToGodot(place), Godot.Vector3.Up));
            Step(1.5, () =>
            {
                pictures.Clear();
                last = System.Diagnostics.Stopwatch.GetTimestamp();
                main.GetTree().ProcessFrame += Note;
            });
            Step(0.6, () =>
            {
                List<double> before = [.. pictures.Order()];
                Godot.GD.Print($"BLAST {name} at {place}: usual {before[before.Count / 2]:0.0} ms, longest before {before[^1]:0.0} ms");
                pictures.Clear();
                cleaning = GC.GetTotalPauseDuration();
                // Asking waits for an answer. In a real game no picture waits for the server.
                ServerHost host = main.Session!.Host!;
                System.Threading.Tasks.Task.Run(() => host.Ask(server =>
                {
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    server.Explode(place, 8.5f, 98, null);
                    serverTime = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    return true;
                }));
            });
            Step(1.5, () =>
            {
                main.GetTree().ProcessFrame -= Note;
                double sum = 0;
                string slow = string.Join(", ", pictures.Select(time => (At: sum += time, Time: time)).OrderByDescending(entry => entry.Time).Take(4).Select(entry => $"{entry.Time:0} ms after {entry.At / 1000:0.00} s"));
                Godot.GD.Print($"BLAST {name}: {slow}, {(GC.GetTotalPauseDuration() - cleaning).TotalMilliseconds:0} ms of it for memory, server busy for {serverTime:0} ms");
            });
        }

        IEnumerable<T> Spread<T>(List<T> all) => Enumerable.Range(0, Math.Min(most, all.Count)).Select(index => all[index * all.Count / Math.Min(most, all.Count)]);
    }
}
