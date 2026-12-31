using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Loose things in a row: with holes, badly damaged, while they break and what is left. Then a grenade in the middle of a group.</summary>
internal sealed partial class Tour
{
    // --things barrel,crate shows others, --yaw 200 turns them, --blast yes only the grenade, --at x,y,z,x,y,z a grenade on any map and the camera.
    private static readonly Vector3 Pit = new(-1, 0, 6);

    private void PlanDamage(Action<string> screenshot)
    {
        const float gap = 1.15f;
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        string[] all = [.. (AutoTest.Argument("--things") ?? "barrel,crate,jar_large,chair,carton,plant,chair_painted,waste_bin,flower_pot,cement_bag").Split(',')];
        Step(0.1, () =>
        {
            main.Session!.Hud.Visible = false;
            main.Session.HidesHands = true;
            var camera = new Godot.Camera3D { Fov = 50 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
        });

        if (AutoTest.Argument("--at") is string at)
        {
            float[] values = [.. at.Split(',').Select(value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture))];
            (Vector3 place, Vector3 eye) = (new(values[0], values[1], values[2]), new(values[3], values[4], values[5]));
            Step(0.5, () => Look(eye, place));
            Step(1.5, () => screenshot("damage-map-1-before"));
            Step(0.3, () => Ask(server =>
            {
                server.Explode(place, 8.5f, 98, null);
                return true;
            }));
            Step(0.4, () => screenshot("damage-map-2-flies"));
            Step(6, () => screenshot("damage-map-3-after"));
            return;
        }

        int number = 0;
        float yaw = float.Parse(AutoTest.Argument("--yaw") ?? "20", System.Globalization.CultureInfo.InvariantCulture);
        bool blast = AutoTest.Argument("--blast") is not null;
        foreach (string[] row in blast ? [] : all.Chunk(5))
        {
            string name = $"damage-{++number}";
            float z = 5 - (number * 1.6f);
            List<int> ids = [];
            Vector3 PlaceOf(int column) => new((column - ((row.Length - 1) / 2f)) * gap, 0, z);
            Step(0.3, () =>
            {
                ids = Ask(server => row.Select((type, column) => server.AddDecor($"base:{type}", PlaceOf(column), yaw) ?? -1).ToList());
                Look(new Vector3(0.3f, 1.25f, z + 3.6f), new Vector3(0, 0.4f, z));
            });
            Step(1, () => screenshot($"{name}-0-new"));
            Step(0.3, () => Shoot(3, 0.35f));
            Step(1.2, () => screenshot($"{name}-1-holes"));
            Step(0.3, () => Shoot(4, 0.78f));
            Step(1.2, () => screenshot($"{name}-2-worn"));
            Step(0.3, () => Look(new Vector3(-gap * 1.2f, 1.05f, z + 2.1f), new Vector3(-gap * 1.2f, 0.45f, z)));
            Step(1, () => screenshot($"{name}-3-near"));
            Step(0.3, () => Look(new Vector3(gap * 1.2f, 1.05f, z + 2.1f), new Vector3(gap * 1.2f, 0.45f, z)));
            Step(1, () => screenshot($"{name}-4-near"));
            Step(0.3, () => Look(new Vector3(0.3f, 1.25f, z + 3.6f), new Vector3(0, 0.4f, z)));
            Step(0.8, () => Ask(server =>
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    server.HitDecor(ids[i], 300, PlaceOf(i) + new Vector3(0, server.DecorPieces[ids[i]].Type.Extent.Y * 0.6f, 0.2f), -Vector3.UnitZ);
                }

                return true;
            }));
            Step(0.4, () => screenshot($"{name}-5-breaks"));
            Step(3.5, () => screenshot($"{name}-6-parts"));
            Step(0.3, () => Look(new Vector3(gap * 1.4f, 1.6f, z + 2.6f), new Vector3(gap * 1.2f, 0.1f, z - 0.4f)));
            Step(1, () => screenshot($"{name}-7-parts"));
            Step(0.2, () => Ask(server =>
            {
                // Not broken, or metal would fall to pieces here and only here.
                ids.ForEach(id => server.RemoveDecor(id));
                return true;
            }));

            // Up to this share of what the thing can take
            void Shoot(int count, float share) => Ask(server =>
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    DecorInfo type = server.DecorPieces[ids[i]].Type;
                    float points = MathF.Max(0.1f, type.Health * (share - server.DecorPieces[ids[i]].Damage) / count);
                    // No bullet is so weak that a bottle survives it.
                    points = type.Kind == DecorMaterial.Glass && type.Extent.X < 0.2f ? type.Health : points;
                    for (int shot = 0; shot < count; shot++)
                    {
                        Vector3 aim = PlaceOf(i) + new Vector3((((shot * 7) + i) % 5 * 0.2f * type.Extent.X) - (0.4f * type.Extent.X), type.Extent.Y * (0.25f + (0.13f * (((shot * 3) + i + count) % 5))), 0.2f) * new Vector3(0.7f, 1, 1);
                        server.HitDecor(ids[i], points, aim, Vector3.Normalize(new Vector3(0.12f * (shot - 1), -0.1f, -1)), pushes: false);
                    }
                }

                return true;
            });
        }

        if (!blast)
        {
            return;
        }

        Step(0.3, () =>
        {
            Ask(server =>
            {
                string[] types = ["barrel", "crate_small", "chair", "jar_small", "carton", "stool", "bucket", "table_small", "cone", "chair_painted", "locker", "waste_bin", "flower_pot", "pallet"];
                for (int i = 0; i < types.Length; i++)
                {
                    float turn = i * MathF.Tau / 7;
                    server.AddDecor($"base:{types[i]}", new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn)) * (i < 7 ? 1.5f : 2.7f) + Pit, i * 40);
                }

                return true;
            });
            Look(Pit + new Vector3(1.5f, 2.6f, 6.4f), Pit + new Vector3(0, 0.3f, 0));
        });
        Step(1.5, () => screenshot("damage-blast-1-before"));
        Step(0.3, () => Ask(server =>
        {
            server.Explode(Pit + new Vector3(0, 0.15f, 0), 8.5f, 98, null);
            return true;
        }));
        Step(0.35, () => screenshot("damage-blast-2-flies"));
        Step(0.5, () => screenshot("damage-blast-3-flies"));
        Step(8, () => screenshot("damage-blast-4-after"));
        Step(0.3, () => Look(Pit + new Vector3(1.4f, 1.5f, 3.8f), Pit + new Vector3(-0.8f, 0.2f, -1)));
        Step(1, () => screenshot("damage-blast-5-near"));

        T Ask<T>(Func<Net.GameServer, T> question) => main.Session!.Host!.Ask(question);
        void Look(Vector3 from, Vector3 to) => main.GetViewport().GetCamera3D().LookAtFromPosition(WorldView.ToGodot(from), WorldView.ToGodot(to), Godot.Vector3.Up);
    }
}
