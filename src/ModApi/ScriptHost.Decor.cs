using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;
using SubnetZero.ModApi.Lua;

namespace SubnetZero.ModApi;

/// <summary>Functions for the loose decoration of the map.</summary>
public sealed partial class ScriptHost
{
    private const float MaxDecorMargin = 2;

    private void InstallDecor(ModScript mod, Action<string, Func<object?[], object?>> register)
    {
        LuaState state = mod.State;
        register("decor_types", _ =>
        {
            LuaTable list = state.NewTable();
            foreach (DecorInfo type in m_World.DecorTypes)
            {
                list.Add(type.Id);
            }

            return list;
        });
        register("decor_type", arguments =>
        {
            string id = LuaLibrary.Text(state, arguments, 0, "decor_type");
            if (m_World.DecorTypes.FirstOrDefault(type => type.Id == id) is not DecorInfo type)
            {
                return null;
            }

            LuaTable result = state.NewTable();
            (result["id"], result["name"], result["model"], result["material"]) = (type.Id, type.NameKey, type.Model, type.Material);
            result["size"] = ToLua(mod, type.Extent);
            result["health"] = (double)type.Health;
            result["explosive"] = type.Explosive is not null;
            return result;
        });
        register("decor", _ =>
        {
            IReadOnlyList<ScriptDecor> pieces = m_World.Decor;
            state.Step(pieces.Count);
            LuaTable list = state.NewTable();
            foreach (ScriptDecor piece in pieces.Where(piece => !piece.Broken))
            {
                list.Add(DecorTable(mod, piece));
            }

            return list;
        });
        register("find_decor", arguments =>
        {
            Vector3 origin = Vector(state, arguments, 0, "find_decor");
            Vector3 direction = Vector(state, arguments, 1, "find_decor");
            float range = (float)Math.Clamp(LuaLibrary.Number(state, arguments, 2, "find_decor"), 0, 1000);
            float margin = arguments.Length > 3 ? (float)Math.Clamp(LuaLibrary.Number(state, arguments, 3, "find_decor"), 0, MaxDecorMargin) : 0;
            if (direction.LengthSquared() < 1e-6f)
            {
                throw state.Error("the direction must not be zero");
            }

            state.Step(20);
            return m_World.FindDecor(origin, Vector3.Normalize(direction), range, margin) is ScriptDecor piece ? DecorTable(mod, piece) : null;
        });
        register("add_decor", arguments =>
        {
            LuaTable values = LuaLibrary.Table(state, arguments, 0, "add_decor");
            string id = values["type"] as string ?? throw state.Error("'add_decor' needs a type");
            if (m_World.DecorTypes.All(type => type.Id != id))
            {
                throw state.Error($"unknown decoration '{id}'");
            }

            float yaw = (float)Math.Clamp(LuaConvert.ToNumber(values["yaw"]) ?? 0, -36000, 36000);
            return m_World.AddDecor(id, Vector(state, [values["position"]], 0, "add_decor"), yaw) is int number
                ? (double)number : throw state.Error("too much decoration");
        });
        register("break_decor", arguments =>
        {
            Vector3 direction = LuaLibrary.At(arguments, 1) is null ? Vector3.UnitY : Vector(state, arguments, 1, "break_decor");
            direction = direction.LengthSquared() < 1e-6f ? Vector3.UnitY : Vector3.Normalize(direction);
            return m_World.BreakDecor(LuaLibrary.Integer(state, arguments, 0, "break_decor"), direction, FindPlayer(mod, LuaLibrary.At(arguments, 2)));
        });
        register("remove_decor", arguments => m_World.RemoveDecor(LuaLibrary.Integer(state, arguments, 0, "remove_decor")));
        register("restore_decor", arguments =>
        {
            if (LuaLibrary.At(arguments, 0) is not null)
            {
                m_World.RestoreDecor(LuaLibrary.Integer(state, arguments, 0, "restore_decor"));
                return null;
            }

            foreach (ScriptDecor piece in m_World.Decor.Where(piece => piece.Broken))
            {
                m_World.RestoreDecor(piece.Id);
            }

            return null;
        });
    }

    private LuaTable DecorTable(ModScript mod, ScriptDecor piece)
    {
        LuaTable table = mod.State.NewTable();
        (table["id"], table["type"], table["position"]) = ((double)piece.Id, piece.Type, ToLua(mod, piece.Position));
        (table["yaw"], table["loaded"]) = ((double)piece.Yaw, piece.Loaded);
        return table;
    }
}
