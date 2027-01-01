using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Everything that is carried, the ammunition of the weapon in the hands, and the money.</summary>
public sealed partial class HudLoadout : HudPart
{
    private const float PartWidth = 900;
    private const float PartHeight = 150;
    private const float Tall = 104;
    private const float Low = 72;
    private const float Gap = 8;
    private const float AmmoWidth = 330;
    private const float MoneyWidth = 190;
    private const float MoneyHeight = 40;
    private const float ActiveWidth = 232;
    private const float IdleWidth = 122;
    private const float GrenadeWidth = 48;
    private const float LowAmmoShare = 0.25f;
    private const int MostBlocks = 30;
    private const float SwitchSpeed = 16;

    private readonly WeaponIcons m_Icons;
    private readonly Label m_Name;
    private readonly Label m_Mode;
    private readonly Label m_Magazine;
    private readonly Label m_Reserve;
    private readonly Label m_Money;

    // 0 to 1, how far each of the four places has grown because it is in the hands.
    private readonly float[] m_Grown = new float[4];
    private readonly List<(Weapon Weapon, bool Active, int Count, bool Next)>[] m_Places = [[], [], [], []];
    private float m_MagazineShare;
    private float m_ReloadShare;
    private int m_MagazineBlocks;
    private Color m_AmmoColor = Colors.White;

    public HudLoadout(WeaponIcons icons)
    {
        m_Icons = icons;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        Place(LayoutPreset.BottomRight, new Vector2(-28 - PartWidth, -28 - PartHeight), new Vector2(PartWidth, PartHeight));
        const float left = PartWidth - AmmoWidth;
        const float top = PartHeight - Tall;
        m_Name = AddText(17, left + 20, top + 7, color: Colors.White);
        m_Mode = AddText(14, left + 20, top + 34, color: Colors.White);
        m_Magazine = AddText(52, PartWidth - 112, top + 29, HorizontalAlignment.Right, Colors.White);
        m_Reserve = AddText(28, PartWidth - 22, top + 51, HorizontalAlignment.Right, HudTheme.Dim);
        m_Money = AddText(24, PartWidth - 18, 3, HorizontalAlignment.Right, HudTheme.Accent);
    }

    /// <summary>Text for the way the weapon fires at the moment. Null shows what the weapon can do by itself.</summary>
    public string? FireMode { get; set; }

    /// <param name="shop">Whether money matters in this mode.</param>
    public void Show(GameClient client, bool shop, double delta)
    {
        PlayerState state = client.State;
        bool changed = false;
        for (int place = 0; place < m_Places.Length; place++)
        {
            List<(Weapon, bool, int, bool)> content = ReadPlace(client, place);
            changed |= !content.SequenceEqual(m_Places[place]);
            m_Places[place] = content;
            float grown = Approach(m_Grown[place], content.Any(entry => entry.Item2) ? 1 : 0, SwitchSpeed, delta);
            changed |= grown != m_Grown[place];
            m_Grown[place] = grown;
        }

        Weapon weapon = client.ActiveWeapon;
        bool shoots = weapon.Magazine > 0 && !weapon.IsGrenade;
        int left = state.Active.Magazine;
        int few = Math.Max(1, (int)MathF.Ceiling(weapon.Magazine * LowAmmoShare));
        bool reloading = state.ReloadTicks > 0;
        m_AmmoColor = left == 0 ? HudTheme.Critical : left <= few && weapon.Magazine > 2 ? HudTheme.Low : HudTheme.Text;
        m_MagazineShare = shoots ? left / (float)weapon.Magazine : 0;
        m_MagazineBlocks = shoots ? Math.Min(MostBlocks, weapon.Magazine) : 0;
        m_ReloadShare = reloading && weapon.ReloadSeconds > 0 ? Math.Clamp(1 - (state.ReloadTicks / (float)WeaponHandling.ReloadTicksOf(weapon, state.Active.Magazine, client.Session.Movement, client.Session.TickRate)), 0, 1) : 0;
        Set(m_Name, Loca.Text(weapon.NameKey), HudTheme.Text);
        Set(m_Mode, reloading ? Loca.Text("game.reloading") : FireMode ?? ModeOf(weapon), reloading ? HudTheme.Accent : HudTheme.Dim);
        Set(m_Magazine, shoots ? $"{left}" : "", m_AmmoColor);
        m_Reserve.Text = shoots ? client.Session.Movement.Ammo != AmmoRule.Usual && !weapon.IsThrown ? "/ ∞" : $"/ {state.Active.Reserve}" : "";
        m_Money.Text = shop ? Loca.Text("game.money", Loca.Number(client.Own.Money)) : "";
        // Silhouettes arrive one after the other during the first seconds.
        int icons = m_Places.Sum(place => place.Count(entry => m_Icons.Of(entry.Weapon) is not null));
        if (changed)
        {
            QueueRedraw();
        }

        Redraw((m_MagazineShare, m_ReloadShare, m_AmmoColor, shop, icons));
    }

    public static string ModeOf(Weapon weapon) => weapon.Class is WeaponClass.Melee or WeaponClass.Grenade ? ""
        : weapon.Burst > 1 ? Loca.Text("hud.mode_burst", weapon.Burst) : Loca.Text(weapon.Automatic ? "hud.mode_auto" : "hud.mode_single");

    /// <summary>The last value marks the grenade the key for a quick throw takes.</summary>
    private static List<(Weapon Weapon, bool Active, int Count, bool Next)> ReadPlace(GameClient client, int place)
    {
        var content = new List<(Weapon, bool, int, bool)>();
        int next = WeaponHandling.GrenadeToThrow(client.State);
        int first = place + 1;
        int last = first == WeaponHandling.FirstGrenadeSlot ? WeaponHandling.LastSlot : first;
        for (int slot = first; slot <= last; slot++)
        {
            WeaponSlot entry = client.State.SlotAt(slot);
            if (!entry.IsEmpty && (first < WeaponHandling.FirstGrenadeSlot || entry.Magazine > 0))
            {
                content.Add((client.Weapons[entry.Weapon], client.State.ActiveSlot == slot, entry.Magazine, slot == next));
            }
        }

        return content;
    }

    public override void _Draw()
    {
        float right = PartWidth;
        var ammo = new Rect2(right - AmmoWidth, PartHeight - Tall, AmmoWidth, Tall);
        DrawPlate(ammo, HudTheme.Opacity);
        DrawRect(new Rect2(ammo.Position, new Vector2(3, 26)), HudTheme.Accent);
        var bar = new Rect2(ammo.Position.X + 20, ammo.End.Y - 16, AmmoWidth - 44, 5);
        if (m_ReloadShare > 0)
        {
            DrawRect(bar, HudTheme.Empty);
            DrawRect(new Rect2(bar.Position, new Vector2(bar.Size.X * m_ReloadShare, bar.Size.Y)), HudTheme.Accent);
        }
        else if (m_MagazineBlocks > 0)
        {
            HudTheme.DrawBlocks(this, bar, m_MagazineBlocks, m_MagazineShare, m_AmmoColor, gap: 2);
        }

        if (m_Money.Text.Length > 0)
        {
            DrawPlate(new Rect2(PartWidth - MoneyWidth, 0, MoneyWidth, MoneyHeight - 2), HudTheme.Opacity);
        }

        // From the right to the left, so that the weapon in the hands can grow without moving the ammunition.
        right -= AmmoWidth + Gap;
        for (int place = m_Places.Length - 1; place >= 0; place--)
        {
            List<(Weapon Weapon, bool Active, int Count, bool Next)> content = m_Places[place];
            if (content.Count == 0)
            {
                continue;
            }

            float grown = m_Grown[place];
            bool grenades = place == m_Places.Length - 1;
            float width = grenades ? 24 + (content.Count * GrenadeWidth) : Mathf.Lerp(IdleWidth, ActiveWidth, grown);
            float height = Mathf.Lerp(Low, Tall, grown);
            var plate = new Rect2(right - width, PartHeight - height, width, height);
            DrawPlate(plate, Mathf.Min(1, HudTheme.Opacity + (grown * 0.1f)));
            if (grown > 0.5f)
            {
                DrawRect(new Rect2(plate.Position, new Vector2(3, 26)), HudTheme.Accent);
            }

            DrawString(HudTheme.Font, new Vector2(plate.Position.X + 10, plate.End.Y - 8), KeyInput.Label(KeyInput.Of(KeyIds.Slots[place])), HorizontalAlignment.Left, width - 14, 14, grown > 0.5f ? HudTheme.Accent : HudTheme.Dim);
            float cell = (width - (grenades ? 20 : 28)) / content.Count;
            for (int i = 0; i < content.Count; i++)
            {
                (Weapon weapon, bool active, int count, bool next) = content[i];
                var area = new Rect2(plate.Position.X + (grenades ? 10 : 14) + (i * cell), plate.Position.Y + 9, cell, height - 34);
                if (m_Icons.Of(weapon) is Texture2D icon)
                {
                    HudTheme.DrawFitted(this, icon, area.GrowIndividual(-3, 0, -3, 0), HudTheme.Text with { A = active ? 1 : 0.7f });
                }

                if (next)
                {
                    DrawString(HudTheme.Font, area.Position + new Vector2(0, 7), KeyInput.Label(KeyInput.Of(KeyIds.ThrowGrenade)), HorizontalAlignment.Right, cell - 2, 13, HudTheme.Accent);
                }

                if (grenades && count > 1)
                {
                    DrawString(HudTheme.Font, new Vector2(area.Position.X, plate.End.Y - 8), $"x{count}", HorizontalAlignment.Center, cell, 14, HudTheme.Text);
                }
            }

            right -= width + Gap;
        }
    }

    private void DrawPlate(Rect2 area, float opacity) => DrawStyleBox(HudTheme.Panel(opacity: opacity), area);
}
