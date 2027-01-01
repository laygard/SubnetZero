using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi.Lua;

namespace SubnetZero.ModApi;

/// <summary>
/// Runs the scripts of all mods on the server. Each mod has its own environment and its own limits.
/// A mod that keeps failing is switched off instead of disturbing the game.
/// </summary>
public sealed partial class ScriptHost
{
    private const int MaxErrors = 20;
    private const int MaxTimers = 1000;
    private const int MaxDepth = 8;

    private static readonly HashSet<string> m_KnownEvents =
    [
        "MatchStart", "MatchEnd", "PhaseChanged", "PhaseEnded", "PlayerJoin", "PlayerLeave", "TeamChanged", "PlayerSpawn", "PlayerDamage", "PlayerDeath",
        "WeaponFired", "BuyRequest", "ItemBought", "WeaponPickup", "WeaponDropped", "UsePressed", "UseReleased", "ZoneEntered", "ZoneLeft", "ActionPressed", "ActionReleased", "EntityTouched", "EntityAlarmed", "ProjectileLanded",
        "DecorDamage", "DecorBroken", "WallBroken", "Tick",
    ];

    private readonly IScriptWorld m_World;
    private readonly List<ModScript> m_Mods = [];
    private readonly List<NativeMod> m_Native = [];
    private int m_Depth;
    private int m_NextTimer = 1;
    private int m_NextMenu = 1;

    public ScriptHost(IScriptWorld world, IEnumerable<ScriptFile> scripts, LuaLimits? limits = null)
    {
        m_World = world;
        foreach (IGrouping<string, ScriptFile> group in scripts.GroupBy(script => script.ModId))
        {
            var mod = new ModScript(group.Key, limits, text => world.Log(group.Key, text));
            InstallApi(mod);
            m_Mods.Add(mod);
            foreach (ScriptFile script in group)
            {
                Guard(mod, () => mod.State.Run(mod.State.Load(script.Source, $"{script.ModId}/{script.Path}")));
            }
        }
    }

    /// <summary>Mods that were switched off because of too many errors.</summary>
    public IReadOnlyList<string> Disabled => [.. m_Mods.Where(mod => mod.Disabled).Select(mod => mod.Id), .. m_Native.Where(mod => mod.Disabled).Select(mod => mod.ModId)];

    public bool HasHandlers(string name) => m_Mods.Any(mod => !mod.Disabled && mod.Handlers.ContainsKey(name)) || m_Native.Any(mod => !mod.Disabled && mod.Handlers.ContainsKey(name));

    /// <summary>Starts a mod written in C#. It hears about everything after the Lua scripts.</summary>
    public void Add(string modId, IServerMod mod)
    {
        var native = new NativeMod(this, modId);
        m_Native.Add(native);
        native.Guard(() => mod.Start(native));
    }

    /// <summary>Tells all scripts about something. Values can be numbers, texts, bools, players, entities or vectors.</summary>
    public void Raise(string name, params (string Key, object? Value)[] values) => RaiseChangeable(name, values);

    /// <summary>Like <see cref="Raise"/>, but scripts can cancel it or change its number. Returns null if cancelled.</summary>
    public double? RaiseChangeable(string name, (string Key, object? Value)[] values, string? changeable = null)
    {
        double? result = changeable is null ? 0 : Convert.ToDouble(values.First(value => value.Key == changeable).Value);
        if (m_Depth >= MaxDepth)
        {
            // For example a script that lets a player start again whenever a player starts.
            return result;
        }

        m_Depth++;
        try
        {
            return RaiseNow(name, values, changeable, result);
        }
        finally
        {
            m_Depth--;
        }
    }

    private double? RaiseNow(string name, (string Key, object? Value)[] values, string? changeable, double? result)
    {
        foreach (ModScript mod in m_Mods)
        {
            if (mod.Disabled || !mod.Handlers.TryGetValue(name, out List<LuaFunction>? handlers))
            {
                continue;
            }

            LuaTable data = mod.State.NewTable();
            foreach ((string key, object? value) in values)
            {
                data[key] = ToLua(mod, value);
            }

            if (changeable is not null)
            {
                data[changeable] = result;
            }

            foreach (LuaFunction handler in handlers.ToArray())
            {
                Guard(mod, () => mod.State.Run(handler, data));
            }

            if (changeable is not null)
            {
                if (LuaConvert.IsTrue(data["cancel"]))
                {
                    return null;
                }

                result = LuaConvert.ToNumber(data[changeable]) is double changed && double.IsFinite(changed) ? changed : result;
            }
        }

        foreach (NativeMod mod in m_Native)
        {
            if (mod.Disabled || !mod.Handlers.TryGetValue(name, out List<Action<ModEvent>>? handlers))
            {
                continue;
            }

            var data = new ModEvent(name, values.ToDictionary(value => value.Key, value => value.Value), changeable is null ? null : result);
            foreach (Action<ModEvent> handler in handlers.ToArray())
            {
                mod.Guard(() => handler(data));
            }

            if (changeable is not null)
            {
                if (data.Cancel)
                {
                    return null;
                }

                result = data.Number is double changed && double.IsFinite(changed) ? changed : result;
            }
        }

        return result;
    }

    public void Tick()
    {
        double now = m_World.Time;
        foreach (ModScript mod in m_Mods)
        {
            if (mod.Disabled || mod.Timers.Count == 0)
            {
                continue;
            }

            foreach (Timer timer in mod.Timers.Where(timer => timer.Due <= now).ToList())
            {
                if (timer.Interval > 0)
                {
                    timer.Due = Math.Max(timer.Due + timer.Interval, now);
                }
                else
                {
                    mod.Timers.Remove(timer);
                }

                Guard(mod, () => mod.State.Run(timer.Function));
            }
        }

        m_Native.ForEach(mod => mod.RunTimers(now));
        if (HasHandlers("Tick"))
        {
            Raise("Tick", ("time", now));
        }
    }

    public void ForgetPlayer(IScriptPlayer player)
    {
        foreach (ModScript mod in m_Mods)
        {
            mod.Players.Remove(player.Id);
            foreach (int menu in mod.Menus.Where(pair => pair.Value.Player == player.Id).Select(pair => pair.Key).ToList())
            {
                mod.Menus.Remove(menu);
            }
        }
    }

    public void MenuSelected(IScriptPlayer player, int menu, int item)
    {
        foreach (ModScript mod in m_Mods)
        {
            if (mod.Menus.TryGetValue(menu, out var entry) && entry.Player == player.Id && item >= 1 && item <= entry.Items)
            {
                mod.Menus.Remove(menu);
                Guard(mod, () => mod.State.Run(entry.Function, (double)item));
            }
        }
    }

    private void Guard(ModScript mod, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is LuaException or LuaLimitException)
        {
            m_World.Log(mod.Id, $"error: {exception.Message}");
            if (++mod.Errors >= MaxErrors && !mod.Disabled)
            {
                mod.Disabled = true;
                m_World.Log(mod.Id, "switched off after too many errors");
            }
        }
    }

    // ---------- Interface for scripts ----------

    private void InstallApi(ModScript mod)
    {
        LuaState state = mod.State;
        LuaTable game = state.NewTable();
        state.Globals["game"] = game;
        void Game(string name, Func<object?[], object?> action) => LuaLibrary.Register(game, name, arguments => [action(arguments)]);

        Game("on", arguments =>
        {
            string name = LuaLibrary.Text(state, arguments, 0, "on");
            LuaFunction handler = Function(state, arguments, 1, "on");
            // Events between mods contain a colon and can have any name.
            if (!m_KnownEvents.Contains(name) && !name.Contains(':'))
            {
                throw state.Error($"unknown event '{name}'");
            }

            if (!mod.Handlers.TryGetValue(name, out List<LuaFunction>? handlers))
            {
                mod.Handlers[name] = handlers = [];
            }

            handlers.Add(handler);
            return null;
        });
        Game("emit", arguments =>
        {
            string name = LuaLibrary.Text(state, arguments, 0, "emit");
            if (!name.StartsWith($"{mod.Id}:", StringComparison.Ordinal))
            {
                throw state.Error($"own events must start with '{mod.Id}:'");
            }

            foreach (ModScript other in m_Mods.Where(other => !other.Disabled && other.Handlers.ContainsKey(name)).ToList())
            {
                // Copied, so mods cannot get hold of each other's tables.
                object? data = Copy(other, LuaLibrary.At(arguments, 1), 0);
                foreach (LuaFunction handler in other.Handlers[name].ToArray())
                {
                    Guard(other, () => other.State.Run(handler, data));
                }
            }

            return null;
        });
        Game("time", _ => m_World.Time);
        Game("after", arguments => AddTimer(mod, arguments, "after", repeat: false));
        Game("every", arguments => AddTimer(mod, arguments, "every", repeat: true));
        Game("cancel", arguments =>
        {
            double id = LuaLibrary.Number(state, arguments, 0, "cancel");
            return (double)mod.Timers.RemoveAll(timer => timer.Id == id) > 0;
        });
        Game("players", _ =>
        {
            LuaTable list = state.NewTable();
            foreach (IScriptPlayer player in m_World.Players)
            {
                list.Add(PlayerTable(mod, player));
            }

            return list;
        });
        Game("player", arguments =>
        {
            double id = LuaLibrary.Number(state, arguments, 0, "player");
            return m_World.Players.FirstOrDefault(player => player.Id == id) is IScriptPlayer player ? PlayerTable(mod, player) : null;
        });
        Game("raycast", arguments =>
        {
            Vector3 origin = Vector(state, arguments, 0, "raycast");
            Vector3 direction = Vector(state, arguments, 1, "raycast");
            float range = (float)Math.Clamp(LuaLibrary.Number(state, arguments, 2, "raycast"), 0, 1000);
            if (direction.LengthSquared() < 1e-6f)
            {
                throw state.Error("the direction must not be zero");
            }

            state.Step(20);
            ScriptHit hit = m_World.Raycast(origin, Vector3.Normalize(direction), range, FindPlayer(mod, LuaLibrary.At(arguments, 3)));
            LuaTable result = state.NewTable();
            result["position"] = ToLua(mod, hit.Position);
            result["distance"] = (double)hit.Distance;
            result["hit"] = hit.Distance < range;
            result["player"] = ToLua(mod, hit.Player);
            return result;
        });
        Game("spawn", arguments => SpawnEntity(mod, LuaLibrary.Table(state, arguments, 0, "spawn")));
        Game("sound", arguments =>
        {
            m_World.PlaySoundAt(
                FileReference(mod, LuaLibrary.Text(state, arguments, 0, "sound")), Vector(state, arguments, 1, "sound"),
                (float)Math.Clamp(arguments.Length > 2 ? LuaLibrary.Number(state, arguments, 2, "sound") : 30, 1, 300));
            return null;
        });
        Game("line", arguments =>
        {
            m_World.DrawLine(
                Vector(state, arguments, 0, "line"), Vector(state, arguments, 1, "line"), arguments.Length > 2 ? LuaLibrary.Text(state, arguments, 2, "line") : "#ffffff",
                Math.Clamp(arguments.Length > 3 ? LuaLibrary.Number(state, arguments, 3, "line") : 0.2, 0, 60));
            return null;
        });
        Game("banner", arguments =>
        {
            m_World.Banner(Short(state, arguments, 0, "banner"), Math.Clamp(arguments.Length > 1 ? LuaLibrary.Number(state, arguments, 1, "banner") : 4, 0.1, 60));
            return null;
        });
        Game("explode", arguments =>
        {
            LuaTable values = LuaLibrary.Table(state, arguments, 0, "explode");
            state.Step(200);
            m_World.Explode(
                Vector(state, [values["position"]], 0, "explode"), (float)Math.Clamp(LuaConvert.ToNumber(values["radius"]) ?? 5, 0.1, 200),
                (int)Math.Clamp(LuaConvert.ToNumber(values["damage"]) ?? 100, 0, 100000), FindPlayer(mod, values["owner"]));
            return null;
        });
        Game("push", arguments =>
        {
            LuaTable values = LuaLibrary.Table(state, arguments, 0, "push");
            Vector3 direction = Vector(state, [values["direction"]], 0, "push");
            if (direction.LengthSquared() < 1e-6f)
            {
                throw state.Error("push needs a direction");
            }

            float Number(string key, double standard, double least, double most) => (float)Math.Clamp(LuaConvert.ToNumber(values[key]) ?? standard, least, most);
            state.Step(500);
            return (double)m_World.Push(new PushDescription(
                Vector(state, [values["position"]], 0, "push"), Vector3.Normalize(direction), Number("range", 8, 0.1, 50), Number("angle", 30, 1, 180), Number("speed", 5, -30, 30))
            {
                Lift = Number("lift", 0, 0, 20),
                Most = Number("most", 30, 0, 30),
                Players = values["players"] is not false,
                Owner = FindPlayer(mod, values["owner"]),
            });
        });
        Game("clear_field", _ =>
        {
            m_World.ClearField();
            return null;
        });
        Game("zone", arguments =>
        {
            if (m_World.FindZone(LuaLibrary.Text(state, arguments, 0, "zone")) is not (Vector3 center, Vector3 size))
            {
                return null;
            }

            LuaTable result = state.NewTable();
            result["position"] = ToLua(mod, center);
            result["size"] = ToLua(mod, size);
            return result;
        });
        Game("zones", arguments =>
        {
            LuaTable list = state.NewTable();
            foreach ((Vector3 center, Vector3 size) in m_World.FindZones(LuaLibrary.Text(state, arguments, 0, "zones")))
            {
                LuaTable zone = state.NewTable();
                zone["position"] = ToLua(mod, center);
                zone["size"] = ToLua(mod, size);
                list.Add(zone);
            }

            return list;
        });
        Game("water_level", arguments =>
        {
            float level = m_World.WaterWithin((float)Math.Clamp(arguments.Length > 0 ? LuaLibrary.Number(state, arguments, 0, "water_level") : 0, 0, 3600));
            return float.IsFinite(level) ? (double)level : null;
        });
        Game("fair_places", arguments =>
        {
            LuaTable list = state.NewTable();
            int count = Math.Clamp(LuaLibrary.Integer(state, arguments, 0, "fair_places"), 0, 50);
            float distance = (float)Math.Clamp(LuaLibrary.Number(state, arguments, 1, "fair_places"), 0, 1000);
            float radius = (float)Math.Clamp(LuaLibrary.Number(state, arguments, 2, "fair_places"), 1, 50);
            // Looks at the whole map.
            foreach (Vector3 place in state.WithoutTimeLimit(() => m_World.FindFairPlaces(count, distance, radius)))
            {
                list.Add(ToLua(mod, place));
            }

            return list;
        });
        Game("team_places", arguments =>
        {
            LuaTable list = state.NewTable();
            float radius = arguments.Length > 0 ? (float)Math.Clamp(LuaLibrary.Number(state, arguments, 0, "team_places"), 1, 50) : 3;
            foreach (Vector3 place in state.WithoutTimeLimit(() => m_World.FindTeamPlaces(radius)))
            {
                list.Add(ToLua(mod, place));
            }

            return list;
        });
        Game("marker", arguments =>
        {
            string id = $"{mod.Id}:{LuaLibrary.Text(state, arguments, 0, "marker")}";
            if (LuaLibrary.At(arguments, 1) is null)
            {
                m_World.RemoveMarker(id);
                return null;
            }

            LuaTable values = LuaLibrary.Table(state, arguments, 1, "marker");
            string Words(string name) => values[name] is object text ? Trim(state.ToText(text)) : "";
            IScriptPlayer? carrier = FindPlayer(mod, values["player"]);
            var marker = new MarkerDescription(
                carrier?.Position ?? Vector(state, [values["position"]], 0, "marker"), (float)Math.Clamp(LuaConvert.ToNumber(values["radius"]) ?? 0, 0, 100),
                values["color"] as string ?? "#ffffff", Words("label"), Words("status")) { Player = carrier?.Id ?? 0 };
            return m_World.SetMarker(id, marker) ? null : throw state.Error("too many markers");
        });
        Game("places", arguments =>
        {
            LuaTable list = state.NewTable();
            float distance = arguments.Length > 1 ? (float)Math.Clamp(LuaLibrary.Number(state, arguments, 1, "places"), 0, 100) : 0;
            int count = Math.Clamp(LuaLibrary.Integer(state, arguments, 0, "places"), 0, 2000);
            string? zone = LuaLibrary.At(arguments, 2) is null ? null : LuaLibrary.Text(state, arguments, 2, "places");
            // The first call looks at the whole map.
            foreach (Vector3 place in state.WithoutTimeLimit(() => m_World.FindPlaces(count, distance, zone)))
            {
                list.Add(ToLua(mod, place));
            }

            return list;
        });
        Game("drop_weapon", arguments =>
        {
            string id = LuaLibrary.Text(state, arguments, 0, "drop_weapon");
            return m_World.Weapons.All.Any(weapon => weapon.Id == id)
                ? m_World.DropWeapon(id, Vector(state, arguments, 1, "drop_weapon")) : throw state.Error($"unknown weapon '{id}'");
        });
        Game("weapon", arguments =>
        {
            string id = LuaLibrary.Text(state, arguments, 0, "weapon");
            if (m_World.Weapons.All.FirstOrDefault(weapon => weapon.Id == id) is not Weapon weapon)
            {
                return null;
            }

            LuaTable result = state.NewTable();
            (result["price"], result["slot"]) = ((double)weapon.Price, (double)weapon.Slot);
            result["kill_reward"] = weapon.KillReward is int reward ? (double)reward : null;
            (result["name"], result["class"]) = (weapon.NameKey, weapon.Class.ToString().ToLowerInvariant());
            result["banned"] = m_World.IsBanned(weapon.Id);
            result["party"] = weapon.Party;
            result["harmless"] = weapon.Harmless;
            return result;
        });
        Game("weapons", _ =>
        {
            LuaTable list = state.NewTable();
            foreach (Weapon weapon in m_World.Weapons.All.Where(weapon => !weapon.Reserved))
            {
                list.Add(weapon.Id);
            }

            return list;
        });
        Game("action", arguments =>
        {
            string id = LuaLibrary.Text(state, arguments, 0, "action");
            string nameKey = LuaLibrary.Text(state, arguments, 1, "action");
            string key = LuaLibrary.Text(state, arguments, 2, "action");
            return m_World.RegisterAction($"{mod.Id}:{id}", nameKey, key) is not null ? $"{mod.Id}:{id}" : throw state.Error("too many actions");
        });

        InstallDecor(mod, Game);

        LuaTable match = state.NewTable();
        state.Globals["match"] = match;
        void Match(string name, Func<object?[], object?> action) => LuaLibrary.Register(match, name, arguments => [action(arguments)]);
        Match("teams", _ => (double)m_World.Teams);
        Match("current_phase", _ => m_World.Phase);
        Match("setting", arguments =>
        {
            string name = LuaLibrary.Text(state, arguments, 0, "setting");
            return m_World.Settings.TryGetValue(name, out double value) ? value : throw state.Error($"unknown setting '{name}'");
        });
        Match("phase", arguments =>
        {
            m_World.StartPhase(LuaLibrary.Text(state, arguments, 0, "phase"), arguments.Length > 1 ? LuaLibrary.Number(state, arguments, 1, "phase") : 0);
            return null;
        });
        Match("finish", arguments =>
        {
            m_World.Finish((ushort)Math.Clamp(LuaLibrary.At(arguments, 0) is null ? 0 : LuaLibrary.Number(state, arguments, 0, "finish"), 0, ushort.MaxValue));
            return null;
        });
        Match("show_last_kill", _ =>
        {
            m_World.ShowLastKill();
            return null;
        });
        Match("goal", arguments =>
        {
            m_World.SetGoal(Math.Clamp(LuaLibrary.Integer(state, arguments, 0, "goal"), 0, ushort.MaxValue));
            return null;
        });
        Match("bracket", arguments =>
        {
            m_World.SetBracket(LuaLibrary.At(arguments, 0) is null ? null : ReadBracket(state, LuaLibrary.Table(state, arguments, 0, "bracket")));
            return null;
        });
        Match("attackers", arguments =>
        {
            m_World.SetAttackers(LuaLibrary.Integer(state, arguments, 0, "attackers"));
            return null;
        });
        Match("apply_settings", _ =>
        {
            m_World.ApplySettings();
            return null;
        });
        Match("maps", _ =>
        {
            LuaTable list = state.NewTable();
            foreach ((string id, string nameKey) in m_World.Maps)
            {
                LuaTable map = state.NewTable();
                (map["id"], map["name"]) = (id, nameKey);
                list.Add(map);
            }

            return list;
        });
        Match("next_map", arguments => m_World.SetNextMap(LuaLibrary.Text(state, arguments, 0, "next_map")));
        Match("restart", _ =>
        {
            m_World.Restart();
            return null;
        });
        Match("team_score", arguments => (double)m_World.GetTeamScore(LuaLibrary.Integer(state, arguments, 0, "team_score")));
        Match("add_team_score", arguments =>
        {
            m_World.AddTeamScore(LuaLibrary.Integer(state, arguments, 0, "add_team_score"), LuaLibrary.Integer(state, arguments, 1, "add_team_score"));
            return null;
        });
        mod.PlayerMethods = CreatePlayerMethods(mod);
        mod.EntityMethods = CreateEntityMethods(mod);
    }

    private LuaTable CreatePlayerMethods(ModScript mod)
    {
        LuaState state = mod.State;
        LuaTable methods = state.NewTable();
        void Method(string name, Func<IScriptPlayer, object?[], object?> action) => LuaLibrary.Register(methods, name, arguments =>
        {
            IScriptPlayer player = FindPlayer(mod, LuaLibrary.At(arguments, 0))
                ?? throw state.Error($"'{name}' needs a player who is still in the game (written as player:{name}())");
            return [action(player, arguments)];
        });
        void Command(string name, Action<IScriptPlayer, object?[]> action) => Method(name, (player, arguments) =>
        {
            action(player, arguments);
            return null;
        });
        int Whole(object?[] arguments, string name) => LuaLibrary.Integer(state, arguments, 1, name);

        Method("name", (player, _) => player.Name);
        Method("team", (player, _) => (double)player.Team);
        Command("set_team", (player, arguments) => player.Team = (byte)Math.Clamp(Whole(arguments, "set_team"), 0, m_World.Teams));
        Method("alive", (player, _) => player.Alive);
        Method("health", (player, _) => (double)player.Health);
        Command("set_health", (player, arguments) => player.Health = Math.Clamp(Whole(arguments, "set_health"), 1, 100000));
        Command("hurt", (player, arguments) => player.Hurt(Math.Clamp(Whole(arguments, "hurt"), 0, 100000), FindPlayer(mod, LuaLibrary.At(arguments, 2))));
        Command("respawn", (player, _) => player.Respawn());
        Command("hold_respawn", (player, arguments) => player.HoldRespawn(Math.Clamp(LuaLibrary.Number(state, arguments, 1, "hold_respawn"), 0, 600)));
        Method("kills", (player, _) => (double)player.Kills);
        Method("deaths", (player, _) => (double)player.Deaths);
        Command("add_kills", (player, arguments) => player.Kills += Math.Clamp(Whole(arguments, "add_kills"), -10000, 10000));
        Method("position", (player, _) => ToLua(mod, player.Position));
        Command("set_position", (player, arguments) => player.Position = Vector(state, arguments, 1, "set_position"));
        Command("face", (player, arguments) =>
        {
            Vector3 way = Vector(state, arguments, 1, "face") - player.Position;
            if (MathF.Abs(way.X) + MathF.Abs(way.Z) > 0.01f)
            {
                player.Yaw = MathF.Atan2(-way.X, -way.Z);
            }
        });
        Method("effect_left", (player, arguments) => player.EffectSecondsLeft($"{mod.Id}:{LuaLibrary.Text(state, arguments, 1, "effect_left")}"));
        Method("velocity", (player, _) => ToLua(mod, player.Velocity));
        Command("set_velocity", (player, arguments) => player.Velocity = Limit(Vector(state, arguments, 1, "set_velocity"), 60));
        Method("eye", (player, _) => ToLua(mod, player.Position + new Vector3(
            0, (player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight) - PlayerState.EyeBelowTop, 0)));
        Method("look", (player, _) => ToLua(mod, PlayerState.DirectionFromAngles(player.Yaw, player.Pitch)));
        Method("on_ground", (player, _) => player.OnGround);
        Method("crouching", (player, _) => player.Crouching);
        Method("weapon", (player, _) => player.Weapon);
        Method("armor", (player, _) => (double)player.Armor);
        Command("set_armor", (player, arguments) => player.Armor = Math.Clamp(Whole(arguments, "set_armor"), 0, 1000));
        Method("helmet", (player, _) => player.Helmet);
        Command("set_helmet", (player, arguments) => player.Helmet = LuaConvert.IsTrue(LuaLibrary.At(arguments, 1)));
        Method("money", (player, _) => (double)player.Money);
        Command("set_money", (player, arguments) => player.Money = Math.Clamp(Whole(arguments, "set_money"), 0, 10_000_000));
        Command("set_frozen", (player, arguments) => player.Frozen = LuaConvert.IsTrue(LuaLibrary.At(arguments, 1)));
        Method("using", (player, _) => player.Using);
        Command("set_shop", (player, arguments) => player.ShopOpen = LuaConvert.IsTrue(LuaLibrary.At(arguments, 1)));
        Command("set_spawn_group", (player, arguments) => player.SpawnGroup = LuaLibrary.Text(state, arguments, 1, "set_spawn_group"));
        Method("has_item", (player, arguments) => player.Items.Contains(LuaLibrary.Text(state, arguments, 1, "has_item")));
        Command("give_item", (player, arguments) =>
        {
            if (player.Items.Count < 32)
            {
                player.Items.Add(TextRules.Clean(LuaLibrary.Text(state, arguments, 1, "give_item"), 60));
            }
        });
        Command("take_item", (player, arguments) => player.Items.Remove(LuaLibrary.Text(state, arguments, 1, "take_item")));
        Command("kick", (player, _) => m_World.Kick(player));
        Method("is_bot", (player, _) => player.IsBot);
        Command("go_to", (player, arguments) =>
        {
            LuaTable? options = LuaLibrary.At(arguments, 2) as LuaTable;
            player.GoTo(
                LuaLibrary.At(arguments, 1) is null ? null : Vector(state, arguments, 1, "go_to"),
                (float)Math.Clamp(LuaConvert.ToNumber(options?["radius"]) ?? 1, 0.3, 50), LuaConvert.IsTrue(options?["use"]), LuaConvert.IsTrue(options?["hold"]), LuaConvert.IsTrue(options?["hurry"]));
        });
        Command("set_skill", (player, arguments) =>
            player.SetSkill(LuaLibrary.At(arguments, 1) is null ? null : Math.Clamp(Whole(arguments, "set_skill"), 0, BotSkill.Beginner)));
        Method("buy", (player, arguments) => player.Buy(LuaLibrary.Text(state, arguments, 1, "buy")));
        Command("reset_inventory", (player, _) => player.ResetInventory());
        Command("set_loadout", (player, arguments) =>
        {
            if (LuaLibrary.At(arguments, 1) is null)
            {
                player.SetLoadout(null);
                return;
            }

            LuaTable list = LuaLibrary.Table(state, arguments, 1, "set_loadout");
            List<string> ids = [.. Enumerable.Range(1, Math.Min(list.Length, 16)).Select(i => state.ToText(list[(double)i]))];
            player.SetLoadout(ids.FirstOrDefault(id => m_World.Weapons.All.All(weapon => weapon.Id != id)) is string unknown ? throw state.Error($"unknown weapon '{unknown}'") : ids);
        });
        Command("set_figure", (player, arguments) =>
            player.SetFigure(LuaLibrary.At(arguments, 1) is null ? null : LuaLibrary.Text(state, arguments, 1, "set_figure")));
        Command("refill", (player, _) => player.Refill());
        Command("relocate", (player, _) => player.Relocate());
        Command("bench", (player, _) => player.Bench());
        Command("give", (player, arguments) =>
        {
            string id = LuaLibrary.Text(state, arguments, 1, "give");
            if (m_World.Weapons.All.All(weapon => weapon.Id != id))
            {
                throw state.Error($"unknown weapon '{id}'");
            }

            player.Give(id);
        });
        Command("set_movement", (player, arguments) =>
        {
            LuaTable values = LuaLibrary.Table(state, arguments, 1, "set_movement");
            float Value(string name, float current, float low, float high) =>
                LuaConvert.ToNumber(values[name]) is double number ? (float)Math.Clamp(number, low, high) : current;
            MovementModifiers old = player.Modifiers;
            player.Modifiers = new MovementModifiers(
                Value("speed", old.Speed, 0, 5), Value("gravity", old.Gravity, -1, 5), Value("jump", old.Jump, 0, 5), (byte)Value("air_jumps", old.AirJumps, 0, 10));
        });
        Command("disguise", (player, arguments) =>
        {
            if (LuaLibrary.At(arguments, 1) is null)
            {
                player.Disguise(null, Vector3.Zero);
                return;
            }

            LuaTable values = LuaLibrary.Table(state, arguments, 1, "disguise");
            string model = values["model"] as string ?? throw state.Error("'disguise' needs a model");
            player.Disguise(FileReference(mod, model), Vector3.Clamp(Vector(state, [values["size"]], 0, "disguise"), new Vector3(0.1f), new Vector3(5)));
        });
        Method("disguised", (player, _) => player.Disguised);
        Command("wear", (player, arguments) =>
        {
            string part = LuaLibrary.Text(state, arguments, 1, "wear");
            if (LuaLibrary.At(arguments, 2) is null)
            {
                player.Wear($"{mod.Id}:{part}", null);
                return;
            }

            LuaTable values = LuaLibrary.Table(state, arguments, 2, "wear");
            string model = values["model"] as string ?? throw state.Error("'wear' needs a model");
            player.Wear($"{mod.Id}:{part}", new WornDescription(
                FileReference(mod, model), values["color"] as string ?? "", values["bone"] as string ?? "chest",
                values["position"] is null ? Vector3.Zero : Limit(Vector(state, [values["position"]], 0, "wear"), 5)));
        });
        Command("set_spawn_near", (player, arguments) =>
            player.SpawnNear = LuaLibrary.At(arguments, 1) is null ? null : Vector(state, arguments, 1, "set_spawn_near"));
        Command("effect", (player, arguments) =>
        {
            string id = $"{mod.Id}:{LuaLibrary.Text(state, arguments, 1, "effect")}";
            player.SetEffect(id, LuaLibrary.At(arguments, 2) is null ? null : ReadEffect(mod, LuaLibrary.Table(state, arguments, 2, "effect")));
        });
        Command("detour", (player, arguments) => player.Detour(
            Vector(state, arguments, 1, "detour"), Math.Clamp(arguments.Length > 2 ? LuaLibrary.Number(state, arguments, 2, "detour") : 6, 0.1, 60)));
        Command("cover", (player, arguments) => player.CoverScreen(
            LuaLibrary.Text(state, arguments, 1, "cover"), Math.Clamp(LuaLibrary.Number(state, arguments, 2, "cover"), 0, 600)));
        Command("message", (player, arguments) => player.Message(Short(state, arguments, 1, "message")));
        Command("notice", (player, arguments) => player.Notice(Short(state, arguments, 1, "notice")));
        Command("hud", (player, arguments) => player.Hud($"{mod.Id}:{LuaLibrary.Text(state, arguments, 1, "hud")}", Short(state, arguments, 2, "hud")));
        Command("sound", (player, arguments) => player.PlaySound(
            FileReference(mod, LuaLibrary.Text(state, arguments, 1, "sound")), (float)Math.Clamp(arguments.Length > 2 ? LuaLibrary.Number(state, arguments, 2, "sound") : 1, 0, 2)));
        Command("menu", (player, arguments) =>
        {
            string title = Short(state, arguments, 1, "menu");
            LuaTable items = LuaLibrary.Table(state, arguments, 2, "menu");
            LuaFunction chosen = Function(state, arguments, 3, "menu");
            var texts = Enumerable.Range(1, Math.Min(items.Length, 9)).Select(i => Trim(state.ToText(items[(double)i]))).ToList();
            int number = m_NextMenu++;
            mod.Menus[number] = (player.Id, texts.Count, chosen);
            player.ShowMenu(number, title, texts);
        });
        return methods;
    }

    private FormDescription ReadForm(ModScript mod, LuaTable values) => new(
        FileReference(mod, values["model"] as string ?? throw mod.State.Error("'form' needs a model")),
        Vector3.Clamp(Vector(mod.State, [values["size"]], 0, "form"), new Vector3(0.1f), new Vector3(5)),
        (float)Math.Clamp(LuaConvert.ToNumber(values["scale"]) ?? 1, FormDescription.MinScale, FormDescription.MaxScale));

    private EffectDescription ReadEffect(ModScript mod, LuaTable values)
    {
        LuaState state = mod.State;
        float Number(string name, double standard, double low, double high) => (float)Math.Clamp(LuaConvert.ToNumber(values[name]) ?? standard, low, high);
        string Choice(string name, IReadOnlyList<string> choices)
        {
            string text = values[name] as string ?? "";
            return text.Length == 0 || choices.Contains(text) ? text : throw state.Error($"'{name}' of an effect must be one of: {string.Join(", ", choices)}");
        }

        return new EffectDescription(
            Number("seconds", 10, 0.1, 600),
            new EffectValues(
                Number("speed", 1, 0, 5), Number("gravity", 1, -1, 5), Number("jump", 1, 0, 5), Number("grip", 1, 0.01, 5), Number("spread", 0, 0, 45),
                Number("size", 1, EffectValues.MinSize, EffectValues.MaxSize), values["inverted"] is true, values["hopping"] is true, values["single_shot"] is true, values["unarmed"] is true))
        {
            Label = Trim(values["label"] as string ?? ""),
            Icon = Choice("icon", EffectDescription.Icons),
            Color = values["color"] as string ?? "",
            View = Choice("view", EffectDescription.Views),
            Damage = Number("damage", 1, 0, 20),
            Taken = Number("taken", 1, 0, 20),
            Heal = Number("heal", 0, 0, 1000),
            Form = values["form"] is null ? null : ReadForm(mod, values["form"] as LuaTable ?? throw state.Error("'form' of an effect must be a table")),
        };
    }

    private LuaTable CreateEntityMethods(ModScript mod)
    {
        LuaState state = mod.State;
        LuaTable methods = state.NewTable();
        void Method(string name, Func<IScriptEntity, object?[], object?> action) => LuaLibrary.Register(methods, name, arguments =>
        {
            double id = LuaConvert.ToNumber((LuaLibrary.At(arguments, 0) as LuaTable)?["id"]) ?? -1;
            // An object that is long gone has been forgotten, but one may still ask for it.
            if (name == "exists" && id >= 0 && !mod.Entities.ContainsKey(id))
            {
                return [false];
            }

            return mod.Entities.TryGetValue(id, out IScriptEntity? entity)
                ? [action(entity, arguments)] : throw state.Error($"'{name}' needs an entity (written as entity:{name}())");
        });
        Method("exists", (entity, _) => entity.Exists);
        Method("position", (entity, _) => ToLua(mod, entity.Position));
        Method("velocity", (entity, _) => ToLua(mod, entity.Velocity));
        Method("set_position", (entity, arguments) =>
        {
            entity.Position = Vector(state, arguments, 1, "set_position");
            return null;
        });
        Method("set_velocity", (entity, arguments) =>
        {
            entity.Velocity = Limit(Vector(state, arguments, 1, "set_velocity"), 200);
            return null;
        });
        Method("remove", (entity, _) =>
        {
            entity.Remove();
            return null;
        });
        return methods;
    }

    private object? SpawnEntity(ModScript mod, LuaTable values)
    {
        LuaState state = mod.State;
        Vector3 Read(string name, Vector3 fallback) => values[name] is null ? fallback : Vector(state, [values[name]], 0, "spawn");
        double Number(string name, double fallback) => LuaConvert.ToNumber(values[name]) ?? fallback;
        string shape = values["shape"] as string ?? "box";
        if (shape is not ("box" or "sphere"))
        {
            throw state.Error("shape must be 'box' or 'sphere'");
        }

        Vector3 size = Vector3.Clamp(Read("size", new Vector3(0.5f)), new Vector3(0.05f), new Vector3(20));
        IScriptEntity? entity = state.WithoutTimeLimit(() => m_World.Spawn(new EntityDescription(
            shape, values["model"] is string model ? FileReference(mod, model) : null, size, values["color"] as string ?? "#cccccc",
            Read("position", Vector3.Zero), Limit(Read("velocity", Vector3.Zero), 200), (float)Math.Clamp(Number("gravity", 0), -5, 5),
            Math.Clamp(Number("lifetime", 30), 0.1, 3600))
        {
            Rotation = Read("rotation", Vector3.Zero),
            Bounce = (float)Math.Clamp(Number("bounce", 0), 0, 1),
            Senses = (float)Math.Clamp(Number("senses", 0), 0, 50),
            Hovers = values["hovers"] is true,
        }));
        if (entity is null)
        {
            throw state.Error("too many entities");
        }

        foreach (double gone in mod.Entities.Where(pair => !pair.Value.Exists).Select(pair => pair.Key).ToList())
        {
            mod.Entities.Remove(gone);
        }

        mod.Entities[entity.Id] = entity;
        return EntityTable(mod, entity);
    }

    private double AddTimer(ModScript mod, object?[] arguments, string name, bool repeat)
    {
        double seconds = Math.Clamp(LuaLibrary.Number(mod.State, arguments, 0, name), repeat ? 0.01 : 0, 86400);
        LuaFunction function = Function(mod.State, arguments, 1, name);
        if (mod.Timers.Count >= MaxTimers)
        {
            throw mod.State.Error("too many timers");
        }

        var timer = new Timer { Id = m_NextTimer++, Due = m_World.Time + seconds, Interval = repeat ? seconds : 0, Function = function };
        mod.Timers.Add(timer);
        return timer.Id;
    }

    // ---------- Conversions ----------

    private object? ToLua(ModScript mod, object? value)
    {
        switch (value)
        {
            case null or bool or string or double:
                return value;
            case IScriptPlayer player:
                return PlayerTable(mod, player);
            case IScriptEntity entity:
                return mod.Entities.ContainsKey(entity.Id) ? EntityTable(mod, entity) : null;
            case Vector3 vector:
                LuaTable table = mod.State.NewTable();
                (table["x"], table["y"], table["z"]) = ((double)vector.X, (double)vector.Y, (double)vector.Z);
                return table;
            default:
                return Convert.ToDouble(value);
        }
    }

    /// <summary>The same player always gives the same table, so scripts can compare players and store own values in "data".</summary>
    private static LuaTable PlayerTable(ModScript mod, IScriptPlayer player)
    {
        if (!mod.Players.TryGetValue(player.Id, out LuaTable? table))
        {
            table = mod.State.NewTable();
            table["id"] = (double)player.Id;
            table["data"] = mod.State.NewTable();
            LuaTable meta = mod.State.NewTable();
            meta["__index"] = mod.PlayerMethods;
            table.Metatable = meta;
            mod.Players[player.Id] = table;
        }

        return table;
    }

    private static LuaTable EntityTable(ModScript mod, IScriptEntity entity)
    {
        LuaTable table = mod.State.NewTable();
        table["id"] = (double)entity.Id;
        LuaTable meta = mod.State.NewTable();
        meta["__index"] = mod.EntityMethods;
        table.Metatable = meta;
        return table;
    }

    private IScriptPlayer? FindPlayer(ModScript mod, object? value)
    {
        double? id = LuaConvert.ToNumber((value as LuaTable)?["id"]);
        // Compared by table, because the number could belong to somebody else after a while.
        return id is double number && number is >= 0 and <= ushort.MaxValue
            && mod.Players.TryGetValue((ushort)number, out LuaTable? table) && ReferenceEquals(table, value)
            ? m_World.Players.FirstOrDefault(player => player.Id == number) : null;
    }

    private static object? Copy(ModScript target, object? value, int depth)
    {
        if (value is not LuaTable source)
        {
            return value is LuaFunction ? null : value;
        }

        if (depth > 8)
        {
            return null;
        }

        LuaTable copy = target.State.NewTable();
        for ((object Key, object? Value)? entry = source.Next(null); entry is not null; entry = source.Next(entry.Value.Key))
        {
            if (entry.Value.Key is string or double)
            {
                copy[entry.Value.Key] = Copy(target, entry.Value.Value, depth + 1);
            }
        }

        return copy;
    }

    private static Vector3 Vector(LuaState state, object?[] arguments, int index, string function)
    {
        LuaTable table = LuaLibrary.Table(state, arguments, index, function);
        float Part(string name, double position) => LuaConvert.ToNumber(table[name] ?? table[position]) is double number && double.IsFinite(number)
            ? (float)Math.Clamp(number, -100000, 100000) : throw state.Error($"'{function}' needs a position such as {{x = 1, y = 2, z = 3}}");
        return new Vector3(Part("x", 1), Part("y", 2), Part("z", 3));
    }

    private static Vector3 Limit(Vector3 value, float maximum) =>
        value.Length() > maximum ? Vector3.Normalize(value) * maximum : value;

    private static LuaFunction Function(LuaState state, object?[] arguments, int index, string name) => LuaLibrary.At(arguments, index) as LuaFunction
        ?? throw state.Error($"bad argument #{index + 1} to '{name}' (function expected)");

    private static string Short(LuaState state, object?[] arguments, int index, string name) => Trim(LuaLibrary.Text(state, arguments, index, name));

    private static string Trim(string text) => TextRules.Clean(text, 100);

    private static string FileReference(ModScript mod, string file) => file.Contains(':') ? file : $"{mod.Id}:{file}";

    /// <summary>A mod in C#. No limits, but its errors do not stop the server either.</summary>
    private sealed class NativeMod(ScriptHost host, string modId) : IServerModContext
    {
        public readonly Dictionary<string, List<Action<ModEvent>>> Handlers = [];

        private readonly List<(int Id, double Due, double Interval, Action Action)> m_Timers = [];
        private int m_Errors;

        public string ModId => modId;
        public IScriptWorld World => host.m_World;
        public bool Disabled { get; private set; }

        public void On(string name, Action<ModEvent> handler)
        {
            if (!m_KnownEvents.Contains(name) && !name.Contains(':'))
            {
                throw new ArgumentException($"unknown event '{name}'", nameof(name));
            }

            if (!Handlers.TryGetValue(name, out List<Action<ModEvent>>? handlers))
            {
                Handlers[name] = handlers = [];
            }

            handlers.Add(handler);
        }

        public void Emit(string name, params (string Key, object? Value)[] values)
        {
            if (!name.Contains(':'))
            {
                throw new ArgumentException("own events need the form 'my_mod:name'", nameof(name));
            }

            host.Raise(name, values);
        }

        public int After(double seconds, Action action) => AddTimer(seconds, 0, action);

        public int Every(double seconds, Action action) => AddTimer(seconds, Math.Max(seconds, 0.001), action);

        public void Cancel(int timer) => m_Timers.RemoveAll(entry => entry.Id == timer);

        public void Log(string text) => World.Log(modId, text);

        public void RunTimers(double now)
        {
            if (Disabled || m_Timers.Count == 0)
            {
                return;
            }

            foreach ((int id, double due, double interval, Action action) in m_Timers.Where(timer => timer.Due <= now).ToList())
            {
                int index = m_Timers.FindIndex(timer => timer.Id == id);
                if (index < 0)
                {
                    // Cancelled by one of the others just now.
                    continue;
                }

                if (interval > 0)
                {
                    m_Timers[index] = (id, Math.Max(due + interval, now), interval, action);
                }
                else
                {
                    m_Timers.RemoveAt(index);
                }

                Guard(action);
            }
        }

        public void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                // Any kind of error can come out of foreign code.
                Log($"error: {exception.GetType().Name}: {exception.Message}");
                if (++m_Errors >= MaxErrors && !Disabled)
                {
                    Disabled = true;
                    Log("switched off after too many errors");
                }
            }
        }

        private int AddTimer(double seconds, double interval, Action action)
        {
            int id = host.m_NextTimer++;
            m_Timers.Add((id, World.Time + Math.Max(seconds, 0), interval, action));
            return id;
        }
    }

    private sealed class Timer
    {
        public required int Id { get; init; }
        public required double Due { get; set; }
        public required double Interval { get; init; }
        public required LuaFunction Function { get; init; }
    }

    private sealed class ModScript(string id, LuaLimits? limits, Action<string> print)
    {
        public readonly string Id = id;
        public readonly LuaState State = new(limits, print);
        public readonly Dictionary<string, List<LuaFunction>> Handlers = [];
        public readonly List<Timer> Timers = [];
        public readonly Dictionary<ushort, LuaTable> Players = [];
        public readonly Dictionary<double, IScriptEntity> Entities = [];
        public readonly Dictionary<int, (ushort Player, int Items, LuaFunction Function)> Menus = [];
        public LuaTable? PlayerMethods;
        public LuaTable? EntityMethods;
        public int Errors;
        public bool Disabled;
    }
}
