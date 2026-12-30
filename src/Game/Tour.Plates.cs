using System;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Number plates: every vehicle of a map from the front and from behind. "--views 0,3" takes only these, "--far 6" stands further away, "--holes 1" shoots at them.</summary>
internal sealed partial class Tour
{
    private void PlanPlates(Action<string> screenshot) => m_Steps.Enqueue((0.1, () => PlanPlates(screenshot, main.Session!.Client.Map.Original)));

    private void PlanPlates(Action<string> screenshot, GameMap map)
    {
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        Godot.RenderingServer.RenderLoopEnabled = !saves;
        float far = float.Parse(AutoTest.Argument("--far") ?? "1.5", System.Globalization.CultureInfo.InvariantCulture);
        m_Steps.Enqueue((3, () =>
        {
            main.Session!.Hud.Visible = false;
            main.Session.HidesHands = true;
            var camera = new Godot.Camera3D { Fov = 50 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
        }));
        (DecorInfo? Type, Vector3 Position, float Yaw)[] vehicles = [.. map.Fixtures.Select(fixture => ((DecorInfo?)fixture.Type, fixture.Position, fixture.Yaw)),
            .. map.Scenery.Select(thing => (main.Session!.Client.Content.Decor.FirstOrDefault(type => type.Id == thing.Type), thing.Position, thing.Yaw))];
        foreach (int index in AutoTest.Argument("--views")?.Split(',').Select(int.Parse) ?? Enumerable.Range(0, vehicles.Length))
        {
            (DecorInfo? type, Vector3 position, float yaw) = vehicles[index];
            foreach (PlateInfo plate in type?.Plates ?? [])
            {
                Vector3 place = position + DecorInfo.Turn(new Vector3(plate.Position[0], plate.Position[1], plate.Position[2]), yaw);
                Vector3 eye = place + DecorInfo.Turn(new Vector3(far * 0.35f, far * 0.3f, plate.Rear ? far : -far), yaw);
                m_Steps.Enqueue((0.4, () =>
                {
                    main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(eye), WorldView.ToGodot(place), Godot.Vector3.Up);
                    Godot.RenderingServer.RenderLoopEnabled = true;
                }));
                m_Steps.Enqueue((0.2, () => screenshot($"plate-{map.Id.Split(':')[^1]}-{index:00}-{type!.Id.Split(':')[^1]}-{(plate.Rear ? "rear" : "front")}")));
                if (AutoTest.Argument("--holes") is not null)
                {
                    m_Steps.Enqueue((0.3, () =>
                    {
                        foreach (float side in new[] { -0.17f, 0.02f, 0.15f })
                        {
                            main.Session!.Pierce(WorldView.ToGodot(eye), WorldView.ToGodot(place + DecorInfo.Turn(new Vector3(side, side * 0.15f, 0), yaw)), 0.3f);
                        }
                    }));
                    m_Steps.Enqueue((1.5, () => screenshot($"plate-{map.Id.Split(':')[^1]}-{index:00}-holes-{(plate.Rear ? "rear" : "front")}")));
                }

                m_Steps.Enqueue((0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves));
            }
        }

        m_Steps.Enqueue((0.1, () => Godot.RenderingServer.RenderLoopEnabled = true));
    }
}
