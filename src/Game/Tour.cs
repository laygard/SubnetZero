using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using SubnetZero.Core;
using SubnetZero.Net;
using Vector3 = System.Numerics.Vector3;

namespace SubnetZero.Game;

/// <summary>Hosts a match in the arena, fills it with simulated players and shows weapons and menus one after the other.</summary>
internal sealed class Tour(Main main)
{
    private const int Extras = 9;

    private readonly List<Extra> m_Extras = [];
    private readonly Queue<(double Seconds, Action Action)> m_Steps = new();
    private InputButtons m_Buttons;
    private byte m_Slot = 1;
    private double m_Wait = 1;
    private bool m_AimAtOthers;

    /// <summary>Returns true when everything has been shown.</summary>
    public bool Update(double delta, Action<string> screenshot)
    {
        if (main.Session is null)
        {
            if ((m_Wait -= delta) <= 0)
            {
                main.StartHosting();
                Plan(screenshot);
            }

            return false;
        }

        GameSession session = main.Session;
        session.InputOverride ??= Drive;
        if (session.Client.Status != ClientStatus.Connected)
        {
            return false;
        }

        if (m_Extras.Count == 0)
        {
            m_Extras.AddRange(Enumerable.Range(1, Extras).Select(i => new Extra(new IPEndPoint(IPAddress.Loopback, session.Host!.Port), i)));
        }

        foreach (Extra extra in m_Extras)
        {
            extra.Update(delta);
        }

        if ((m_Wait -= delta) > 0)
        {
            return false;
        }

        if (!m_Steps.TryDequeue(out var step))
        {
            m_Extras.ForEach(extra => extra.Dispose());
            return true;
        }

        step.Action();
        m_Wait = step.Seconds;
        return false;
    }

    private void Plan(Action<string> screenshot)
    {
        WeaponCatalog weapons = WeaponCatalog.BuiltIn;
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Show(string weapon, InputButtons buttons, string name)
        {
            byte number = weapons.NumberOf(weapon);
            Step(0.7, () =>
            {
                m_Slot = (byte)weapons[number].Slot;
                m_AimAtOthers = true;
                main.Session!.Client.WantedTeam = 0;
                main.Session.ChooseWeapon(number);
            });
            Step(0.4, () => m_Buttons = buttons);
            Step(0.6, () => screenshot(name));
            Step(0.2, () => m_Buttons = InputButtons.None);
        }

        // Everything up to the rifle has to happen quickly: weapons can only be changed at the start of a life.
        Show("pistol_revolver", InputButtons.None, "revolver");
        Show("sniper_heavy", InputButtons.Zoom, "scope");
        Show("rifle_allround", InputButtons.Fire, "rifle");
        Step(1, () => main.ShowWeaponMenu());
        Step(1, () => screenshot("weapon-menu"));
        Step(1, () => main.ShowWeaponClass("weapons.rifles", WeaponClass.Rifle));
        Step(1, () => screenshot("rifle-menu"));
        Step(0.5, () => main.Menu.Select(0));
        Step(0.5, () => main.Menu.Select(0));
        Step(1, () => main.Session!.ShowScore = true);
        Step(1, () => screenshot("score"));
        Step(1, () =>
        {
            main.Session!.ShowScore = false;
            main.Session.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 60 };
            main.Session.AddChild(camera);
            camera.LookAtFromPosition(new Godot.Vector3(17, 9, 21), new Godot.Vector3(-1, 0.5f, 0), Godot.Vector3.Up);
            camera.MakeCurrent();
        });
        Step(1, () => screenshot("overview"));
    }

    private (InputButtons Buttons, float Yaw, float Pitch, byte Slot) Drive(GameClient client)
    {
        PlayerState state = client.State;
        float yaw = client.SpawnYaw;
        float pitch = 0;
        if (m_AimAtOthers && Extra.NearestVisible(client) is PlayerSnapshot target)
        {
            Vector3 aim = Vector3.Normalize(target.Position + new Vector3(0, 1.2f, 0) - state.EyePosition);
            (yaw, pitch) = (MathF.Atan2(-aim.X, -aim.Z), MathF.Asin(aim.Y));
        }

        return (m_Buttons, yaw, pitch, m_Slot);
    }

    /// <summary>A simulated player that walks around and shoots now and then. Not a real bot, those follow in phase 5.</summary>
    private sealed class Extra : IDisposable
    {
        private readonly GameClient m_Client;
        private readonly Random m_Random;
        private double m_TickTime;
        private float m_Yaw;
        private InputButtons m_Buttons = InputButtons.Forward;

        public Extra(IPEndPoint server, int number)
        {
            m_Random = new Random(number);
            m_Client = new GameClient(server, $"Statist {number}", "")
            {
                WantedPrimary = (byte)(number % 5),
            };
        }

        public static PlayerSnapshot? NearestVisible(GameClient client)
        {
            Vector3 eye = client.State.EyePosition;
            return client.GetRemotePlayers()
                .Where(player => player.Alive && player.Team != client.Team)
                .Where(player =>
                {
                    Vector3 way = player.Position + new Vector3(0, 1.2f, 0) - eye;
                    return client.Map.IsFreeLine(eye, way);
                })
                .OrderBy(player => Vector3.Distance(player.Position, eye))
                .Cast<PlayerSnapshot?>().FirstOrDefault();
        }

        public void Update(double delta)
        {
            m_Client.Poll();
            if (m_Client.Status != ClientStatus.Connected)
            {
                return;
            }

            m_TickTime = Math.Min(m_TickTime + delta, 0.2);
            while (m_TickTime >= m_Client.TickSeconds)
            {
                m_TickTime -= m_Client.TickSeconds;
                if (m_Random.Next(70) == 0)
                {
                    m_Yaw = (float)(m_Random.NextDouble() * Math.Tau);
                    m_Buttons = m_Random.Next(5) == 0 ? InputButtons.Crouch : InputButtons.Forward;
                }

                float yaw = m_Yaw;
                float pitch = 0;
                InputButtons buttons = m_Buttons;
                if (NearestVisible(m_Client) is PlayerSnapshot target)
                {
                    Vector3 aim = Vector3.Normalize(target.Position + new Vector3(0, 0.9f, 0) - m_Client.State.EyePosition);
                    (yaw, pitch) = (MathF.Atan2(-aim.X, -aim.Z), MathF.Asin(aim.Y));
                    buttons = m_Random.Next(12) == 0 ? InputButtons.Fire : InputButtons.Left;
                }

                m_Client.Tick(buttons, yaw, pitch, 1);
            }

            while (m_Client.TryGetEvent(out _))
            {
            }
        }

        public void Dispose() => m_Client.Dispose();
    }
}
