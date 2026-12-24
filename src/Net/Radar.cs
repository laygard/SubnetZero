using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using SubnetZero.Core;

namespace SubnetZero.Net;

/// <param name="Friend">Somebody of the own team. Everybody else was seen with the own eyes.</param>
/// <param name="Age">Seconds since the player was last seen, 0 for friends.</param>
public readonly record struct RadarDot(ushort PlayerId, Vector3 Position, float Yaw, bool Friend, float Age);

/// <summary>What the player can see at the moment, as far as the map does not know it.</summary>
/// <param name="Yaw">Direction of the view.</param>
/// <param name="HalfWidth">Half of the horizontal field of view in radians.</param>
/// <param name="Smoke">How thick the smoke is at a place, 0 to 1.</param>
/// <param name="Blind">Dazzled or in thick smoke: nothing new is seen.</param>
public readonly record struct RadarView(Vector3 Eye, float Yaw, float Pitch, float HalfWidth, float HalfHeight, Func<Vector3, float>? Smoke = null, bool Blind = false);

/// <summary>
/// Decides who appears on the small map. A client knows where everybody is, so this is the place that keeps the secret:
/// the own team always, all others only while they are really in view and for a moment afterwards at the place where they were seen.
/// </summary>
public sealed class Radar
{
    /// <summary>How long somebody stays on the map after getting out of sight.</summary>
    public const double MemorySeconds = 1.5;

    private const float SmokeStep = 0.8f;
    private const float SmokeLimit = 0.35f;

    private readonly Dictionary<ushort, (Vector3 Position, float Yaw, double Time)> m_Seen = [];

    public void Clear() => m_Seen.Clear();

    /// <param name="disguised">Whoever looks like an object must never be given away.</param>
    /// <param name="team">0 if there are no teams.</param>
    public IReadOnlyList<RadarDot> Update(GameMap map, IReadOnlyList<PlayerSnapshot> players, byte team, Func<ushort, bool> disguised, in RadarView view, double now)
    {
        var dots = new List<RadarDot>();
        var present = new HashSet<ushort>();
        foreach (PlayerSnapshot player in players)
        {
            if (!player.Alive)
            {
                continue;
            }

            if (team != 0 && player.Team == team)
            {
                dots.Add(new RadarDot(player.PlayerId, player.Position, player.Yaw, true, 0));
                continue;
            }

            if (disguised(player.PlayerId))
            {
                continue;
            }

            present.Add(player.PlayerId);
            if (CanSee(map, player, view))
            {
                m_Seen[player.PlayerId] = (player.Position, player.Yaw, now);
            }
        }

        foreach ((ushort id, (Vector3 position, float yaw, double time)) in m_Seen.ToList())
        {
            if (!present.Contains(id) || now - time > MemorySeconds)
            {
                m_Seen.Remove(id);
                continue;
            }

            dots.Add(new RadarDot(id, position, yaw, false, (float)(now - time)));
        }

        return dots;
    }

    /// <summary>Whether head or chest of a player is on the screen and nothing is in between.</summary>
    public static bool CanSee(GameMap map, in PlayerSnapshot player, in RadarView view)
    {
        if (view.Blind)
        {
            return false;
        }

        float height = player.Crouching ? PlayerState.CrouchingHeight : PlayerState.StandingHeight;
        foreach (float part in new[] { height - PlayerState.EyeBelowTop, height * 0.6f })
        {
            Vector3 way = player.Position + new Vector3(0, part, 0) - view.Eye;
            if (IsInPicture(way, view) && map.IsFreeLine(view.Eye, way) && !IsInSmoke(way, view))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInPicture(Vector3 way, in RadarView view)
    {
        // Turned into the view of the player: forward, right and up.
        (float sinYaw, float cosYaw) = MathF.SinCos(view.Yaw);
        float right = (way.X * cosYaw) - (way.Z * sinYaw);
        float ahead = (-way.X * sinYaw) - (way.Z * cosYaw);
        (float sinPitch, float cosPitch) = MathF.SinCos(view.Pitch);
        float forward = (ahead * cosPitch) + (way.Y * sinPitch);
        float up = (way.Y * cosPitch) - (ahead * sinPitch);
        return forward > 0.05f && MathF.Abs(right) <= forward * MathF.Tan(view.HalfWidth) && MathF.Abs(up) <= forward * MathF.Tan(view.HalfHeight);
    }

    private static bool IsInSmoke(Vector3 way, in RadarView view)
    {
        if (view.Smoke is null)
        {
            return false;
        }

        int steps = (int)MathF.Ceiling(way.Length() / SmokeStep);
        for (int i = 0; i <= steps; i++)
        {
            if (view.Smoke(view.Eye + (way * i / Math.Max(1, steps))) > SmokeLimit)
            {
                return true;
            }
        }

        return false;
    }
}
