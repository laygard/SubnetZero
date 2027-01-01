using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Walls that explosions open: whole, cracked and open, one or more of every kind on the map.</summary>
internal sealed partial class Tour
{
    private void PlanWalls(Action<string> screenshot)
    {
        // The walls are known as soon as the map is there.
        m_Steps.Enqueue((0.1, () => PlanWalls(screenshot, main.Session!.Client.Map.Original)));
    }

    private void PlanWalls(Action<string> screenshot, GameMap map)
    {
        // Without a graphics card every picture takes long, so only those that are saved are drawn.
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Picture(double seconds, string name)
        {
            Step(seconds, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.25, () => screenshot(name));
            Step(0.25, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        int most = int.Parse(AutoTest.Argument("--walls") ?? "2", System.Globalization.CultureInfo.InvariantCulture);
        int before = int.Parse(AutoTest.Argument("--skip") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        Step(3, () =>
        {
            main.Session!.Hud.Visible = false;
            main.Session.HidesHands = true;
            var camera = new Godot.Camera3D { Fov = 65 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
            if (AutoTest.Argument("--quality") == "high")
            {
                main.Session.SetQuality(2);
            }

            Godot.RenderingServer.RenderLoopEnabled = !saves;
        });
        List<int> chosen = [.. Enumerable.Range(0, map.Breaches.Count).GroupBy(index => (map.Breaches[index].Kind, map.Breaches[index].IsCeiling)).SelectMany(group => group.Skip(before).Take(most))];
        if (AutoTest.Argument("--numbers") is string numbers)
        {
            chosen = [.. numbers.Split(',').Select(number => int.Parse(number, System.Globalization.CultureInfo.InvariantCulture))];
        }

        string? kind = AutoTest.Argument("--kind");
        foreach (int index in chosen.Where(index => kind is null || map.Breaches[index].Kind.ToString().Equals(kind, StringComparison.OrdinalIgnoreCase)))
        {
            Breach breach = map.Breaches[index];
            string name = $"{map.Id.Split(':')[^1]}-{index}-{breach.Kind.ToString().ToLowerInvariant()}{(breach.IsCeiling ? "-ceiling" : "")}";
            // From the side with more room
            float room = Free(1), other = Free(-1);
            float side = other > room ? -1 : 1, meters = Math.Clamp(MathF.Max(room, other) - 0.4f, 1.6f, 3.6f);
            if (AutoTest.Argument("--short") is null)
            {
                Step(1, () => Look(side));
                Picture(0.2, $"{name}-whole");
                Step(1, () => Blow(breach.Health * 0.6f));
                Step(3, () => Look(side));
                Picture(0.2, $"{name}-cracked");
                Step(0.15, () => Blow(breach.Health * 0.6f));
                Picture(0.2, $"{name}-blast");
                Step(4, () => Look(side));
            }
            else
            {
                Step(0.2, () => Blow(breach.Health * 1.2f));
                Step(1.5, () => Look(side));
            }

            Picture(0.2, $"{name}-open");
            if (AutoTest.Argument("--sizes") is not null)
            {
                foreach (BreachStage larger in new[] { BreachStage.Wide, BreachStage.Full }.Where(stage => stage <= breach.Largest))
                {
                    Step(0.2, () => Blow(breach.Health * 0.85f));
                    Step(1.5, () => Look(side));
                    Picture(0.2, $"{name}-{larger.ToString().ToLowerInvariant()}");
                }
            }

            Step(0.5, () => Look(-side));
            Picture(0.2, $"{name}-back");
            if (!breach.IsCeiling && AutoTest.Argument("--close") is not null)
            {
                // The edge and the ground from as close as a player gets
                Step(0.3, () => Close(new System.Numerics.Vector2(-0.4f, -0.2f), new System.Numerics.Vector2(breach.HalfSize.X, 0.1f), 0.9f));
                Picture(0.2, $"{name}-edge");
                Step(0.3, () => Close(new System.Numerics.Vector2(-0.6f, 0.4f), new System.Numerics.Vector2(0, -breach.HalfSize.Y), 1.6f));
                Picture(0.2, $"{name}-ground");
            }

            void Close(System.Numerics.Vector2 eye, System.Numerics.Vector2 aim, float far) => main.GetViewport().GetCamera3D().LookAtFromPosition(
                WorldView.ToGodot(breach.ToMap(eye, side * (breach.HalfDepth + far))), WorldView.ToGodot(breach.ToMap(aim, 0)), Godot.Vector3.Up);

            float Free(float way)
            {
                System.Numerics.Vector3 start = breach.ToMap(default, way * (breach.HalfDepth + 0.05f));
                return map.FirstHit(start, System.Numerics.Vector3.Normalize(breach.ToMap(default, way) - breach.Center), 8)?.Distance ?? 8;
            }

            void Look(float from)
            {
                float far = Math.Clamp(Free(from) - 0.3f, 0.8f, meters);
                Godot.Vector3 middle = WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(0, breach.IsCeiling ? 0 : -0.15f), 0));
                Godot.Vector3 eye = WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(breach.IsCeiling ? 1.4f : far * 0.38f, breach.IsCeiling ? 0.6f : 0.35f), from * (breach.HalfDepth + far)));
                main.GetViewport().GetCamera3D().LookAtFromPosition(eye, middle, Godot.Vector3.Up);
            }

            void Blow(float points) => main.Session!.Host!.Ask(server =>
            {
                server.Explode(breach.ToMap(new System.Numerics.Vector2(0, breach.IsCeiling ? 0 : -0.7f), side * (breach.HalfDepth + 0.35f)), 3, (int)MathF.Ceiling(points), null);
                return true;
            });
        }

        // A wooden crate with room on both sides
        foreach (MapBox crate in map.Boxes.Where(box => box.Boards > 0 && box.Bounds.Max.Y - box.Bounds.Min.Y is > 0.8f and < 1.7f).Where(HasRoom).Take(1))
        {
            Godot.Vector3 middle = WorldView.ToGodot((crate.Bounds.Min + crate.Bounds.Max) / 2), way = new(2.2f, 0.5f, 0.3f);
            Step(1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(middle + way, middle, Godot.Vector3.Up));
            Step(0.3, () => main.Session!.Pierce(middle + way, middle, 1.6f));
            Picture(0.3, "crate-in");
            Step(1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(middle + (way * new Godot.Vector3(-1, 1, -1)), middle, Godot.Vector3.Up));
            Picture(0.3, "crate-out");
        }

        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);

        bool HasRoom(MapBox box)
        {
            System.Numerics.Vector3 middle = (box.Bounds.Min + box.Bounds.Max) / 2;
            float half = ((box.Bounds.Max.X - box.Bounds.Min.X) / 2) + 0.03f;
            return half < 1.2f && map.IsFreeLine(middle + new System.Numerics.Vector3(half, 0.1f, 0), new System.Numerics.Vector3(2, 0.4f, 0.3f)) && map.IsFreeLine(middle - new System.Numerics.Vector3(half, 0.1f, 0), new System.Numerics.Vector3(-2, 0.4f, -0.3f));
        }
    }
}
