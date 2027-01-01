using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>The weapons of the mod "fun", and what some of them do to somebody who stands in front of the player.</summary>
internal sealed partial class Tour
{
    private void PlanFun(Action<string> screenshot)
    {
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        Vector3 stage = default;
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Picture(string name)
        {
            // Without a graphics card every picture takes long, so only those that are saved are drawn. They are saved a tenth of a second later.
            Step(0.05, () => screenshot(name));
            Step(0.12, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.02, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        // For what is only there for a moment after a shot.
        void PictureOfShot(string name)
        {
            Step(0.03, () => screenshot(name));
            Step(0.03, () => m_Buttons = InputButtons.Fire);
            Step(0.1, () => (m_Buttons, Godot.RenderingServer.RenderLoopEnabled) = (InputButtons.None, true));
            Step(0.02, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        void OnServer(Action<IScriptWorld, IScriptPlayer, IScriptPlayer?> action)
        {
            ushort self = main.Session!.Client.Session.PlayerId;
            main.Session.Host!.Ask(server =>
            {
                IScriptWorld world = server;
                IScriptPlayer player = world.Players.First(player => player.Id == self);
                List<IScriptPlayer> bots = world.Players.Where(other => other.IsBot && other.Alive).ToList();
                IScriptPlayer? opponent = bots.FirstOrDefault(other => other.Team != player.Team);
                bots.ForEach(other => other.Frozen = other != opponent);
                action(world, player, opponent);
                return true;
            });
        }

        // The player at one end of a free place and a bot at the other one, both looking at each other.
        void Meet(string weapon, float distance, float look)
        {
            Step(0.1, () => (m_WaitFor, m_Patience) = (client => client.Alive, 20));
            Step(1.2, () =>
            {
                GameMap map = main.Session!.Client.Map;
                stage = new NavGrid(map).Places.Where(place => place.Y < 0.3f && map.IsFree(new Aabb(place + new Vector3(-1.5f, 0.05f, -8), place + new Vector3(1.5f, 3, 1)))).MinBy(place => place.Length());
                (m_Turn, m_Look, m_Buttons, m_Slot) = (0, look, InputButtons.None, (byte)main.Session.Client.Weapons.All.First(other => other.Id == weapon).Slot);
                OnServer((world, self, bot) =>
                {
                    self.Position = stage;
                    self.Give(weapon);
                    if (bot is not null)
                    {
                        bot.Position = stage - new Vector3(0, 0, distance);
                        bot.Yaw = MathF.PI;
                        bot.Health = 100;
                        // Blown away or pulled, but without shooting back.
                        bot.SetEffect("tour", new EffectDescription(60, EffectValues.None with { Speed = 0, Jump = 0, Unarmed = true }) { Taken = 0.01f });
                    }
                });
            });
        }

        void Fire(double seconds)
        {
            Step(seconds, () => m_Buttons = InputButtons.Fire);
            Step(0.01, () => m_Buttons = InputButtons.None);
        }

        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        Step(1, () => m_Slot = 3);
        Picture("chicken");
        Step(1, () => m_Slot = 1);
        Picture("cannon");
        PictureOfShot("confetti");
        Meet("fun:cable_whip", 7, 0);
        Picture("whip-rest");
        // One blow after the other, each of them a moment later
        foreach (int hundredths in new[] { 14, 22, 27, 36, 46 })
        {
            // The bot is out of reach: drawing takes so long without a graphics card that it would be pulled long before the picture.
            Meet("fun:cable_whip", 10, 0);
            Step((hundredths / 100.0) - 0.11, () => m_Buttons = InputButtons.Fire);
            Step(0.1, () =>
            {
                screenshot($"whip-{hundredths}");
                Godot.RenderingServer.RenderLoopEnabled = true;
            });
            Step(0.4, () => (m_Buttons, Godot.RenderingServer.RenderLoopEnabled) = (InputButtons.None, !saves));
        }

        Meet("fun:cable_whip", 7, 0);
        Fire(0.9);
        Picture("whip-pulls");

        Meet("fun:leaf_blower", 3.5f, -0.05f);
        Step(0.8, () => m_Buttons = InputButtons.Fire);
        Picture("blower");
        Step(0.1, () => m_Buttons = InputButtons.None);

        Meet("fun:shrink_ray", 4, -0.12f);
        PictureOfShot("shrink-beam");
        Step(0.6, () => { });
        Picture("shrunk");

        Meet("fun:banana_peel", 6.5f, -0.3f);
        Picture("banana-hand");
        Fire(0.06);
        Step(1.1, () => { });
        Picture("banana-lies");
        Step(0.7, () => OnServer((world, self, bot) =>
        {
            // Straight over the peel
            if (bot is not null && main.Session!.Client.Entities.FirstOrDefault(entity => entity.Description.Model.Contains("banana")) is { } peel)
            {
                bot.Position = peel.Position + new Vector3(0.6f, 0.02f, -0.6f);
                bot.Velocity = new Vector3(-3, 1, 3);
            }
        }));
        Picture("banana-slips");
        Step(0.1, () =>
        {
            (m_Turn, m_Look) = (null, null);
            Godot.RenderingServer.RenderLoopEnabled = true;
        });
    }
}
