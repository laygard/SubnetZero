using System;
using System.Linq;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>What lies around after a fight, first with the standard settings and then with everything switched off.</summary>
internal sealed partial class Tour
{
    // --blood yes shows stains and cases, --short leaves out the second wall and the menu.
    private void PlanLeftovers(Action<string> screenshot) => m_Steps.Enqueue((0.1, () => PlanLeftovers(screenshot, main.Session!.Client.Map.Original)));

    private void PlanLeftovers(Action<string> screenshot, GameMap map)
    {
        // Without a graphics card every picture takes long, so only those that are saved are drawn.
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Picture(double seconds, string name)
        {
            Step(seconds, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.25, () => screenshot(name));
            Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        int[] walls = [.. Enumerable.Range(0, map.Breaches.Count).Where(index => !map.Breaches[index].IsCeiling && map.Breaches[index].Kind is BreachKind.Brick or BreachKind.Concrete).Take(2)];
        // -1 where all windows are beyond the border
        int pane = Enumerable.Range(0, map.Panes.Count).Where(index => IsLow(map.Panes[index]) && !map.IsOutside(map.Panes[index].Center) && Room(map.Panes[index].Center + (map.Panes[index].Normal * 0.4f), map.Panes[index].Normal) > 2.6f)
            .OrderBy(index => Room(map.Panes[index].Center + (map.Panes[index].Normal * 0.6f), -System.Numerics.Vector3.UnitY)).FirstOrDefault(-1);
        Step(1, () =>
        {
            main.Session!.Hud.Visible = false;
            main.Session.HidesHands = true;
            var camera = new Godot.Camera3D { Fov = 65 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
        });

        if (AutoTest.Argument("--blood") is not null)
        {
            // Beside the wall that breaks in the other pictures
            Breach whole = map.Breaches[walls[0]];
            Godot.Vector3 way = WorldView.ToGodot(whole.ToMap(default, -Side(whole)) - whole.Center).Normalized();
            Godot.Vector3 place = WorldView.ToGodot(whole.ToMap(new System.Numerics.Vector2(0, 1.2f - whole.HalfSize.Y), Side(whole) * (whole.HalfDepth + 0.5f)));
            Step(1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(place - (way * 1.7f) + (way.Cross(Godot.Vector3.Up) * 0.6f) + (Godot.Vector3.Up * 0.3f), place - (Godot.Vector3.Up * 0.9f), Godot.Vector3.Up));
            Step(0.2, () => main.Session!.Bleed(place, way));
            Picture(9, "8-blood-and-cases-stay");
            Step(0.1, () =>
            {
                main.Settings.Tidy();
                main.Session!.ApplySettings();
            });
            Picture(9, "9-blood-and-cases-gone");
            Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);
            return;
        }

        Step(0.5, () => Look(walls[0]));
        Step(0.5, () => Blow(walls[0]));
        Step(0.2, () => Shoot(walls[0]));
        if (pane >= 0)
        {
            Step(0.2, BreakGlass);
        }

        // Longer than anything needs to vanish
        Picture(12, "1-wall-stays");
        if (pane >= 0)
        {
            Step(0.3, LookAtGlass);
            Picture(0.2, "2-glass-stays");
        }

        Step(0.1, () =>
        {
            main.Settings.Tidy();
            main.Session!.ApplySettings();
        });
        Step(10, () => { });
        if (pane >= 0)
        {
            Picture(0.1, "3-glass-gone");
        }

        if (isShort)
        {
            Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);
            return;
        }

        Step(0.3, () => Look(walls[0]));
        Picture(0.2, "4-wall-gone");
        Step(0.3, () => Look(walls[^1]));
        Step(0.5, () => Blow(walls[^1]));
        Step(0.2, () => Shoot(walls[^1]));
        Picture(2.5, "5-other-wall-fresh");
        Picture(10, "6-other-wall-gone");
        Step(0.3, () => LookAtFloor(walls[^1]));
        Picture(0.2, "6-other-wall-floor");
        Step(0.3, main.ShowEffectOptions);
        Picture(0.5, "7-options");
        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);

        // On the ground and not on a roof
        bool IsLow(MapPane window) => window.Center.Y - Room(window.Center + (window.Normal * 0.6f), -System.Numerics.Vector3.UnitY) < 0.6f;

        float Room(System.Numerics.Vector3 from, System.Numerics.Vector3 way) => map.FirstHit(from, way, 8)?.Distance ?? 8;

        float Side(Breach breach) => Free(breach, -1) > Free(breach, 1) ? -1 : 1;

        float Free(Breach breach, float way) => Room(breach.ToMap(default, way * (breach.HalfDepth + 0.05f)), System.Numerics.Vector3.Normalize(breach.ToMap(default, way) - breach.Center));

        System.Numerics.Vector3 EyeOf(Breach breach)
        {
            float far = Math.Clamp(Free(breach, Side(breach)) - 0.4f, 1.6f, 3.8f);
            return breach.ToMap(new System.Numerics.Vector2(far * 0.3f, 0.5f), Side(breach) * (breach.HalfDepth + far));
        }

        void Look(int index) => main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(EyeOf(map.Breaches[index])), WorldView.ToGodot(map.Breaches[index].ToMap(new System.Numerics.Vector2(0, -0.6f), 0)), Godot.Vector3.Up);

        void LookAtFloor(int index)
        {
            Breach breach = map.Breaches[index];
            main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(0.5f, 0.3f), Side(breach) * (breach.HalfDepth + 1.5f))), WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(0, -breach.HalfSize.Y), 0)), Godot.Vector3.Up);
        }

        void Blow(int index) => main.Session!.Host!.Ask(server =>
        {
            Breach breach = map.Breaches[index];
            server.Explode(breach.ToMap(new System.Numerics.Vector2(0, -0.7f), Side(breach) * (breach.HalfDepth + 0.35f)), 3, (int)MathF.Ceiling(breach.Health * 1.2f), null);
            return true;
        });

        void Shoot(int index)
        {
            Breach breach = map.Breaches[index];
            main.Session!.Demolish(WorldView.ToGodot(EyeOf(breach)), WorldView.ToGodot(breach.ToMap(new System.Numerics.Vector2(-breach.HalfSize.X - 0.7f, 0), Side(breach) * breach.HalfDepth)));
        }

        void BreakGlass() => main.Session!.Host!.Ask(server =>
        {
            server.HurtPane(pane, 999, new(0.1f, 0), -map.Panes[pane].Normal);
            return true;
        });

        void LookAtGlass()
        {
            MapPane window = map.Panes[pane];
            System.Numerics.Vector3 ground = window.Center + (window.Normal * 0.6f);
            ground.Y -= Room(ground, -System.Numerics.Vector3.UnitY);
            System.Numerics.Vector3 eye = ground + (window.Normal * 1.4f) + new System.Numerics.Vector3(0, 1.1f, 0) + (System.Numerics.Vector3.Normalize(window.Right) * 0.5f);
            main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(eye), WorldView.ToGodot(ground), Godot.Vector3.Up);
        }
    }
}
