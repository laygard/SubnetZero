using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Choosing or buying weapons and changing the team, while the game goes on.</summary>
public sealed partial class Main
{
    /// <summary>Choosing weapons freely or buying them, with the same digits in both cases.</summary>
    public void ShowWeaponMenu() => OpenMenu(
        new MenuPage(
            () => Mode.Shop ? Loca.Text("shop.title", Loca.Number(m_Session!.Client.Own.Money)) : Loca.Text("weapons.title"),
            () =>
            {
                List<MenuItem> items = m_WeaponClasses.Select(entry => new MenuItem(
                    Loca.Text(entry.Key), HasMenuEntries(entry.Class) ? () => ShowWeaponClass(entry.Key, entry.Class) : null)).ToList();
                if (Mode.Shop)
                {
                    items.Add(new MenuItem(Loca.Text("shop.grenades"), HasMenuEntries(WeaponClass.Grenade) ? () => ShowWeaponClass("shop.grenades", WeaponClass.Grenade) : null));
                    items.Add(new MenuItem(Loca.Text("shop.equipment"), ShowEquipment));
                }
                else if (m_Session!.Client.StartGrenades > 0)
                {
                    items.Add(new MenuItem(Loca.Text("shop.grenades"), () => ShowWeaponClass("shop.grenades", WeaponClass.Grenade)));
                }

                return items;
            },
            CloseMenu,
            () => Loca.Text("common.close"),
            () => $"{(!Mode.Shop ? Loca.Text("weapons.note") : Loca.Text(m_Session!.Client.Own.ShopOpen ? "shop.note" : "shop.closed"))}\n\n{Loca.Text("menu.mouse_free")}",
            () => PreviewOf(m_Session!.Client.ActiveWeapon)) { Grid = () => BuildShopGrid(0) },
        sideMenu: true, mouse: true);

    /// <summary>All classes next to each other. The columns have the digits of the list.</summary>
    private MenuGridContent BuildShopGrid(int selected)
    {
        List<MenuColumn> columns = m_WeaponClasses.Select(entry => new MenuColumn(ShortNameOf(entry.Key), BuildClass(entry.Class))).ToList();
        if (Mode.Shop)
        {
            columns.Add(new MenuColumn(Loca.Text("shop.grenades"), BuildClass(WeaponClass.Grenade)));
            columns.Add(new MenuColumn(Loca.Text("shop.equipment"), BuildEquipment()));
        }
        else if (m_Session!.Client.StartGrenades > 0)
        {
            columns.Add(new MenuColumn(Loca.Text("shop.grenades"), BuildClass(WeaponClass.Grenade)));
        }

        return new MenuGridContent(columns, selected, Loca.Text("loadouts.title"), BuildLoadoutTiles(), LoadoutKeys);
    }

    public void ShowWeaponClass(string titleKey, WeaponClass weaponClass)
    {
        int column = weaponClass == WeaponClass.Grenade ? m_WeaponClasses.Length + 1 : Array.FindIndex(m_WeaponClasses, entry => entry.Class == weaponClass) + 1;
        OpenMenu(
            new MenuPage(
                () => Mode.Shop ? Loca.Text("shop.class_title", Loca.Text(titleKey).ToUpper(), Loca.Number(m_Session!.Client.Own.Money)) : Loca.Text(titleKey).ToUpper(),
                () => BuildClass(weaponClass),
                ShowWeaponMenu,
                Note: () => weaponClass == WeaponClass.Grenade && !Mode.Shop ? Loca.Text("grenades.note", m_Session!.Client.StartGrenades) : Loca.Text("shop.grid_note")) { Grid = () => BuildShopGrid(column) },
            sideMenu: true, mouse: true);
    }

    /// <summary>The columns are narrow.</summary>
    private static string ShortNameOf(string key) => Loca.Text(key switch
    {
        "weapons.smgs" => "column.smgs",
        "weapons.snipers" => "column.snipers",
        "weapons.machine_guns" => "column.machine_guns",
        "weapons.special" => "column.special",
        _ => key,
    });

    private List<MenuItem> BuildClass(WeaponClass weaponClass)
    {
        List<Weapon> all = m_Session!.Client.Weapons.All.Where(weapon => IsIn(weapon, weaponClass) && (!Mode.Shop || (!weapon.Party && weapon.Price > 0))).ToList();
        if (all.Count == 0)
        {
            return [];
        }

        List<Weapon?> places = Enumerable.Range(1, all.Max(weapon => weapon.MenuPosition)).Select(position => all.FirstOrDefault(weapon => weapon.MenuPosition == position)).ToList();
        // Two mods may have chosen the same digit.
        return places.Concat(all.Except(places)).Select(WeaponItem).ToList();
    }

    private List<MenuItem> BuildEquipment() => m_Session!.Client.Content.Items.Where(item => item.MenuPosition > 0).OrderBy(item => item.MenuPosition)
        .Select(item => PricedItem(item.Id, Loca.Text(item.NameKey), item.Price, ShopAdvice.Problem(item, m_Session.Client.Own), PreviewOf(item))).ToList();

    private static MenuPreview PreviewOf(ItemInfo item) => new(item.Id, Loca.Text(item.NameKey))
    {
        Text = Loca.Text(item.Helmet ? "about.vest_helmet" : item.Armor > 0 ? "about.vest" : "about.item"),
    };

    private void ShowEquipment() => OpenMenu(
        new MenuPage(
            () => Loca.Text("shop.class_title", Loca.Text("shop.equipment").ToUpper(), Loca.Number(m_Session!.Client.Own.Money)),
            BuildEquipment,
            ShowWeaponMenu,
            Note: () => Loca.Text("shop.grid_note")) { Grid = () => BuildShopGrid(m_WeaponClasses.Length + 2) },
        sideMenu: true, mouse: true);

    private bool HasMenuEntries(WeaponClass weaponClass) =>
        m_Session!.Client.Weapons.All.Any(weapon => IsIn(weapon, weaponClass) && (!Mode.Shop || weapon.Price > 0));

    /// <param name="problem">Key of the reason why it cannot be bought, or null.</param>
    private MenuItem PricedItem(string id, string name, int price, string? problem, MenuPreview preview)
    {
        // What somebody has already can still be chosen. The server knows best and answers.
        bool possible = problem is null or "shop.owned" or "shop.full";
        preview = preview with
        {
            Title = $"{name}   {Loca.Text("game.money", Loca.Number(price))}",
            Warning = problem is null ? "" : Loca.Text(problem),
        };
        (TileState state, string detail) = problem switch
        {
            null => (TileState.Ready, Loca.Text("game.money", Loca.Number(price))),
            "shop.owned" => (TileState.Chosen, Loca.Text("tile.owned")),
            "shop.full" => (TileState.Blocked, Loca.Text("tile.full")),
            "shop.other_side" => (TileState.Blocked, Loca.Text("tile.other_side")),
            "shop.banned" => (TileState.Blocked, Loca.Text("tile.banned")),
            "shop.no_money" => (TileState.TooExpensive, Loca.Text("game.money", Loca.Number(price))),
            _ => (TileState.Blocked, Loca.Text("game.money", Loca.Number(price))),
        };
        return new MenuItem(Loca.Text("shop.entry", name, Loca.Number(price)), possible ? () =>
        {
            if (problem == "shop.owned" && m_Session!.Hold(id))
            {
                // It is there already, so take it into the hands.
                CloseMenu();
                return;
            }

            Buy(id);
            CloseMenu();
        } : null, preview)
        {
            Tile = new MenuTile(name, detail, state, IconOf(id)),
        };
    }

    private Func<Texture2D?>? IconOf(string id)
    {
        WeaponIcons icons = m_Session?.Hud.Icons ?? m_Icons;
        WeaponCatalog weapons = m_Session?.Client.Weapons ?? m_Content!.Weapons;
        return weapons.All.FirstOrDefault(weapon => weapon.Id == id) is Weapon weapon ? () => icons.Of(weapon)
            : (m_Session?.Client.Content ?? m_Content!).Items.FirstOrDefault(item => item.Id == id) is ItemInfo item ? () => icons.Of(item) : null;
    }

    /// <summary>The model of a weapon with its values.</summary>
    private MenuPreview PreviewOf(Weapon weapon)
    {
        GameSession? session = m_Session;
        return new MenuPreview(weapon.Id, Loca.Text(weapon.NameKey))
        {
            Model = () => session is null ? m_MenuAssets?.CreateModel(weapon.Model) : session.CreateWeaponModel(weapon),
            Facts = WeaponFacts.Of(weapon, (float)(session?.Client.Session.Match?.ValueOf("explosion_radius") ?? 100) / 100),
            Text = weapon.Shield is null ? HudLoadout.ModeOf(weapon) : Loca.Text("facts.shield"),
        };
    }

    private void Buy(string id)
    {
        GameClient client = m_Session!.Client;
        // Everything bought in the same life belongs together and can be repeated with one key.
        if (m_BoughtInLife != client.Life)
        {
            m_BoughtInLife = client.Life;
            m_Bought.Clear();
        }

        m_Bought.Add(id);
        client.Buy(id);
    }

    private void BuyAgain()
    {
        foreach (string id in m_Bought.ToList())
        {
            m_Session!.Client.Buy(id);
        }
    }

    private void BuyProtection()
    {
        ItemInfo? best = m_Session!.Client.Content.Items.Where(item => item.Armor > 0 && item.MenuPosition > 0 && item.Price <= m_Session.Client.Own.Money)
            .OrderByDescending(item => item.Price).FirstOrDefault();
        if (best is not null)
        {
            m_Session.Client.Buy(best.Id);
        }
    }

    public void ShowTeamMenu() => OpenMenu(
        new MenuPage(
            () => Loca.Text("team.title"),
            () => new[] { "team.auto", "team.blue", "team.red" }.Select((key, team) => new MenuItem(
                team != 0 && m_Session?.Client.Team == team ? Loca.Text("team.current", Loca.Text(key)) : Loca.Text(key),
                () =>
                {
                    m_Session!.Client.WantedTeam = (byte)team;
                    CloseMenu();
                })).ToList(),
            CloseMenu,
            () => Loca.Text("common.close"),
            () => $"{Loca.Text("team.note")}\n\n{Loca.Text("menu.mouse_free")}"),
        sideMenu: true, mouse: true);

    private MenuItem WeaponItem(Weapon? weapon)
    {
        if (weapon is null || m_Session is null)
        {
            return new MenuItem("-", null) { Tile = new MenuTile("", "", TileState.Blocked) };
        }

        GameClient client = m_Session.Client;
        byte number = client.Weapons.NumberOf(weapon.Id);
        string name = Loca.Text(weapon.NameKey);
        if (client.BannedWeapons.Contains(number))
        {
            return new MenuItem(Loca.Text("weapons.banned", name), null, PreviewOf(weapon) with { Warning = Loca.Text("shop.banned") })
            {
                Tile = new MenuTile(name, Loca.Text("tile.banned"), TileState.Blocked, IconOf(weapon.Id)),
            };
        }

        if (Mode.Shop)
        {
            string? problem = ShopAdvice.Problem(weapon, client.Weapons, client.State, client.Own, client.BannedWeapons, ModeText.IsOfOtherSide(weapon, client));
            return weapon.Price > 0 ? PricedItem(weapon.Id, name, weapon.Price, problem, PreviewOf(weapon)) : new MenuItem(name, null, PreviewOf(weapon));
        }

        if (weapon.IsGrenade)
        {
            // The menu stays open, because most people want more than one.
            int count = GrenadeSet.Choose(m_Session.WishedGrenades(), client.StartGrenades, client.Weapons, client.BannedWeapons).Count(other => other == number);
            return new MenuItem(count > 0 ? Loca.Text("grenades.count", name, count) : name, () =>
            {
                m_Session.WishGrenade(weapon);
                m_Settings.Save();
            }, PreviewOf(weapon))
            {
                Tile = new MenuTile(name, count > 0 ? $"{count}x" : "", count > 0 ? TileState.Chosen : TileState.Ready, IconOf(weapon.Id)),
            };
        }

        bool chosen = client.State.Primary.Weapon == number || client.State.Secondary.Weapon == number || client.State.Melee.Weapon == number;
        return new MenuItem(chosen ? Loca.Text("weapons.chosen", name) : name, () =>
        {
            m_Session.ChooseWeapon(number);
            m_Settings.Save();
            CloseMenu();
        }, PreviewOf(weapon))
        {
            Tile = new MenuTile(name, chosen ? Loca.Text("tile.chosen") : "", chosen ? TileState.Chosen : TileState.Ready, IconOf(weapon.Id)),
        };
    }
}
