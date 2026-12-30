using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// One hand in its place: the wrist and how the hand is turned away from the rest pose of the body, both seen from the weapon, and the turns
/// of the fifteen finger bones seen from the hand (thumb, index, middle, ring, pinky, from the knuckle to the tip).
/// </summary>
public sealed record HandPose(Transform3D Place, Quaternion[] Fingers)
{
    public const int FingerBones = 15;

    private static readonly Quaternion[] m_Open = Enumerable.Repeat(Quaternion.Identity, FingerBones).ToArray();

    private static readonly Vector3 m_RightPalm = new(-0.749f, -0.663f, 0), m_LeftPalm = new(0.749f, -0.663f, 0);

    /// <summary>Where the palm looks in the rest pose of the body.</summary>
    public Vector3 Palm { get; init; } = m_LeftPalm;

    public static HandPose Of(Transform3D place, Quaternion[] fingers, bool right) => new(place, fingers) { Palm = right ? m_RightPalm : m_LeftPalm };

    /// <summary>The hand goes along with something that moves.</summary>
    public HandPose Moved(Transform3D by) => this with { Place = by * Place };

    public HandPose Shifted(Vector3 way) => this with { Place = new Transform3D(Place.Basis, Place.Origin + way) };

    /// <summary>0 keeps the fingers, 1 lets them hang loosely.</summary>
    public HandPose Opened(float share) => share <= 0.001f ? this : this with { Fingers = Mixed(Fingers, m_Open, share) };

    public HandPose ThumbOpened(float share) => this with { Fingers = [.. Fingers.Select((turn, i) => i < 3 ? turn.Slerp(m_Open[i], share) : turn)] };

    public static HandPose Between(HandPose a, HandPose b, float share) => share <= 0 ? a : share >= 1 ? b
        : new HandPose(a.Place.InterpolateWith(b.Place, share), Mixed(a.Fingers, b.Fingers, share)) { Palm = a.Palm };

    /// <summary>On the way between two places, one of which may be missing.</summary>
    public static HandPose? At(HandPose? a, HandPose? b, float share) => a is null || b is null ? (a ?? (share > 0 ? b : null)) : Between(a, b, share);

    private static Quaternion[] Mixed(Quaternion[] a, Quaternion[] b, float share)
    {
        var result = new Quaternion[FingerBones];
        for (int i = 0; i < FingerBones; i++)
        {
            result[i] = a[i].Slerp(b[i], share);
        }

        return result;
    }
}

/// <summary>
/// All grips of one weapon, read from the file &lt;model&gt;.grips.json next to its model (see tools/assets/grips.py). Weapons of mods without such a
/// file borrow the grips of a similar one of the base game, moved to their own "support_hand".
/// </summary>
public sealed class WeaponHands
{
    private readonly Dictionary<string, (HandPose Pose, bool Right)> m_Grips;

    private WeaponHands(Dictionary<string, (HandPose Pose, bool Right)> grips) => m_Grips = grips;

    /// <summary>The firing hand.</summary>
    public HandPose Grip => m_Grips["grip"].Pose;

    /// <summary>The other hand, null for weapons held with one.</summary>
    public HandPose? Support => this["support"];

    /// <summary>The hand at the magazine while it is in the weapon.</summary>
    public HandPose? Magazine => this["magazine"];

    /// <summary>The hand at the lid over the belt.</summary>
    public HandPose? Cover => this["cover"];

    /// <summary>The hand that pulls the bolt, or hits its catch, and whether it is the right one.</summary>
    public (HandPose Pose, bool Right)? Handle => m_Grips.TryGetValue("handle_right", out var right) ? right : m_Grips.TryGetValue("handle", out var left) ? left : null;

    /// <summary>The hand around a cartridge that lies at zero with its tip to the muzzle.</summary>
    public (HandPose Pose, bool Right)? Shell => m_Grips.TryGetValue("shell", out var shell) ? shell : null;

    private HandPose? this[string name] => m_Grips.TryGetValue(name, out var grip) ? grip.Pose : null;

    public static WeaponHands? Load(ModAssets assets, Weapon weapon, WeaponModel model)
    {
        if (!string.IsNullOrEmpty(weapon.Model) && assets.ReadText(FileOf(weapon.Model)) is string own && Read(own, out _) is WeaponHands hands)
        {
            return hands;
        }

        string similar = weapon.IsGrenade ? "grenade_frag" : weapon.Slot == 3 ? "knife" : weapon.Slot == 2 ? "pistol_standard"
            : model.SupportHand is { Z: > -PlayerFigure.CompactReach } ? "smg_fast" : "rifle_heavy";
        if (assets.ReadText($"base:assets/weapons/{similar}.grips.json") is not string text || Read(text, out Vector3 mark) is not WeaponHands borrowed)
        {
            return null;
        }

        // Only these two fit everywhere, all others belong to the parts of the other weapon.
        var grips = new Dictionary<string, (HandPose Pose, bool Right)> { ["grip"] = borrowed.m_Grips["grip"] };
        if (model.SupportHand is Vector3 support && borrowed.Support is HandPose left)
        {
            grips["support"] = (left.Shifted(weapon.Slot == 2 ? Vector3.Zero : support - mark), false);
        }

        return new WeaponHands(grips);
    }

    /// <summary>Both hands at a shield, in its space: the left one at the handle, the right one pushes at the edge.</summary>
    public static WeaponHands? LoadShield(ModAssets assets, Weapon weapon, ShieldModel model)
    {
        if (!string.IsNullOrEmpty(weapon.Model) && assets.ReadText(FileOf(weapon.Model)) is string own && Read(own, out _) is WeaponHands hands)
        {
            return hands;
        }

        if (assets.ReadText("base:assets/weapons/shield.grips.json") is not string text || Read(text, out Vector3 mark) is not WeaponHands borrowed || borrowed.Support is not HandPose left)
        {
            return null;
        }

        return new WeaponHands(new()
        {
            ["grip"] = (borrowed.Grip.Shifted(model.Edge - new Vector3(new ShieldInfo().Width / 2, 0, 0)), true),
            ["support"] = (left.Shifted(model.Grip - mark), false),
        });
    }

    private static string FileOf(string model) => model[..^System.IO.Path.GetExtension(model).Length] + ".grips.json";

    private static WeaponHands? Read(string text, out Vector3 mark)
    {
        mark = Vector3.Zero;
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            var grips = new Dictionary<string, (HandPose Pose, bool Right)>();
            foreach (JsonProperty grip in document.RootElement.EnumerateObject())
            {
                Quaternion[] fingers = [.. grip.Value.GetProperty("fingers").EnumerateArray().Select(Turn)];
                if (fingers.Length != HandPose.FingerBones)
                {
                    return null;
                }

                bool right = grip.Value.GetProperty("side").GetString() == "right";
                grips[grip.Name] = (HandPose.Of(new Transform3D(new Basis(Turn(grip.Value.GetProperty("turn"))), Place(grip.Value.GetProperty("at"))), fingers, right), right);
                if (grip.Name == "support" && grip.Value.TryGetProperty("mark", out JsonElement point))
                {
                    mark = Place(point);
                }
            }

            return grips.ContainsKey("grip") ? new WeaponHands(grips) : null;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or FormatException)
        {
            GD.PushWarning($"grips: {exception.Message}");
            return null;
        }
    }

    private static Vector3 Place(JsonElement values) => new(values[0].GetSingle(), values[1].GetSingle(), values[2].GetSingle());

    private static Quaternion Turn(JsonElement values) => new Quaternion(values[0].GetSingle(), values[1].GetSingle(), values[2].GetSingle(), values[3].GetSingle()).Normalized();
}

/// <summary>Bends an arm so that the hand reaches a place.</summary>
public static class ArmBend
{
    /// <summary>An arm is never quite straight.</summary>
    public const float Straight = 0.985f;

    /// <summary>Place of the elbow. If the way is too long, the shoulder comes closer.</summary>
    /// <param name="pole">Where the elbow should point to.</param>
    public static Vector3 Elbow(ref Vector3 shoulder, Vector3 wrist, float upper, float lower, Vector3 pole)
    {
        Vector3 way = wrist - shoulder;
        float far = way.Length();
        float most = (upper + lower) * Straight;
        if (far > most)
        {
            shoulder = wrist - (way / far * most);
            way = wrist - shoulder;
            far = most;
        }

        far = Mathf.Max(far, Mathf.Abs(upper - lower) + 0.02f);
        way = way.Normalized();
        Vector3 side = (pole - (way * pole.Dot(way))).Normalized();
        float along = ((upper * upper) + (far * far) - (lower * lower)) / (2 * far);
        return shoulder + (way * along) + (side * Mathf.Sqrt(Mathf.Max(0, (upper * upper) - (along * along))));
    }

    /// <summary>Shortest turn from one direction to another.</summary>
    public static Quaternion Arc(Vector3 from, Vector3 to)
    {
        from = from.Normalized();
        to = to.Normalized();
        return from.Dot(to) < -0.9999f ? new Quaternion(from.Cross(Mathf.Abs(from.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(), Mathf.Pi) : new Quaternion(from, to);
    }
}
