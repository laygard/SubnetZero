using System;
using System.Linq;
using System.Net;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The shield from all sides: at another player, in the own hands, with marks of bullets, lowered and as a blow.</summary>
internal sealed partial class Tour
{
    private const float ModelMeters = 3.2f;

    private Poser? m_Poser;

    private void PlanShield(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Shoot(string name, double seconds, Action action)
        {
            Step(seconds, action);
            Step(0.1, () => screenshot(name));
        }

        void Around(string name, float degrees, float height = 1.35f, float meters = 2.6f) => Shoot(name, 0.6, () => LookAtPoser(degrees, height, meters));

        Step(1.5, () =>
        {
            m_Slot = 0;
            m_Poser = new Poser(new IPEndPoint(IPAddress.Loopback, main.Session!.Host!.Port), main.Cache);
            m_WaitUntil = () => m_Poser.Ready;
        });
        Step(1.5, () => Ask(players =>
        {
            IScriptPlayer self = players.First(player => player.Id == main.Session!.Client.Session.PlayerId), model = players.First(player => player != self);
            self.Give("base:rifle_allround");
            model.Give("base:shield");
            model.Position = self.Position + (PlayerState.DirectionFromAngles(main.Session!.Client.SpawnYaw, 0) * ModelMeters);
        }));
        Step(1, () => m_Poser!.Yaw = main.Session!.Client.SpawnYaw + MathF.PI);
        Around("front", 25);
        Around("side-left", 90);
        Around("side-right", -80);
        Around("back", 160);
        Step(1.2, () => m_Poser!.Buttons = InputButtons.Crouch);
        Around("crouched", 40, 1.1f);
        Step(0.4, () => m_Poser!.Buttons = InputButtons.Shield);
        Step(1, () => m_Poser!.Buttons = InputButtons.None);
        Around("lowered", 40);
        Around("lowered-left", 100);
        Step(0.4, () => m_Poser!.Buttons = InputButtons.Shield);
        Step(1, () => (m_Poser!.Buttons, m_Poser.Slot) = (InputButtons.None, 3));
        Around("knife", 15);
        Step(1, () => m_Poser!.Slot = 1);
        Around("both-hands", -50);

        // The own rifle leaves its marks.
        Step(0.6, () => (m_AimAtOthers, m_Slot, m_Poser!.Slot) = (true, 1, 2));
        Step(1.2, () => (m_Buttons, m_Look) = (InputButtons.Fire, -0.06f));
        Step(1.4, () => (m_Buttons, m_Look) = (InputButtons.Fire, -0.2f));
        Step(1, () => m_Buttons = InputButtons.None);
        Around("marks", 12, 1.4f, 1.7f);
        Around("marks-back", 190, 1.6f, 1.2f);

        // Now the player carries it, and the other one shoots.
        Step(0.8, () =>
        {
            ReturnView();
            m_Look = null;
            m_Slot = 2;
            Ask(players =>
            {
                IScriptPlayer self = players.First(player => player.Id == main.Session!.Client.Session.PlayerId);
                self.Give("base:shield");
                players.First(player => player != self).Give("base:rifle_allround");
            });
            m_Poser!.Slot = 1;
        });
        Shoot("own", 1, () => { });
        Shoot("own-down", 0.6, () => m_Look = -0.5f);
        Step(0.4, () => (m_Look, m_Buttons) = (null, InputButtons.Shield));
        Shoot("own-lowered", 1, () => m_Buttons = InputButtons.None);
        Step(0.4, () => m_Buttons = InputButtons.Shield);
        Step(1, () => m_Buttons = InputButtons.None);
        Step(1.6, () => (m_Poser!.Buttons, m_Poser.Pitch) = (InputButtons.Fire, -0.03f));
        Shoot("own-cracked", 0.5, () => m_Poser!.Buttons = InputButtons.None);
        Step(0.8, () => m_Slot = 1);
        Step(0.12, () => m_Buttons = InputButtons.Fire);
        Step(0, () => screenshot("own-blow"));
        Step(0.5, () => m_Buttons = InputButtons.None);
        Step(0, () => m_Poser!.Dispose());
    }

    private void Ask(Action<System.Collections.Generic.IReadOnlyList<IScriptPlayer>> change) => main.Session!.Host!.Ask(server =>
    {
        change(((IScriptWorld)server).Players);
        return true;
    });

    /// <summary>With a camera of its own, so that nothing of the own hands is in the picture.</summary>
    /// <param name="degrees">0 is in front of the figure, positive goes to its left side.</param>
    private void LookAtPoser(float degrees, float height, float meters)
    {
        PlayerSnapshot player = main.Session!.Client.GetRemotePlayers().First();
        Godot.Vector3 middle = WorldView.ToGodot(player.Position) + new Godot.Vector3(0, 1, 0);
        Vector3 way = PlayerState.DirectionFromAngles(player.Yaw + (degrees * MathF.PI / 180), 0) * meters;
        if (m_ObjectCamera is null)
        {
            m_ObjectCamera = new Godot.Camera3D { Fov = 50, CullMask = ~WorldView.ViewLayer };
            main.AddChild(m_ObjectCamera);
        }

        m_ObjectCamera.LookAtFromPosition(middle + WorldView.ToGodot(way) + new Godot.Vector3(0, height - 1, 0), middle, Godot.Vector3.Up);
        m_ObjectCamera.MakeCurrent();
    }

    private void ReturnView()
    {
        m_ObjectCamera?.QueueFree();
        m_ObjectCamera = null;
    }

    /// <summary>Another player who does exactly what is needed for a picture.</summary>
    private sealed class Poser(IPEndPoint server, ModCache cache) : IDisposable
    {
        private readonly GameClient m_Client = new(server, "Modell", "", cache);
        private double m_Time;

        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public byte Slot { get; set; } = 2;
        public InputButtons Buttons { get; set; }
        public bool Ready => m_Client.Status == ClientStatus.Connected && m_Client.Alive;

        public void Update(double delta)
        {
            m_Client.Poll();
            m_Time = m_Client.Status == ClientStatus.Connected ? Math.Min(m_Time + delta, 0.5) : 0;
            while (m_Client.Status == ClientStatus.Connected && m_Time >= m_Client.TickSeconds)
            {
                m_Time -= m_Client.TickSeconds;
                m_Client.Tick(Buttons, Yaw, Pitch, Slot);
            }

            while (m_Client.Status == ClientStatus.Connected && m_Client.TryGetEvent(out _))
            {
            }
        }

        public void Dispose() => m_Client.Dispose();
    }
}
