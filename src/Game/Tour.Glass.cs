using System;
using System.Collections.Generic;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Windows: whole, with cracks, while they fall and what is left of them.</summary>
internal sealed partial class Tour
{
    private void PlanGlass(Action<string> screenshot) => m_Steps.Enqueue((0.1, () => PlanGlass(screenshot, main.Session!.Client.Map.Original)));

    private void PlanGlass(Action<string> screenshot, GameMap map)
    {
        // Without a graphics card every picture takes long, so only those that are saved are drawn. The shards do not use the time of the shader.
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Picture(double seconds, string name)
        {
            Step(seconds, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.25, () => screenshot(name));
            Step(0.25, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        int most = int.Parse(AutoTest.Argument("--windows") ?? "2", System.Globalization.CultureInfo.InvariantCulture);
        int skip = int.Parse(AutoTest.Argument("--skip") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        Step(3, () =>
        {
            main.Session!.Hud.Visible = false;
            main.Session.HidesHands = true;
            var camera = new Godot.Camera3D { Fov = 60 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
            if (AutoTest.Argument("--quality") == "high")
            {
                main.Session.SetQuality(2);
            }
        });
        if (AutoTest.Argument("--street") is not null)
        {
            PlanStreet();
            return;
        }

        // Low ones with room in front of them, so that the ground below is in the picture, one of every size
        List<int> chosen = [.. Enumerable.Range(0, map.Panes.Count).Where(index => !map.IsOutside(map.Panes[index].Center) && map.Panes[index].Center.Y < 6 && Free(map.Panes[index]) > 2.6f)
            .OrderBy(index => Down(map.Panes[index]))
            .GroupBy(index => ((int)(map.Panes[index].Area * 3), map.Panes[index].IsClear)).SelectMany(group => group.Take(1)).Skip(skip).Take(most)];
        foreach (int index in chosen)
        {
            MapPane pane = map.Panes[index];
            string name = $"glass-{map.Id.Split(':')[^1]}-{index}";
            Step(1, () => Look(1.5f, 0.35f, 0));
            Picture(0.2, $"{name}-1-whole");
            Step(0.2, () => Hit(1, new(0.25f, 0.2f)));
            Picture(0.8, $"{name}-2-crack");
            Step(0.2, () => Hit(1, new(-0.45f, -0.4f)));
            Picture(0.8, $"{name}-3-cracks");
            Step(0.2, () => GlassPanes.FixedAge = 0.3f);
            Step(0.2, () => Look(2.5f, 0.6f, -0.45f));
            Step(0.2, () => Hit(999, new(0.1f, 0)));
            Picture(0.9, $"{name}-4-falls");
            Step(0.3, () => GlassPanes.FixedAge = null);
            Picture(3, $"{name}-5-broken");
            Step(0.2, () => Look(1.1f, 0.3f, 0));
            Picture(0.6, $"{name}-6-frame");
            Step(0.2, () => LookDown());
            Picture(0.6, $"{name}-7-ground");

            void Hit(float points, System.Numerics.Vector2 place) => main.Session!.Host!.Ask(server =>
            {
                server.HurtPane(index, points, place, -pane.Normal);
                return true;
            });

            void Look(float far, float aside, float down)
            {
                far = MathF.Min(far, Free(pane) - 0.2f);
                System.Numerics.Vector3 right = System.Numerics.Vector3.Normalize(pane.Right);
                System.Numerics.Vector3 eye = pane.Center + (pane.Normal * far) + (right * far * aside) + new System.Numerics.Vector3(0, 0.1f, 0);
                main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(eye), WorldView.ToGodot(pane.Center + new System.Numerics.Vector3(0, down, 0)), Godot.Vector3.Up);
            }

            void LookDown()
            {
                System.Numerics.Vector3 ground = pane.Center + (pane.Normal * 0.6f) - new System.Numerics.Vector3(0, Down(pane), 0);
                System.Numerics.Vector3 eye = ground + (pane.Normal * 1.2f) + new System.Numerics.Vector3(0, 0.9f, 0) + (System.Numerics.Vector3.Normalize(pane.Right) * 0.5f);
                main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(eye), WorldView.ToGodot(ground), Godot.Vector3.Up);
            }
        }

        // The windows of a car
        DecorField things = main.Session!.Client.Decor;
        foreach (int index in Enumerable.Range(0, things.Count).Where(index => things[index].Type.Outside is System.Numerics.Vector3 side && CanSee(things[index].Center, DecorInfo.Turn(side, things[index].Yaw))).Take(1))
        {
            DecorPiece window = things[index];
            System.Numerics.Vector3 way = DecorInfo.Turn(window.Type.Outside!.Value, window.Yaw);
            Step(0.3, () => main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(window.Center + (way * 1.9f) + new System.Numerics.Vector3(0.5f, 0.5f, 0.5f)), WorldView.ToGodot(window.Center - new System.Numerics.Vector3(0, 0.4f, 0)), Godot.Vector3.Up));
            Step(0.2, () => GlassPanes.FixedAge = 0.2f);
            Step(0.2, () => main.Session!.Host!.Ask(server => ((ModApi.IScriptWorld)server).BreakDecor(index, -way, null)));
            Picture(0.9, "glass-car-1-falls");
            Step(0.2, () => GlassPanes.FixedAge = null);
            Picture(2.5, "glass-car-2-broken");
        }

        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);

        // The windows beyond the border, as a player sees them
        void PlanStreet()
        {
            List<(System.Numerics.Vector3 Eye, System.Numerics.Vector3 Way, List<int> Seen)> views = [];
            foreach (SpawnPoint spawn in map.Spawns)
            {
                System.Numerics.Vector3 eye = spawn.Position + new System.Numerics.Vector3(0, 1.6f, 0);
                List<int> seen = [.. Enumerable.Range(0, map.Panes.Count).Where(index => map.IsOutside(map.Panes[index].Center) && (map.Panes[index].Center - eye).Length() < 35 && map.SeesOutside(eye, map.Panes[index], map.Panes[index].Center))];
                for (int turn = 0; turn < 12; turn++)
                {
                    (float sin, float cos) = MathF.SinCos(turn * MathF.Tau / 12);
                    var way = new System.Numerics.Vector3(sin, 0.12f, cos);
                    views.Add((eye, way, [.. seen.Where(index => System.Numerics.Vector3.Dot(System.Numerics.Vector3.Normalize(map.Panes[index].Center - eye), System.Numerics.Vector3.Normalize(way)) > 0.85f)]));
                }
            }

            (System.Numerics.Vector3 place, System.Numerics.Vector3 view, List<int> windows) = views.MaxBy(entry => entry.Seen.Sum(index => 1 / (map.Panes[index].Center - entry.Eye).Length()));
            string name = $"glass-{map.Id.Split(':')[^1]}-street";
            Godot.GD.Print($"GLASS {map.Id}: {windows.Count} windows from {place}");
            Step(1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(place), WorldView.ToGodot(place + view), Godot.Vector3.Up));
            Picture(0.5, $"{name}-1-whole");
            Step(0.2, () => GlassPanes.FixedAge = 0.35f);
            Step(0.2, () => main.Session!.Host!.Ask(server =>
            {
                foreach (int index in windows.Where(index => index % 4 != 0))
                {
                    server.HurtPane(index, index % 4 == 1 ? map.Panes[index].Health * 0.5f : 999, new(0.2f, 0.1f), System.Numerics.Vector3.Normalize(map.Panes[index].Center - place));
                }

                return true;
            }));
            Picture(1.5, $"{name}-2-falls");
            Step(0.3, () => GlassPanes.FixedAge = null);
            Picture(4, $"{name}-3-broken");
            Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);
        }

        // From the camera to the window, with nothing else in between
        bool CanSee(System.Numerics.Vector3 window, System.Numerics.Vector3 way) => map.IsFreeLine(window + (way * 0.3f), (way * 1.7f) + new System.Numerics.Vector3(0.5f, 0.5f, 0.5f));
        float Free(MapPane pane) => map.FirstHit(pane.Center + (pane.Normal * 0.4f), pane.Normal, 8)?.Distance + 0.4f ?? 8;
        float Down(MapPane pane) => map.FirstHit(pane.Center + (pane.Normal * 0.6f), -System.Numerics.Vector3.UnitY, 9)?.Distance ?? 9;
    }
}
