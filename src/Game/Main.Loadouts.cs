using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Sets of weapons and equipment: put together in peace, bought with one key.</summary>
public sealed partial class Main
{
    /// <summary>Names of the keys in the order of the loadouts.</summary>
    private static string[] LoadoutKeys => [.. KeyIds.Loadouts.Select(id => KeyInput.Label(KeyInput.Of(id)))];

    private ModContent LoadoutContent => m_Session?.Client.Content ?? m_Content!;

    private void ShowLoadouts(Action back) => OpenMenu(new MenuPage(
        () => Loca.Text("loadouts.title").ToUpper(),
        () => m_Settings.Loadouts.Select((loadout, i) => new MenuItem(
            Loca.Text("loadouts.entry", LoadoutKeys[i], NamesOf(loadout), PriceOf(loadout)), () => EditLoadout(i, back))).ToList(),
        () =>
        {
            m_Settings.Save();
            back();
        },
        null,
        () => Loca.Text("loadouts.note")));

    /// <summary>For the pictures of the automatic tour.</summary>
    public void EditFirstLoadout() => EditLoadout(0, ShowMainMenu);

    private void EditLoadout(int number, Action back, int column = 0)
    {
        List<string> loadout = m_Settings.Loadouts[number];
        List<(string Key, WeaponClass? Class)> columns = [.. m_WeaponClasses.Select(entry => (entry.Key, (WeaponClass?)entry.Class)), ("shop.grenades", WeaponClass.Grenade), ("shop.equipment", null)];
        List<MenuItem> Column(WeaponClass? weaponClass)
        {
            ModContent content = LoadoutContent;
            IEnumerable<(string Id, string Name, int Price, MenuPreview Preview, int Position)> all = weaponClass is WeaponClass wanted
                ? content.Weapons.All.Where(weapon => IsIn(weapon, wanted) && weapon is { Party: false, Price: > 0 }).Select(weapon => (weapon.Id, Loca.Text(weapon.NameKey), weapon.Price, PreviewOf(weapon), weapon.MenuPosition))
                : content.Items.Where(item => item.MenuPosition > 0).Select(item => (item.Id, Loca.Text(item.NameKey), item.Price, PreviewOf(item), item.MenuPosition));
            return all.OrderBy(entry => entry.Position).Select(entry =>
            {
                int count = loadout.Count(id => id == entry.Id);
                bool chosen = count > 0;
                string price = Loca.Text("game.money", Loca.Number(entry.Price));
                return new MenuItem(count > 1 ? Loca.Text("grenades.count", entry.Name, count) : chosen ? Loca.Text("weapons.chosen", entry.Name) : entry.Name, () => Loadouts.Toggle(loadout, entry.Id, content.Weapons, content.Items), entry.Preview with { Title = $"{entry.Name}   {price}" })
                {
                    Tile = new MenuTile(entry.Name, count > 1 ? $"{count}x   {price}" : price, chosen ? TileState.Chosen : TileState.Ready, IconOf(entry.Id)),
                };
            }).ToList();
        }

        OpenMenu(new MenuPage(
            () => Loca.Text("loadouts.edit", LoadoutKeys[number], PriceOf(loadout)),
            () => column == 0 ? columns.Select((entry, i) => new MenuItem(Loca.Text(entry.Key), () => EditLoadout(number, back, i + 1))).ToList() : Column(columns[column - 1].Class),
            column == 0 ? () => ShowLoadouts(back) : () => EditLoadout(number, back),
            null,
            () => $"{NamesOf(loadout)}\n{Loca.Text("loadouts.edit_note")}")
        {
            Grid = () => new MenuGridContent(
                columns.Select(entry => new MenuColumn(ShortNameOf(entry.Key), Column(entry.Class))).ToList(), column, "",
                [new MenuItem(Loca.Text("loadouts.clear"), loadout.Clear), new MenuItem(Loca.Text("loadouts.done"), () => ShowLoadouts(back))], []),
        });
    }

    /// <summary>The loadouts below the shop.</summary>
    private List<MenuItem> BuildLoadoutTiles() => m_Settings.Loadouts.Select((stored, i) =>
    {
        List<string> loadout = ForOwnSide(stored);
        int price = Loadouts.PriceOf(loadout, LoadoutContent.Weapons, LoadoutContent.Items);
        bool empty = loadout.Count == 0;
        bool rich = !Mode.Shop || m_Session!.Client.Own.Money >= price;
        string names = empty ? Loca.Text("loadouts.empty") : NamesOf(loadout);
        return new MenuItem(names, empty ? null : () =>
        {
            CloseMenu();
            UseLoadout(i);
        }, new MenuPreview($"loadout {i}", LoadoutKeys[i]) { Text = names.Replace(", ", "\n"), Warning = rich ? "" : Loca.Text("loadouts.part") })
        {
            Tile = new MenuTile(names, Mode.Shop && !empty ? PriceOf(loadout) : "", empty ? TileState.Blocked : rich ? TileState.Ready : TileState.TooExpensive),
        };
    }).ToList();

    private List<string> ForOwnSide(List<string> loadout) => m_Session?.Client is GameClient client
        ? Loadouts.ForSide(loadout, client.Weapons, weapon => ModeText.IsOfOtherSide(weapon, client)) : loadout;

    private string NamesOf(List<string> loadout)
    {
        ModContent content = LoadoutContent;
        IEnumerable<string> names = loadout.Select(id => content.Weapons.All.FirstOrDefault(weapon => weapon.Id == id)?.NameKey ?? content.Items.FirstOrDefault(item => item.Id == id)?.NameKey)
            .OfType<string>().Select(key => Loca.Text(key));
        string text = string.Join(", ", names.GroupBy(name => name).Select(same => same.Count() > 1 ? Loca.Text("grenades.count", same.Key, same.Count()) : same.Key));
        return text.Length == 0 ? Loca.Text("loadouts.empty") : text;
    }

    private string PriceOf(List<string> loadout) => Loca.Text("game.money", Loca.Number(Loadouts.PriceOf(loadout, LoadoutContent.Weapons, LoadoutContent.Items)));

    /// <summary>Buys as much of a loadout as possible and says what is missing.</summary>
    private void UseLoadout(int number)
    {
        GameClient client = m_Session!.Client;
        List<string> loadout = ForOwnSide(m_Settings.Loadouts[number]);
        if (loadout.Count == 0)
        {
            m_Session.Hud.ShowNotice(Loca.Text("loadouts.none", LoadoutKeys[number]));
            return;
        }

        if (!Mode.Shop)
        {
            // Weapons are free here, so only what goes into the hands counts.
            foreach (Weapon weapon in client.Weapons.All.Where(weapon => loadout.Contains(weapon.Id) && !weapon.IsGrenade && !client.BannedWeapons.Contains(client.Weapons.NumberOf(weapon.Id))).OrderByDescending(weapon => weapon.Slot))
            {
                m_Session.ChooseWeapon(client.Weapons.NumberOf(weapon.Id));
            }

            // The first one of the list matters most, and the last wish is the most important one.
            foreach (Weapon grenade in Enumerable.Reverse(loadout).Select(id => client.Weapons.All.FirstOrDefault(weapon => weapon.Id == id)).OfType<Weapon>().Where(weapon => weapon.IsGrenade && client.StartGrenades > 0))
            {
                m_Session.WishGrenade(grenade);
            }

            m_Settings.Save();
            return;
        }

        LoadoutOrder order = Loadouts.Order(loadout, client.Weapons, client.Content.Items, client.State, client.Own, client.BannedWeapons, weapon => ModeText.IsOfOtherSide(weapon, client));
        foreach (string id in order.Buy)
        {
            Buy(id);
        }

        if (order.Skipped.Count > 0)
        {
            // Outside of the shop there is one reason for everything.
            string text = order.Buy.Count == 0 && order.Skipped.All(entry => entry.Reason == order.Skipped[0].Reason) ? Loca.Text(order.Skipped[0].Reason)
                : Loca.Text("loadouts.skipped", NamesOf(order.Skipped.Select(entry => entry.Id).ToList()));
            m_Session.Hud.ShowNotice(text);
        }
    }
}
