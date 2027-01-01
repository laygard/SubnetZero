using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;
using Vector3 = System.Numerics.Vector3;

namespace SubnetZero.Game;

/// <summary>Hosts a match in the arena, fills it with simulated players and shows weapons and menus one after the other.</summary>
internal sealed partial class Tour(Main main, bool isShort, string role)
{
    private const int Extras = 9;

    /// <summary>Views of the maps that have no tour of their own. The role is the name of the map.</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, Godot.Vector3 From, Godot.Vector3 To)[]> MapViews = new Dictionary<string, (string, Godot.Vector3, Godot.Vector3)[]>
    {
        ["freibad"] =
        [
            ("overview", new(24, 17, 24), new(-1, -2, -2)),
            ("pool", new(-11.4f, 1.65f, 8), new(5, 0.2f, -6)),
            ("rings", new(-0.4f, 1.65f, 3.2f), new(-1.6f, -0.3f, -3)),
            ("kiosk", new(6.5f, 1.65f, 4.4f), new(14, 1.4f, 12)),
            ("street", new(-15, 1.65f, -12.5f), new(-23, 1.2f, -25)),
            ("meadow", new(2, 1.65f, 14), new(6, 1.2f, 30)),
            ("cubicles", new(-17.3f, 1.65f, 7.4f), new(-19.6f, 1.2f, -6)),
            ("lawn", new(-1.6f, 1.0f, 13.2f), new(-3.4f, 0.2f, 16.6f)),
            ("tree", new(3.6f, 1.65f, 11.4f), new(8, 4.2f, 17)),
            ("hedge", new(-15.2f, 1.65f, 13.4f), new(-20.5f, 0.7f, 17.6f)),
            ("menu", new(-11.4f, 1.65f, 8), new(5, 0.2f, -6)),
        ],
        ["karawanserei"] =
        [
            ("overview", new(34, 30, 44), new(-4, 0, -2)),
            ("bazaar", new(26.5f, 1.65f, -1.5f), new(5, 1.8f, -1)),
            ("cistern", new(-5.2f, 1.65f, 10.8f), new(-12, 0.2f, 20)),
            ("road", new(33, 1.65f, -1), new(44, 1.5f, -6)),
            ("river", new(16, 1.65f, 13.6f), new(21, 0.6f, 30)),
            ("portal", new(-1.6f, 1.65f, 0.6f), new(-5.6f, 2.9f, -8)),
            ("tractor", new(-23.6f, 1.8f, -25.6f), new(-26.9f, 0.8f, -28.3f)),
            ("lorry", new(32.6f, 1.65f, -11.4f), new(37.2f, 1.2f, -16.6f)),
            ("lorry-back", new(34.2f, 1.65f, -24), new(37.4f, 1.2f, -17.4f)),
            ("teahouse", new(12.9f, 1.65f, 8), new(17.6f, 0.9f, 3.6f)),
            ("pottery", new(1, 0.65f, 23.6f), new(5, -0.4f, 19)),
            ("stable", new(7, 1.65f, -9), new(4.6f, 0.9f, -19)),
            ("mill", new(-20.4f, 1.65f, 1.7f), new(-15.5f, 1.1f, 6)),
            ("mill-loom", new(-12.7f, 1.65f, 2.2f), new(-17, 1, 6)),
            ("mill-door", new(-15.6f, 1.65f, 12.2f), new(-14, 1.2f, 6)),
            ("store", new(19.3f, 1.65f, -21.2f), new(15.6f, 1.1f, -15)),
            ("store-rack", new(14.8f, 1.65f, -9.9f), new(19, 1.1f, -14)),
            ("store-window", new(9.8f, 1.65f, -15.6f), new(14.4f, 1.4f, -17.6f)),
            ("menu", new(-1.6f, 1.65f, 0.6f), new(-5.6f, 2.9f, -8)),
        ],
        ["wadi"] =
        [
            ("overview", new(30, 28, 46), new(-3, 0, 0)),
            ("street", new(-26, 1.65f, -2.5f), new(0, 1.8f, -1.5f)),
            ("river", new(14, 0.45f, 30), new(-20, 0.7f, 26.5f)),
            ("terrace", new(9.4f, 2.85f, 17.2f), new(15, 2.2f, 8)),
            ("courtyard", new(20, 1.65f, -15.4f), new(10, 1.3f, -25)),
            ("cellar", new(-22.8f, -0.15f, -23.2f), new(-12, -0.7f, -24)),
            ("cellar-shelf", new(-17.2f, -0.15f, -22.2f), new(-13.4f, -1.2f, -26.4f)),
            ("road", new(-31, 1.65f, 4), new(-42, 1, -4)),
            ("houses", new(-20, 7, -26), new(-14, 4, -48)),
            ("fence", new(-34.6f, 1.6f, -15.4f), new(-38.2f, 0.7f, -17.6f)),
            ("wreck", new(-36.6f, 1.75f, -20.6f), new(-33, 0.6f, -23.6f)),
            ("moped", new(-8.4f, 1.45f, 3.2f), new(-6.6f, 0.5f, 5.1f)),
            ("dyer", new(-6.3f, 1.65f, 6.6f), new(-10.5f, 1.1f, 12)),
            ("dyer-pool", new(-11.8f, 1.65f, 13.1f), new(-7.5f, 0.8f, 18)),
            ("dyer-back", new(-6.2f, 1.65f, 19.3f), new(-11.6f, 1.3f, 14)),
            ("dyer-door", new(-14.2f, 1.65f, 12.6f), new(-12, 1.2f, 16.8f)),
            ("menu", new(24, 2, -3), new(2, 2.4f, -4)),
        ],
        ["pegelturm"] =
        [
            ("overview", new(46, 47, 62), new(0, 22, 4)),
            ("bottom", new(-16.4f, 1.65f, 6), new(2, 3.2f, -6)),
            ("pumps", new(-15.8f, 6.65f, -6.6f), new(-6, 5.6f, -15)),
            ("shaft", new(9, 11.65f, 6.4f), new(-4, 9, -5)),
            ("filters", new(4.6f, 11.65f, -7), new(14, 11, -14)),
            ("control", new(-14.6f, 16.65f, -7.4f), new(-6, 16, -15)),
            ("crane", new(-8.8f, 21.65f, 5.2f), new(3, 21.6f, -3)),
            ("roof", new(15.4f, 26.65f, 14), new(-3, 27, -3)),
            ("workshop", new(9.1f, 6.65f, -10.4f), new(14.6f, 5.7f, -16.4f)),
            ("laboratory", new(-9.2f, 11.65f, -9.6f), new(-15.4f, 10.7f, -16)),
            ("office", new(9.1f, 16.65f, -9.4f), new(15.2f, 15.7f, -16)),
            ("quarters", new(-9.3f, 21.65f, -13), new(-15.4f, 20.7f, -15)),
            ("menu", new(9, 11.65f, 6.4f), new(-4, 9, -5)),
        ],
        ["range"] =
        [
            ("menu", new(-10, 1.6f, 36.4f), new(-6, 1.35f, 10)),
        ],
        ["testhall"] =
        [
            ("menu", new(8.6f, 1.9f, -2.2f), new(-1, 1.2f, -12)),
            ("lockers", new(5.5f, 1.65f, -5.5f), new(0, 1.4f, -12)),
        ],
        ["skigebiet"] =
        [
            ("overview", new(-20, 24, 50), new(2, 5, -6)),
            ("valley", new(-9, 1.65f, 30), new(8, 4, 8)),
            ("piste", new(-34, 6.45f, -24), new(-33, 1, 10)),
            ("fire", new(-16.4f, 3.65f, -0.6f), new(-24, 2.8f, -5.4f)),
            ("hall", new(-18.8f, 6.45f, -10.4f), new(-10, 3.2f, 4)),
            ("reception", new(-20.6f, 3.65f, 0.6f), new(-12, 3, 6.4f)),
            ("bridge", new(-6, 6.45f, -24), new(-20, 4, -12)),
            ("station", new(6.6f, 3.65f, 4.8f), new(-1, 3, -6)),
            ("changing", new(26, 3.65f, -10.4f), new(19, 3, -21)),
            ("bath", new(13, 3.65f, 9), new(32, 2.6f, -6)),
            ("forest", new(37, 3.65f, 8), new(37, 5, -24)),
            ("summit", new(0, 6.45f, -23), new(-8, 10, -60)),
        ],
        ["flugzeughalle"] =
        [
            ("overview", new(-19.6f, 8.6f, 6.4f), new(6, 2.4f, -3)),
            ("wing", new(6.2f, 4.45f, -12), new(-8, 3.6f, -2)),
            ("cabin", new(-14, 4.45f, 0), new(14, 3.9f, 0)),
            ("below", new(-17.5f, 1.65f, 1.6f), new(4, 1.6f, -1)),
            ("nose", new(19.6f, 1.65f, -9), new(9, 4.2f, 0)),
            ("workshop", new(12.6f, 1.65f, 20.6f), new(-2, 1.2f, 13)),
            ("engine", new(-9.4f, 1.65f, -12), new(-3, 1.4f, -7.4f)),
            ("paint", new(-11.4f, 1.65f, 20), new(-18, 1.2f, 11)),
            ("store", new(12, 1.65f, -17.4f), new(-6, 1.3f, -20)),
            ("start", new(-28.6f, 1.65f, 9), new(-20, 3, -6)),
        ],
        ["uboot"] =
        [
            ("hall", new(-15.2f, 4.85f, 3.4f), new(-27, 4.6f, -1.5f)),
            ("overview", new(0.5f, 5.2f, 0.3f), new(-28, 5.4f, -0.4f)),
            ("hall-below", new(-1.2f, 1.65f, 1.4f), new(-20, 3.2f, -0.6f)),
            ("control", new(16.9f, 4.85f, -1.8f), new(6, 4.3f, 1.4f)),
            ("reactor", new(8.6f, 1.65f, 7.4f), new(18, 1.7f, -1)),
            ("torpedoes", new(-36.4f, 1.65f, 5.6f), new(-45, 1.7f, -1)),
            ("turbines", new(33.4f, 4.6f, 0.2f), new(26, 2.6f, 5)),
            ("turbines-low", new(33.6f, 1.65f, 2.2f), new(25, 2.2f, 4.6f)),
            ("mess", new(-18.6f, 4.85f, -10.6f), new(-28, 4.0f, -11)),
            ("pool", new(-5, 4.85f, 9.2f), new(-16, 3.6f, 11.6f)),
            ("bunks", new(-16.2f, 1.65f, 10.6f), new(-26, 1.2f, 10.6f)),
            ("captain", new(10.8f, 8.05f, -1.4f), new(3, 7, -6)),
            ("tower", new(21.4f, 11.25f, -1.6f), new(10, 10.4f, 0)),
            ("engine", new(36.1f, 4.85f, -0.3f), new(44, 4.3f, 1.2f)),
            ("tubes", new(-36.2f, 1.65f, 0.6f), new(-45, 1.8f, -0.8f)),
            ("helm", new(8.7f, 5.0f, 1.3f), new(6, 4.0f, -2.6f)),
            ("scopes", new(14.3f, 4.85f, -1.6f), new(8, 4.3f, 1.2f)),
            ("plotting", new(8.6f, 4.85f, 6.6f), new(17, 4.2f, -3)),
            ("engine-side", new(43.4f, 4.85f, 4.9f), new(36, 4.2f, 3.6f)),
        ],
        ["freight_yard"] =
        [
            ("overview", new(33, 28, 46), new(-3, 0, -2)),
            ("ramp", new(23.4f, 1.65f, 0.6f), new(28.6f, 2.2f, -14)),
            ("tracks", new(32.7f, 1.65f, 28), new(30.4f, 2, 0)),
            ("yard", new(9.8f, 1.65f, 17.6f), new(-6, 2.2f, -4)),
            ("hatch", new(-10.6f, 1.65f, -6.4f), new(-15, 1.9f, -6.7f)),
            ("panes", new(20.6f, 3.3f, 16.9f), new(19, 2.9f, 18.3f)),
            ("store", new(-17.6f, 1.65f, -18.4f), new(-33, 2, -7)),
            ("packing", new(-34.4f, 1.65f, 19), new(-20, 2.2f, 14)),
            ("signalbox", new(0.8f, 4.45f, 4), new(-7, 3.8f, -9)),
            ("office", new(13, 1.65f, -7.6f), new(17.4f, 0.9f, -0.6f)),
            ("break-room", new(17.6f, 1.65f, -10), new(14, 0.8f, -17)),
            ("street", new(-20, 5.5f, -31), new(-18, 2, -50)),
            ("houses", new(-39, 4, 6), new(-60, 4, -10)),
            ("fence", new(30.6f, 1.65f, 26.5f), new(33, 1.2f, 32.4f)),
            ("menu", new(34, 3, 8), new(24, 2, -12)),
        ],
        ["borgo"] =
        [
            ("overview", new(30, 28, 46), new(-3, 0, -2)),
            ("church", new(-20, 4.85f, -6.4f), new(-31, 6.4f, -17)),
            ("market", new(-29.6f, 1.65f, 25), new(-29, 4, 8)),
            ("stall", new(-29.8f, 1.6f, 21.6f), new(-27.8f, 1.1f, 20)),
            ("well", new(-3.6f, 3.25f, 3.2f), new(5, 3, -6)),
            ("palace", new(16.4f, 3.25f, 0.6f), new(28, 3.6f, -16)),
            ("cellar", new(22.6f, 1.65f, 10.8f), new(31.4f, 1, 4.6f)),
            ("cellar-rack", new(29.8f, 1.65f, 9.6f), new(24.6f, 1, 11.4f)),
            ("cellar-door", new(29.7f, 1.65f, 9.8f), new(29.4f, 1.6f, 14)),
            ("edge", new(-6.6f, 1.65f, 28.6f), new(-8.4f, 1.0f, 33)),
            ("edge-west", new(-17, 1.65f, 28.4f), new(-14.9f, 1.0f, 33)),
            ("loggia", new(-14.9f, 8.05f, -11.7f), new(-22, 6.2f, -12)),
            ("loggia-south", new(-16, 8.05f, -8.6f), new(-15.8f, 7.5f, -4.5f)),
            ("loggia-table", new(-16.6f, 8.05f, -19.2f), new(-15.6f, 5.8f, -21.4f)),
            ("gallery", new(18.4f, 6.45f, -18.6f), new(31, 5.4f, -18)),
            ("gallery-lane", new(19, 4.85f, -26.5f), new(19, 5.2f, -19)),
            ("courtyard", new(18.2f, 3.25f, -1.4f), new(29, 5, -14)),
            ("passage-west", new(-4.6f, 3.25f, 9), new(-14, 3.1f, 10.1f)),
            ("passage", new(8.6f, 3.25f, 9), new(16, 3.1f, 10.1f)),
            ("parlour", new(23.6f, 6.45f, 12.6f), new(29.6f, 5.7f, 6.6f)),
            ("parlour-stairs", new(19.6f, 5.6f, 12.9f), new(26, 5.2f, 11)),
            ("parlour-corner", new(27.4f, 6.45f, 5.4f), new(32.6f, 5.6f, 9.4f)),
            ("valley", new(6, 1.65f, 23), new(-18, 1, 36)),
            ("houses", new(-12, 12, -20), new(-6, 9, -52)),
            ("menu", new(-20, 4.85f, -6.4f), new(-31, 6.4f, -17)),
        ],
        ["power_plant"] =
        [
            ("overview", new(30, 26, 40), new(-3, 0, -4)),
            ("site-a", new(17.5f, 4.4f, -4), new(27, 0.6f, -14)),
            ("site-b", new(-17, 5, -3), new(-29, 0, -15)),
            ("fence", new(12, 1.65f, 26.5f), new(15.5f, 1.2f, 33)),
            ("middle", new(-10.5f, 2.2f, 17), new(-3, 1, -6)),
            ("van", new(26.2f, 1.7f, 21.5f), new(21.3f, 0.9f, 17.2f)),
            ("compact", new(-19.6f, 1.6f, -9.2f), new(-16.2f, 0.7f, -12.4f)),
            ("pickup", new(19.6f, 1.7f, -18.2f), new(16.2f, 0.7f, -14.1f)),
            ("truck", new(16.8f, 2.0f, -3.2f), new(22.2f, 1.1f, 1.6f)),
            ("forklift", new(-4.9f, 1.7f, -16.9f), new(-8.2f, 0.95f, -14.2f)),
            ("wreck", new(-36.6f, 1.75f, 9.9f), new(-33.4f, 0.6f, 13.2f)),
            ("compact-red", new(-9.6f, 1.6f, -3.0f), new(-6.2f, 0.7f, 0.4f)),
            ("hall-end", new(-14.8f, 1.65f, 3.7f), new(-19, 1.3f, 7.4f)),
            ("hall", new(-15.2f, 1.65f, 15), new(-27, 2.2f, 5)),
            ("gallery", new(-26.6f, 4.4f, 7.4f), new(-28.2f, 3.9f, 0)),
            ("boilers", new(28.8f, 1.65f, 14.6f), new(17, 2.2f, 6)),
            ("control-below", new(3.9f, 1.65f, 7.2f), new(-2, 1.2f, -2.4f)),
            ("control-above", new(-2.4f, 4.25f, 7.2f), new(4, 3.7f, -2)),
            ("hall-door", new(-8, 1.65f, 5.6f), new(-15, 1.7f, 3.6f)),
            ("street", new(-14, 5.5f, 29), new(-20, 2.5f, 48)),
            ("car-park", new(20, 5.5f, 31), new(25, 0.8f, 53)),
            ("container", new(35.5f, 1.9f, 23.5f), new(40.5f, 0.8f, 25.4f)),
            ("menu", new(-4, 2.6f, 26), new(-9, 6, -10)),
        ],
        ["arena"] =
        [
            ("overview", new(16, 11, 22), new(-3, 0, -4)),
            ("gate", new(0, 1.65f, 6), new(0, 2.4f, -24)),
            ("road", new(8, 5.5f, -19), new(17, 0.8f, -36)),
            ("fence", new(20.5f, 1.65f, 5), new(25, 1.1f, 1)),
            ("tarp", new(2.5f, 1.65f, 20.5f), new(1.2f, 1.1f, 25)),
            ("yard", new(-12, 1.65f, 12), new(4, 1.2f, -6)),
            ("bricks", new(-9.6f, 1.65f, 14.5f), new(-13, 1.6f, 11.5f)),
            ("wall", new(5.5f, 1.65f, 9), new(-2, 1.2f, 1)),
            ("rails", new(14, 1.65f, 14), new(-6, 0.6f, 20)),
            ("weeds", new(4.6f, 0.8f, 6.7f), new(3.1f, 0.1f, 5.1f)),
            ("street", new(6, 1.65f, -21), new(5.5f, 0.4f, -28)),
            ("container", new(23, 1.9f, 19), new(29.5f, 0.8f, 21.5f)),
            ("menu", new(16, 6, 20), new(-3, 0, -6)),
        ],
        ["switch"] =
        [
            ("overview", new(30, 30, 46), new(-2, -2, -4)),
            ("board", new(-9, 1.65f, 15.2f), new(9, 1.6f, -4)),
            ("site-a", new(-13.5f, 1.85f, -12.4f), new(-26, 1.2f, -20)),
            ("sockets", new(-27.5f, 1.65f, 20), new(0, 1.5f, 19.7f)),
            ("menu", new(30, 20, 40), new(-2, -2, -4)),
        ],
        ["fischerdorf"] =
        [
            ("overview", new(26, 26, 44), new(-3, 0, -4)),
            ("lane", new(-19, 3.25f, -1.2f), new(0, 3.4f, -3.4f)),
            ("quay", new(-3.5f, 1.65f, 9.6f), new(-16, 1.9f, 11.5f)),
            ("square", new(-3, 4.85f, -11.8f), new(8, 6.4f, -20)),
            ("chickens", new(9.5f, 4.7f, -12), new(19, 3.1f, -14.6f)),
            ("beach", new(25, 1.65f, 9), new(36, 1, 12.5f)),
            ("cars", new(-25.6f, 1.75f, 12.6f), new(-30.2f, 0.7f, 11.6f)),
            ("buoys", new(-18.5f, 1.65f, 16.2f), new(-11, -0.4f, 22)),
            ("van", new(-6.4f, 1.65f, 11.4f), new(-3.4f, 0.9f, 7.3f)),
            ("houses", new(-7, 11, -22), new(-12, 9, -42)),
            ("fence", new(28.6f, 3.2f, -4.2f), new(32.2f, 2.3f, -2)),
            ("alley", new(-23, 3.25f, -1), new(-34, 2.6f, -2.8f)),
            ("moped", new(9.7f, 3.0f, -1.3f), new(11.4f, 2.1f, 0.6f)),
            ("stairs-below", new(-0.9f, 3.2f, -6.8f), new(-5.5f, 4.3f, -9.4f)),
            ("stairs-above", new(-7.7f, 4.8f, -6.9f), new(-2, 3.2f, -9.8f)),
            ("stairs-lane", new(0.2f, 3.2f, -3.4f), new(-1.3f, 2.7f, -6.4f)),
            ("tavern", new(-9.9f, 3.3f, 5.5f), new(-14, 2.4f, 1.6f)),
            ("tavern-bar", new(-13.6f, 3.2f, 1.2f), new(-9, 2.7f, 3.8f)),
            ("bakery", new(-11.9f, 4.9f, -18.3f), new(-7, 3.9f, -24)),
            ("bakery-counter", new(-9.6f, 4.85f, -23.2f), new(-6.6f, 4, -18.6f)),
            ("shed", new(12.6f, 1.7f, 14.7f), new(7.2f, 0.9f, 10.2f)),
            ("shed-door", new(6.6f, 1.7f, 10.9f), new(12.5f, 0.9f, 14.6f)),
            ("church", new(9.2f, 4.8f, -21.8f), new(2, 5, -25.2f)),
            ("church-altar", new(0.8f, 4.8f, -21.9f), new(8, 5, -25)),
            ("church-door", new(4.8f, 4.8f, -17.6f), new(5.1f, 5, -24)),
            ("menu", new(30, 9, 24), new(0, 3, -6)),
        ],
    };

    /// <summary>Moments of the rising water on maps that have it, in seconds after the start.</summary>
    private static readonly Dictionary<string, (string Name, double Clock, Godot.Vector3 From, Godot.Vector3 To)[]> WaterViews = new()
    {
        ["pegelturm"] =
        [
            ("water-warning", 50, new(-9.5f, 1.65f, -12.6f), new(1, 3, -17)),
            ("water-stairs", 92, new(4.6f, 6.65f, -16.9f), new(-3, 1.5f, -16.9f)),
            ("water-shaft", 226, new(9, 13.2f, 6.4f), new(-3, 10.6f, -4)),
            ("water-below", 226, new(-9, 11.2f, 6), new(2, 11.4f, -4)),
            ("water-crane", 366, new(-9, 22.4f, 5.4f), new(3, 21, -3)),
            ("water-roof", 440, new(15.4f, 27.4f, 14), new(-3, 26.4f, -3)),
            ("float-store", 74, new(-12.9f, 2.5f, -9.6f), new(-17, 1.1f, -11.6f)),
            ("float-office", 226, new(-12.6f, 13.1f, -11.4f), new(-16.8f, 11.4f, -13.9f)),
        ],
    };

    /// <summary>Places that get shot to pieces for a picture.</summary>
    private static readonly Dictionary<string, (string Name, Godot.Vector3 From, Godot.Vector3 To)[]> DamageViews = new()
    {
        ["freibad"] = [("damage-wall", new(-11.2f, 1.6f, 2), new(-14.6f, 1.3f, 2)), ("damage-water", new(-6.5f, 1.6f, 8.6f), new(-3.5f, -0.3f, 4))],
        ["karawanserei"] = [("damage-wall", new(-1.6f, 1.6f, -3), new(-5.6f, 1.3f, -8))],
        ["switch"] = [("damage-parts", new(-7, 1.6f, 4.6f), new(-4.4f, 1.3f, 1.2f)), ("damage-crate", new(-3, 1.5f, 16.6f), new(-6.2f, 0.7f, 14))],
        ["pegelturm"] = [("damage-drain", new(1.7f, 1.4f, 3.7f), new(0.1f, 1.65f, 1.4f))],
        ["power_plant"] = [("damage-car", new(-19.2f, 1.6f, -13.2f), new(-16.9f, 0.85f, -12.6f))],
    };

    private readonly List<Extra> m_Extras = [];
    private readonly Queue<(double Seconds, Action Action)> m_Steps = new();
    private InputButtons m_Buttons;
    private byte m_Slot = 1;
    private float? m_Look;
    private float? m_Turn;
    private double m_Wait = 1;
    private bool m_AimAtOthers;
    private bool m_LookAtHill;
    private int m_Figure;
    private double m_RayPatience = 150;
    private int m_PicturesOfRays;
    private Godot.Camera3D? m_ObjectCamera;
    private string m_WaitForPhase = "";
    private Func<GameClient, bool>? m_WaitFor;
    private double m_Patience;
    private Action? m_Always;
    private double? m_WaterClock;
    private readonly Queue<(double Seconds, Action Action)> m_MenuSteps = new();
    private bool m_MenusPlanned;
    private Thread? m_Thread;
    private volatile bool m_Stop;

    /// <summary>Returns true when everything has been shown.</summary>
    public bool Update(double delta, Action<string> screenshot)
    {
        if (main.Session is null && main.Connecting.Visible)
        {
            return false;
        }

        if (main.Session is null)
        {
            if (!m_MenusPlanned)
            {
                m_MenusPlanned = true;
                PlanMenus(screenshot);
            }

            if ((m_Wait -= delta) <= 0)
            {
                if (m_MenuSteps.TryDequeue(out var menuStep))
                {
                    menuStep.Action();
                    m_Wait = menuStep.Seconds;
                    return false;
                }

                main.StartHosting();
                Action<Action<string>> plan = role switch
                {
                    "tactical" => PlanTactical,
                    "gungame" => PlanGunGame,
                    "armory" => PlanArmory,
                    "fun" => PlanFun,
                    "ttt" => PlanTtt,
                    "prophunt" => PlanPropHunt,
                    "infection" => PlanInfection,
                    "waves" => PlanWaves,
                    "duel" => PlanDuel,
                    "hill" => PlanHill,
                    "flag" => PlanFlag,
                    "effects" => PlanEffects,
                    "killcam" => PlanKillCam,
                    "shield" => PlanShield,
                    "walls" => PlanWalls,
                    "leftovers" => PlanLeftovers,
                    "glass" => PlanGlass,
                    "blast" => PlanBlast,
                    "damage" => PlanDamage,
                    "grenades" => PlanGrenades,
                    "speed" => PlanSpeed,
                    "plates" => PlanPlates,
                    "streaks" => PlanStreaks,
                    "evening" => PlanEvening,
                    _ when MapViews.ContainsKey(role) => PlanMap,
                    _ => Plan,
                };
                plan(screenshot);
            }

            return false;
        }

        GameSession session = main.Session;
        session.InputOverride ??= Drive;
        if (!main.IsPlaying)
        {
            return false;
        }

        // Without a graphics card it takes many pictures until rays know the map and there is no noise left.
        if (session.WaitsForRays)
        {
            m_PicturesOfRays = 0;
            if ((m_RayPatience -= delta) > 0)
            {
                return false;
            }
        }
        else if (m_PicturesOfRays++ < 16)
        {
            return false;
        }

        m_Poser?.Update(delta);

        // In the other modes real bots play.
        if (m_Extras.Count == 0 && (role is "tour" or "ttt" or "prophunt"))
        {
            m_Extras.AddRange(Enumerable.Range(1, Extras).Select(i => new Extra(new IPEndPoint(IPAddress.Loopback, session.Host!.Port), i, main.Cache)));
            // On an own thread, so they also play while the picture is calculated slowly without a graphics card.
            m_Thread = new Thread(DriveExtras) { IsBackground = true };
            m_Thread.Start();
        }

        m_Always?.Invoke();
        if (m_WaterClock is double clock)
        {
            // Without a graphics card one picture takes seconds. The water has to wait for it.
            main.Session!.Host!.Ask(server =>
            {
                server.SetWaterClock(clock);
                return true;
            });
        }

        if ((m_Wait -= delta) > 0 || (m_WaitForPhase.Length > 0 && session.Client.Phase != m_WaitForPhase))
        {
            return false;
        }

        if (m_WaitFor is not null && !m_WaitFor(session.Client) && (m_Patience -= delta) > 0)
        {
            return false;
        }

        m_WaitFor = null;
        m_WaitForPhase = "";
        if (m_WaitUntil?.Invoke() == false)
        {
            return false;
        }

        m_WaitUntil = null;
        if (!m_Steps.TryDequeue(out var step))
        {
            m_Stop = true;
            m_Thread?.Join();
            m_Extras.ForEach(extra => extra.Dispose());
            return true;
        }

        step.Action();
        m_Wait = step.Seconds;
        return false;
    }

    private void DriveExtras()
    {
        long last = Stopwatch.GetTimestamp();
        while (!m_Stop)
        {
            double delta = Stopwatch.GetElapsedTime(last).TotalSeconds;
            last = Stopwatch.GetTimestamp();
            m_Extras.ForEach(extra => extra.Update(delta));
            Thread.Sleep(8);
        }
    }

    /// <summary>The pages with pictures, before a match is running.</summary>
    private void PlanMenus(Action<string> screenshot)
    {
        if ((role is not ("tour" or "infection" or "waves" or "duel")) || isShort)
        {
            return;
        }

        void Show(string name, Action open, int marked)
        {
            m_MenuSteps.Enqueue((0.4, () =>
            {
                open();
                main.Menu.Mark(marked);
            }));
            m_MenuSteps.Enqueue((0.5, () => screenshot(name)));
        }

        if (role is "infection" or "waves" or "duel")
        {
            Show("menu-modes", main.ShowModes, main.Content.Modes.Keys.ToList().IndexOf($"base:{role}") + 1);
            m_MenuSteps.Enqueue((0.2, () => main.Menu.Select(9)));
            m_MenuSteps.Enqueue((0.5, () => screenshot("menu-modes-digits")));
            Show("menu-settings", main.ShowHostSettings, 1);
            return;
        }

        Show("menu-main", main.ShowMainMenu, 2);
        Show("menu-create", main.ShowHostMenu, 1);
        Show("menu-create-modes", main.ShowModes, 3);
        Show("menu-create-maps", main.ShowMaps, 4);
        Show("menu-create-settings", main.ShowHostSettings, 1);
        Show("menu-create-modifiers", main.ShowModifiers, 1);
        Show("menu-rules", main.ShowModifierRules, 2);
        Show("menu-general", main.ShowOptions, 3);
        Show("menu-graphics", main.ShowGraphicOptions, 6);
        // Further down on the same page
        Show("menu-graphics-light", main.ShowGraphicOptions, 14);
        Show("menu-graphics-details", main.ShowGraphicOptions, 23);
        Show("menu-keys", main.ShowKeyOptions, 1);
        Show("menu-loadout", main.EditFirstLoadout, 0);
        Show("menu-display", main.ShowDisplayOptions, 1);
        Show("menu-crosshair", main.ShowCrosshairOptions, 1);
    }

    /// <summary>Hurts or kills the player of this tour, because nobody can say when a bot would do it.</summary>
    private void HurtSelf(int damage)
    {
        ushort self = main.Session!.Client.Session.PlayerId;
        main.Session.Host!.Ask(server =>
        {
            ((IScriptWorld)server).Players.First(player => player.Id == self).Hurt(damage, null);
            return true;
        });
    }

    /// <summary>Little health, a hit from the right and a hit marker at the same time.</summary>
    private void ShowHit()
    {
        Hud hud = main.Session!.Hud;
        GameClient client = main.Session.Client;
        hud.ShowDamageFrom(main.GetViewport().GetCamera3D().Rotation.Y - (MathF.PI / 2), 0.3f);
        hud.ShowHitMarker(HitKind.Head);
        Weapon weapon = client.Weapons[client.Weapons.NumberOf("base:rifle_allround")];
        hud.AddKill(new KillEntry("Hosti", client.Team, weapon, true, "Statist 4", (byte)(3 - client.Team), true));
        hud.AddKill(new KillEntry("Statist 7", (byte)(3 - client.Team), weapon, false, "Statist 2", client.Team, false));
    }

    private void Plan(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Show(string weapon, InputButtons buttons, string name)
        {
            Step(0.7, () =>
            {
                WeaponCatalog weapons = main.Session!.Client.Weapons;
                byte number = weapons.NumberOf(weapon);
                m_Slot = (byte)weapons[number].Slot;
                m_AimAtOthers = true;
                main.Session.Client.WantedTeam = 0;
                main.Session.ChooseWeapon(number);
            });
            Step(0.4, () => m_Buttons = buttons);
            Step(0.6, () => screenshot(name));
            Step(0.2, () => m_Buttons = InputButtons.None);
        }

        // Everything up to the rifle has to happen quickly: weapons can only be changed at the start of a life.
        if (!isShort)
        {
            Show("base:pistol_revolver", InputButtons.None, "revolver");
            Show("base:sniper_heavy", InputButtons.Zoom, "scope");
        }

        Show("base:rifle_allround", InputButtons.Fire, "rifle");
        Show("base:shotgun_pump", InputButtons.None, "shotgun");
        if (!isShort)
        {
            // With whatever is in the hands now: over the sights, a hand at the magazine, and a stab.
            Step(0.7, () => m_Buttons = InputButtons.Zoom);
            Step(0.3, () => screenshot("aiming"));
            Step(0.15, () => m_Buttons = InputButtons.Fire);
            Step(2, () => m_Buttons = InputButtons.Reload);
            Step(1.1, () => screenshot("reloading"));
            Step(0.8, () => (m_Buttons, m_Slot) = (InputButtons.None, 3));
            Step(0.15, () => m_Buttons = InputButtons.Fire);
            Step(0.1, () => screenshot("stab"));
            Step(0.5, () => (m_Buttons, m_Slot) = (InputButtons.None, 1));
            Step(1, () => main.ShowWeaponMenu());
            Step(1, () => screenshot("weapon-menu"));
            Step(1, () => main.ShowWeaponClass("weapons.rifles", WeaponClass.Rifle));
            Step(1, () => screenshot("rifle-menu"));
            Step(0.5, () => main.Menu.Select(0));
            Step(0.5, () => main.Menu.Select(0));
            Step(1, () => main.Session!.ShowScore = true);
            Step(1, () => screenshot("score"));
        }

        Step(1, () =>
        {
            main.Session!.ShowScore = false;
            main.Session.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 60 };
            main.Session.AddChild(camera);
            bool arena = main.Session.Client.Session.MapId == "base:arena";
            camera.LookAtFromPosition(arena ? new Godot.Vector3(17, 9, 21) : new Godot.Vector3(14, 7, 24), new Godot.Vector3(-1, 0.5f, 0), Godot.Vector3.Up);
            camera.MakeCurrent();
        });
        Step(1, () => screenshot("overview"));
        Step(0.1, ShowBody);
        Step(0.6, () => screenshot("body"));
        for (int i = 1; i <= 3; i++)
        {
            string name = $"figure-{i}";
            // The next one who is alive, seen from the front. The picture is taken in the same moment.
            Step(0.4, () =>
            {
                ShowFigure();
                screenshot(name);
            });
        }

        // Somebody in the dark at the lowest quality.
        Step(1.5, MakeNight);
        Step(0.4, () =>
        {
            ShowFigure();
            screenshot("night-figure");
        });
    }

    /// <summary>One round of the tactical mode: shop, smoke, target areas and an armed charge.</summary>
    private void PlanTactical(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void View(string name, Godot.Vector3 from, Godot.Vector3 to)
        {
            Step(0.5, () => main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up));
            Step(0.6, () => screenshot(name));
        }

        Step(0.1, () => m_WaitForPhase = "buy");
        Step(1, () => main.ShowWeaponMenu());
        Step(0.6, () => screenshot("shop"));
        Step(0.5, () => main.ShowWeaponClass("shop.grenades", WeaponClass.Grenade));
        Step(0.6, () => screenshot("shop-grenades"));
        Step(1.2, () =>
        {
            main.ShowWeaponClass("weapons.rifles", WeaponClass.Rifle);
            main.Menu.Mark(4);
        });
        Step(0.6, () => screenshot("shop-rifles"));
        Step(0.5, () =>
        {
            main.Menu.Select(0);
            main.Menu.Select(0);
            foreach (string id in new[] { "base:rifle_heavy", "base:grenade_smoke", "base:grenade_frag", "base:vest_helmet" })
            {
                main.Session!.Client.Buy(id);
            }
        });
        Step(0.1, () => m_WaitForPhase = "live");
        Step(0.5, () => screenshot("round-start"));
        Step(1, () => m_Slot = 4);
        Step(0.4, () => m_Buttons = InputButtons.Fire);
        Step(3.4, () => m_Buttons = InputButtons.None);
        Step(0.5, () => screenshot("smoke"));
        Step(0.3, () => HurtSelf(80));
        Step(0, ShowHit);
        Step(0.5, () => screenshot("hit"));
        Step(3, () => HurtSelf(10000));
        Step(0.5, () => screenshot("ghost"));
        Step(1, () =>
        {
            main.Session!.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 62 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
        });
        View("overview", new Godot.Vector3(30, 26, 40), new Godot.Vector3(-3, 0, -4));
        View("site-a", new Godot.Vector3(17.5f, 4.4f, -4), new Godot.Vector3(27, 0.6f, -14));
        View("site-b", new Godot.Vector3(-17, 5, -3), new Godot.Vector3(-29, 0, -15));
        View("middle", new Godot.Vector3(-10.5f, 2.2f, 17), new Godot.Vector3(-3, 1, -6));
    }

    private void PlanMap(Action<string> screenshot)
    {
        if (AutoTest.Argument("--views") is string some)
        {
            if (some.Split(',').Contains("own-below"))
            {
                PlanOwnWater(screenshot);
            }

            PlanViews(screenshot);
            return;
        }

        // The own shadow and legs, then what bullets do to the ground.
        m_Steps.Enqueue((1.2, () => (m_Look, m_Buttons) = (-1.15f, InputButtons.Forward)));
        m_Steps.Enqueue((0.4, () => screenshot("legs")));
        m_Steps.Enqueue((1.2, () => (m_Look, m_Buttons) = (-0.3f, InputButtons.Fire)));
        m_Steps.Enqueue((0.4, () => screenshot("impacts")));
        m_Steps.Enqueue((0.1, () => (m_Look, m_Buttons) = (null, InputButtons.None)));

        if (role == "freibad")
        {
            m_Steps.Enqueue((3, () => { }));
            m_Steps.Enqueue((1.5, () => HurtSelf(10000)));
            m_Steps.Enqueue((0.5, () => screenshot("ghost-free")));
        }

        PlanOwnWater(screenshot);
        PlanViews(screenshot);
    }

    /// <summary>The own view: the warning first, then up to the neck and below the surface. "--views own-below" takes only these.</summary>
    private void PlanOwnWater(Action<string> screenshot)
    {
        if (!WaterViews.ContainsKey(role))
        {
            return;
        }

        m_Steps.Enqueue((3, () =>
        {
            Godot.RenderingServer.RenderLoopEnabled = true;
            m_Look = 0;
            Flood(-3);
        }));
        m_Steps.Enqueue((0.5, () => screenshot("own-warning")));
        m_Steps.Enqueue((2, () =>
        {
            m_Buttons = InputButtons.Crouch;
            Flood(2.8f);
        }));
        m_Steps.Enqueue((0.5, () => screenshot("own-below")));
        m_Steps.Enqueue((0.1, () => (m_Look, m_Buttons) = (null, InputButtons.None)));
        m_Steps.Enqueue((1, () => m_WaterClock = 0));
    }

    /// <summary>Only these with "--views all", or some of them with their names and commas.</summary>
    private void PlanViews(Action<string> screenshot)
    {
        string wanted = AutoTest.Argument("--views") ?? "all";
        bool Wants(string name) => wanted == "all" || wanted.Split(',').Contains(name);
        // Without a graphics card every picture takes long
        bool onlySaved = wanted != "all" && Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        Godot.RenderingServer.RenderLoopEnabled = !onlySaved;
        m_Steps.Enqueue((3, () =>
        {
            main.Session!.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 65 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
            if (AutoTest.Argument("--quality") is "high" or "ultra")
            {
                // Not before now, without a graphics card the start alone would take minutes.
                main.Session.SetQuality(AutoTest.Argument("--quality") == "ultra" ? 3 : 2);
            }
        }));
        foreach ((string name, Godot.Vector3 from, Godot.Vector3 to) in MapViews[role].Where(view => Wants(view.Name)))
        {
            if (onlySaved)
            {
                // Off between the pictures. The first ones after it are not saved, shadows and exposure need them.
                m_Steps.Enqueue((0.4, () =>
                {
                    main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up);
                    Godot.RenderingServer.RenderLoopEnabled = true;
                }));
                m_Steps.Enqueue((0.1, () => screenshot(name)));
                m_Steps.Enqueue((0.1, () => Godot.RenderingServer.RenderLoopEnabled = false));
                continue;
            }

            m_Steps.Enqueue((1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up)));
            m_Steps.Enqueue((0.3, () => screenshot(name)));
        }

        foreach ((string name, double clock, Godot.Vector3 from, Godot.Vector3 to) in WaterViews.GetValueOrDefault(role, []).Where(view => Wants(view.Name)))
        {
            m_Steps.Enqueue((1.5, () =>
            {
                m_WaterClock = clock;
                main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up);
            }));
            // Without pictures the water is there after a moment, and the first picture shows it already.
            m_Steps.Enqueue((onlySaved ? 2 : 0.1, () => Godot.RenderingServer.RenderLoopEnabled = true));
            m_Steps.Enqueue((0.3, () => screenshot(name)));
            m_Steps.Enqueue((0.1, () => Godot.RenderingServer.RenderLoopEnabled = !onlySaved));
        }

        if (wanted != "all" && !DamageViews.GetValueOrDefault(role, []).Any(view => Wants(view.Name)))
        {
            return;
        }

        foreach ((string name, Godot.Vector3 from, Godot.Vector3 to) in DamageViews.GetValueOrDefault(role, []).Where(view => Wants(view.Name)))
        {
            m_Steps.Enqueue((1.2, () =>
            {
                Godot.RenderingServer.RenderLoopEnabled = true;
                main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up);
                main.Session!.Demolish(from, to);
                DecorField things = main.Session.Client.Decor;
                foreach (int pane in Enumerable.Range(0, things.Count).Where(i => things[i].Type.Outside is not null && WorldView.ToGodot(things[i].Center).DistanceTo(to) < 1).Take(2))
                {
                    things.MarkGone(pane);
                }
            }));
            m_Steps.Enqueue((0.3, () =>
            {
                // A single picture can take seconds here, rings that begin now would be gone in the next one.
                main.Session!.Wade(to);
                screenshot(name);
            }));
        }

        // The same match at night, last of all, so that a slow computer has all other pictures by then.
        m_Steps.Enqueue((1.5, MakeNight));
        foreach ((string name, Godot.Vector3 from, Godot.Vector3 to) in MapViews[role].Take(AutoTest.Argument("--views") is null ? 2 : 0))
        {
            m_Steps.Enqueue((1, () => main.GetViewport().GetCamera3D().LookAtFromPosition(from, to, Godot.Vector3.Up)));
            m_Steps.Enqueue((0.3, () => screenshot($"night-{name}")));
        }
    }

    /// <summary>Lets the water rise until it stands this high above the own feet, on a floor in the lower half.</summary>
    private void Flood(float above)
    {
        ushort self = main.Session!.Client.Session.PlayerId;
        WaterPlan plan = main.Session.Client.Map.Water!;
        float feet = 0;
        main.Session.Host!.Ask(server =>
        {
            IScriptPlayer player = ((IScriptWorld)server).Players.First(player => player.Id == self);
            for (int i = 0; i < 60 && player.Position.Y > 12; i++)
            {
                player.Relocate();
            }

            feet = player.Position.Y;
            return true;
        });
        m_WaterClock = Enumerable.Range(0, 480).First(second => plan.At(second, toTheEnd: false).Level >= feet + above || second == 479);
    }

    /// <summary>By the same way as a host who changes the rules during the game.</summary>
    private void MakeNight() => main.Session!.Host!.Ask(server =>
    {
        server.ChangeSettings(server.Settings with { TimeOfDay = TimeOfDay.Night });
        server.ApplySettings();
        return true;
    });

    /// <summary>Bots play for a while, then the own view and the scores are shown.</summary>
    private void PlanGunGame(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(3, () => (m_Slot, m_AimAtOthers) = (0, true));
        Step(0.5, () => screenshot("start"));
        Step(40, () => m_Buttons = InputButtons.Fire);
        Step(0.5, () => screenshot("later"));
        Step(1, () => main.Session!.ShowScore = true);
        Step(0.5, () => screenshot("score"));
        Step(1, () =>
        {
            main.Session!.ShowScore = false;
            main.Session.Hud.Visible = false;
            var camera = new Godot.Camera3D { Fov = 55 };
            main.Session.AddChild(camera);
            camera.MakeCurrent();
        });
        for (int i = 1; i <= 4; i++)
        {
            string name = $"figure-{i}";
            Step(2, () =>
            {
                ShowFigure();
                screenshot(name);
            });
        }
    }

    /// <summary>Buys one weapon after the other and shows how it lies in the hands.</summary>
    private void PlanArmory(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(1, () => main.ShowWeaponMenu());
        Step(0.5, () => screenshot("menu"));
        Step(1, () => main.ShowWeaponClass("weapons.rifles", WeaponClass.Rifle));
        Step(0.5, () => screenshot("rifles"));
        Step(0.5, () =>
        {
            main.Menu.Select(0);
            main.Menu.Select(0);
        });
        foreach (string name in new[]
        {
            "pistol_silenced", "pistol_auto", "shotgun_semi", "shotgun_auto", "smg_silenced", "smg_large", "smg_piercing", "rifle_budget_b", "rifle_silenced", "rifle_scoped", "rifle_heavy_scoped", "sniper_lever", "sniper_auto_b", "mg_heavy",
            "crowbar", "axe", "taser", "crossbow", "grenade_launcher", "flamethrower",
        })
        {
            Step(1.2, () =>
            {
                WeaponCatalog weapons = main.Session!.Client.Weapons;
                main.Session.Client.Buy($"base:{name}");
                m_Slot = (byte)weapons[weapons.NumberOf($"base:{name}")].Slot;
            });
            Step(0.3, () => screenshot(name));
        }

        // The last one in the list is the flamethrower.
        Step(0.8, () => m_Buttons = InputButtons.Fire);
        Step(0.3, () => screenshot("flames"));
        Step(1, () => (m_Buttons, m_Slot) = (InputButtons.None, 4));
        Step(0.3, () => main.Session!.Client.Buy("base:grenade_fire"));
        Step(0.8, () => m_Slot = 4);
        Step(0.3, () => m_Buttons = InputButtons.Fire);
        Step(4, () => m_Buttons = InputButtons.None);
        Step(0.5, () => screenshot("fire"));
    }

    /// <summary>The mod with weapons that nobody has to take seriously.</summary>
    private void PlanFun(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(1, () => m_Slot = 3);
        Step(0.5, () => screenshot("chicken"));
        Step(1, () => m_Slot = 1);
        Step(0.5, () => screenshot("cannon"));
        Step(0.35, () => m_Buttons = InputButtons.Fire);
        Step(0.5, () => screenshot("confetti"));
    }

    /// <summary>The secret role, the shop and what is left of somebody.</summary>
    private void PlanTtt(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(0.1, () => m_WaitForPhase = "prepare");
        Step(1, () => { });
        Step(0.5, () => screenshot("prepare"));
        Step(0.1, () => m_WaitForPhase = "live");
        Step(0.8, () => main.Session!.HoldAction("base:role", true));
        Step(0.5, () => screenshot("role"));
        Step(1, () => main.Session!.HoldAction("base:role", false));
        Step(1, () => main.Session!.ShowScore = true);
        Step(0.5, () => screenshot("players"));
        Step(45, () => main.Session!.ShowScore = false);
        Step(1, () => LookAtObjects("body", 2.2f, 1.7f));
        Step(0.5, () => screenshot("body"));
        Step(1, () => LookAtObjects("weapons", 5, 3));
        Step(0.5, () => screenshot("weapons"));
    }

    /// <summary>First as an object, then a look at the real ones.</summary>
    private void PlanPropHunt(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(0.1, () => m_WaitForPhase = "hide");
        Step(1.5, () => { });
        Step(0.5, () => screenshot("hidden"));
        Step(1, () => LookAtObjects("props", 6, 3));
        Step(0.5, () => screenshot("objects"));
        Step(1, () => LookAtObjects("props", 4, 2));
        Step(0.5, () => screenshot("objects-2"));
        Step(1, () => LookAtObjects("props", 9, 5));
        Step(0.5, () => screenshot("objects-3"));
    }

    /// <summary>The way to the hill from the starting point, and the ring from close by while bots fight for it.</summary>
    private void PlanHill(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));

        Step(3, () => (m_Slot, m_LookAtHill) = (1, true));
        Step(20, () => screenshot("way"));
        Step(0.8, () =>
        {
            // From a camera of its own, because the player may have fallen or stand behind a wall.
            GameClient client = main.Session!.Client;
            if (client.Markers.FirstOrDefault(marker => marker.Radius > 0) is not MarkerMessage hill)
            {
                return;
            }

            float Free(Vector3 way) => client.Map.FirstHit(hill.Position + new Vector3(0, 1, 0), Vector3.Normalize(way), way.Length()) is (float distance, _) ? distance : way.Length();
            Vector3 best = Enumerable.Range(0, 16).Select(i => new Vector3(MathF.Cos(i * MathF.Tau / 16) * 11, 5, MathF.Sin(i * MathF.Tau / 16) * 11)).MaxBy(Free);
            var camera = new Godot.Camera3D { Fov = 62 };
            main.Session.Hud.Visible = false;
            main.Session.AddChild(camera);
            camera.MakeCurrent();
            camera.LookAtFromPosition(WorldView.ToGodot(hill.Position + new Vector3(0, 1, 0) + (Vector3.Normalize(best) * (Free(best) - 0.3f))), WorldView.ToGodot(hill.Position), Godot.Vector3.Up);
        });
        Step(0.5, () => screenshot("ring"));
    }

    /// <summary>The own flag at home, somebody who carries one from behind and from the side, and one that lies on the ground.</summary>
    private void PlanFlag(Action<string> screenshot)
    {
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void WaitFor(Func<GameClient, bool> what) => Step(0, () => (m_WaitFor, m_Patience) = (what, 60));

        static Vector3? Lying(GameClient client) => client.Markers.FirstOrDefault(marker => marker.Label.Contains("name_", StringComparison.Ordinal) && marker.Radius == 0 && marker.Player == 0)?.Position;
        static PlayerSnapshot? Carrier(GameClient client)
        {
            List<PlayerSnapshot> carriers = client.GetRemotePlayers().Where(player => player.Alive && client.GetWorn(player.PlayerId).Count > 0).ToList();
            return carriers.Count > 0 ? carriers[0] : null;
        }

        // In every picture anew, somebody who carries a flag is in a hurry.
        void Follow(float turn, float distance, float height) => m_Always = () =>
        {
            if (Carrier(main.Session!.Client) is PlayerSnapshot carrier)
            {
                float yaw = carrier.Yaw + turn;
                LookAtPlace(carrier.Position + new Vector3(0, 1.3f, 0), new Vector3(MathF.Sin(yaw) * distance, height, MathF.Cos(yaw) * distance));
            }
        };

        WaitFor(client => client.Markers.Count > 0);
        Step(1.5, () => (m_Slot, m_LookAtHill) = (1, true));
        Step(0.2, () => screenshot("start"));
        for (int team = 1; team <= 2; team++)
        {
            string id = $"name_{team}";
            Step(0.6, () =>
            {
                if (main.Session!.Client.Markers.FirstOrDefault(marker => marker.Label.EndsWith(id, StringComparison.Ordinal)) is MarkerMessage flag)
                {
                    LookAtPlace(flag.Position + new Vector3(0, 1.2f, 0), Inwards(flag.Position) * 4.5f + new Vector3(0, 0.8f, 0));
                }
            });
            Step(0.2, () => screenshot(id));
        }

        WaitFor(client => Carrier(client) is not null);
        Step(0.3, () => Follow(0.25f, 3.2f, 0.7f));
        Step(0.1, () => screenshot("carrier"));
        WaitFor(client => Carrier(client) is not null);
        Step(0.05, () => Follow(1.5f, 3.4f, 0.4f));
        Step(0.1, () => screenshot("carrier-side"));
        WaitFor(client => Lying(client) is not null);
        Step(0.4, () =>
        {
            m_Always = null;
            if (Lying(main.Session!.Client) is Vector3 place)
            {
                LookAtPlace(place + new Vector3(0, 1, 0), Inwards(place) * 4.5f + new Vector3(0, 1.2f, 0));
            }
        });
        Step(0.1, () => screenshot("dropped"));
        Step(0.5, () =>
        {
            m_ObjectCamera?.ClearCurrent();
            main.Session!.Hud.Visible = true;
        });
        WaitFor(client => Carrier(client) is not null);
        Step(0.6, () => { });
        Step(0.1, () => screenshot("hud"));
    }

    /// <summary>One of each power-up side by side, the display with several effects, and somebody huge next to somebody tiny.</summary>
    private void PlanEffects(Action<string> screenshot)
    {
        // Without a graphics card every picture takes long, so only those that are saved are drawn.
        bool saves = Godot.RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        void Step(double seconds, Action action) => m_Steps.Enqueue((seconds, action));
        void Picture(string name)
        {
            Step(0.25, () => Godot.RenderingServer.RenderLoopEnabled = true);
            Step(0.25, () => screenshot(name));
            Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves);
        }

        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = !saves);

        Vector3 stage = default;

        // A place with room around it, in front of the camera.
        Vector3 Stage() => main.Session!.Client.Map is { } map && new NavGrid(map).Places.Where(place => place.Y < 0.3f && map.IsFree(new Aabb(place + new Vector3(-3.5f, 0.05f, -3), place + new Vector3(3.5f, 4, 5)))).ToList() is { Count: > 0 } places
            ? places.MinBy(place => place.Length()) : default;

        // One metre in front of a high wall, with the back to it and a free view ahead.
        (Vector3 Place, float Yaw) BeforeWall()
        {
            GameMap map = main.Session!.Client.Map;
            foreach (Vector3 place in new NavGrid(map).Places.Where(place => place.Y < 0.3f).OrderBy(place => place.Length()))
            {
                for (int side = 0; side < 4; side++)
                {
                    float yaw = side * MathF.PI / 2;
                    Vector3 back = new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
                    if (new[] { 0.3f, 1.5f, 3 }.All(height => map.FirstHit(place + new Vector3(0, height, 0), back, 1.3f) is (> 0.6f, _))
                        && new[] { 0.3f, 1.5f }.All(height => map.FirstHit(place + new Vector3(0, height, 0), -back, 10) is null))
                    {
                        return (place, yaw);
                    }
                }
            }

            return (stage, 0);
        }

        void OnServer(Action<IScriptWorld> action) => main.Session!.Host!.Ask(server =>
        {
            action(server);
            return true;
        });

        List<IScriptEntity> shown = [];
        Step(2.5, () =>
        {
            stage = Stage();
            string[] kinds = ["shield", "health", "speed", "damage", "inverted", "single_shot", "spread", "random"];
            for (int i = 0; i < kinds.Length; i++)
            {
                var thing = new EntityDescription("box", $"base:assets/props/power_{kinds[i]}.glb", new Vector3(0.8f), "#ffffff", stage + new Vector3((i % 4 * 1.1f) - 1.65f, i < 4 ? 1.9f : 0.75f, 0), default, 0, 60) { Hovers = true };
                OnServer(world => shown.Add(world.Spawn(thing)!));
            }

            LookAtPlace(stage + new Vector3(0, 1.3f, 0), new Vector3(0, 0.3f, 4.2f));
        });
        Picture("power-ups");
        Step(3, () =>
        {
            float[] sizes = [2.1f, 1, 0.45f];
            OnServer(world =>
            {
                shown.ForEach(entity => entity.Remove());
                List<IScriptPlayer> others = world.Players.Where(player => player.IsBot && player.Alive).Take(3).ToList();
                for (int i = 0; i < others.Count; i++)
                {
                    others[i].Position = stage + new Vector3((i - 1) * 1.7f, 0, 0);
                    others[i].Frozen = true;
                    others[i].SetEffect("tour", new EffectDescription(60, EffectValues.None with { Size = sizes[i] }) { Taken = 0 });
                }
            });

            LookAtPlace(stage + new Vector3(0, 1.6f, 0), new Vector3(0, 0.6f, 4.8f));
        });
        Picture("sizes");

        // A hen next to a giant one and somebody as always, then the view of who is one.
        EffectDescription Hen(float scale, string color) => new(60, EffectValues.None with { Unarmed = true })
            { Taken = 0, Label = $"power.{(scale > 2 ? "giant_hen" : "hen")}", Icon = "chicken", Color = "#ffe14d", Form = new FormDescription($"base:assets/props/chicken_{color}.glb", new Vector3(0.32f, 0.44f, 0.32f) * scale, scale) };
        void Self(EffectDescription? effect) => OnServer(world => world.Players.First(player => player.Id == main.Session!.Client.Session.PlayerId).SetEffect("tour", effect));
        Step(1, () =>
        {
            OnServer(world =>
            {
                List<IScriptPlayer> others = world.Players.Where(player => player.IsBot && player.Alive).Take(3).ToList();
                for (int i = 0; i < others.Count; i++)
                {
                    others[i].Position = stage + new Vector3((i - 1) * 1.7f, 0, 0);
                    others[i].SetEffect("tour", i == 1 ? new EffectDescription(60, EffectValues.None) { Taken = 0 } : Hen(i == 0 ? 5.2f : 1.3f, i == 0 ? "white" : "brown"));
                }
            });
        });
        Picture("hens");
        foreach ((float scale, string name) in new[] { (1.3f, "own-hen"), (5.2f, "own-giant-hen") })
        {
            // A new life would begin as a person again.
            Step(0.1, () => (m_WaitFor, m_Patience) = (client => client.Alive, 20));
            Step(1.5, () =>
            {
                m_ObjectCamera?.ClearCurrent();
                main.Session!.Hud.Visible = true;
                Self(Hen(scale, scale > 2 ? "white" : "brown"));
            });
            Picture(name);

            // The same with a wall in the back, where the camera has no room behind the animal.
            Step(1.5, () =>
            {
                (Vector3 place, float yaw) = BeforeWall();
                m_Turn = yaw;
                OnServer(world => world.Players.First(player => player.Id == main.Session!.Client.Session.PlayerId).Position = place);
            });
            Picture($"{name}-wall");
            Step(0.1, () => m_Turn = null);
        }

        Step(0.5, () => Self(null));
        Step(1.5, () =>
        {
            m_ObjectCamera?.ClearCurrent();
            main.Session!.Hud.Visible = true;
            ushort self = main.Session.Client.Session.PlayerId;
            void Give(string group, string name, string icon, string color, double seconds, string view = "") => OnServer(world => world.Players.First(player => player.Id == self)
                .SetEffect(name, new EffectDescription(seconds, EffectValues.None with { Spread = 2 }) { Label = $"{group}.{name}", Icon = icon, Color = color, View = view }));
            Give("power", "shield", "shield", "#22c8ff", 12);
            Give("power", "speed", "speed", "#ffc61a", 9);
            Give("hits", "drunk", "drunk", "#ff8cf0", 14, "drunk");
            Give("power", "inverted", "inverted", "#ff3cd2", 7);
        });
        Picture("hud");
        Step(0.1, () => Godot.RenderingServer.RenderLoopEnabled = true);
    }

    /// <summary>Towards the middle of the map, where mostly nothing is in the way.</summary>
    private static Vector3 Inwards(Vector3 place) => new Vector3(place.X, 0, place.Z).Length() < 1 ? Vector3.UnitX : Vector3.Normalize(new(-place.X, 0, -place.Z));

    /// <summary>A camera of its own that stands away from a place, closer if there is a wall between.</summary>
    private void LookAtPlace(Vector3 place, Vector3 away)
    {
        if (m_ObjectCamera is null)
        {
            m_ObjectCamera = new Godot.Camera3D { Fov = 60 };
            main.Session!.AddChild(m_ObjectCamera);
            m_ObjectCamera.MakeCurrent();
        }

        main.Session!.Hud.Visible = false;
        float free = main.Session.Client.Map.FirstHit(place, Vector3.Normalize(away), away.Length()) is (float distance, _) ? MathF.Max(distance - 0.3f, 0.5f) : away.Length();
        m_ObjectCamera.LookAtFromPosition(WorldView.ToGodot(place + (Vector3.Normalize(away) * free)), WorldView.ToGodot(place), Godot.Vector3.Up);
    }

    /// <summary>A camera of its own next to one of the objects whose model has a certain name.</summary>
    private void LookAtObjects(string model, float distance, float height)
    {
        DecorField decor = main.Session!.Client.Decor;
        List<Vector3> places = main.Session.Client.Entities.Where(entity => entity.Description.Model.Contains(model, StringComparison.Ordinal)).Select(entity => entity.Position)
            .Concat(Enumerable.Range(0, decor.Count).Select(index => decor[index]).Where(piece => !piece.Gone && (piece.Type.Model?.Contains(model, StringComparison.Ordinal) ?? false)).Select(piece => piece.Position)).ToList();
        if (places.Count == 0)
        {
            Godot.GD.Print($"nothing with '{model}' to look at");
            return;
        }

        if (m_ObjectCamera is null)
        {
            main.Session.Hud.Visible = false;
            m_ObjectCamera = new Godot.Camera3D { Fov = 60 };
            main.Session.AddChild(m_ObjectCamera);
            m_ObjectCamera.MakeCurrent();
        }

        Vector3 place = places[m_Figure++ * 37 % places.Count];

        // Towards the middle of the map, where nothing is in the way.
        Vector3 inwards = new(-place.X, 0, -place.Z);
        inwards = inwards.Length() < 1 ? Vector3.UnitX : Vector3.Normalize(inwards);
        m_ObjectCamera.LookAtFromPosition(WorldView.ToGodot(place + (inwards * distance) + new Vector3(0, height, 0)), WorldView.ToGodot(place), Godot.Vector3.Up);
    }

    /// <summary>Somebody who has fallen, seen from above. Nothing changes if there is nobody.</summary>
    private void ShowBody()
    {
        if (main.Session!.GetChildren().OfType<WorldView>().SelectMany(world => world.GetChildren().OfType<Corpses>()).FirstOrDefault()?.NewestPlace is Godot.Vector3 place)
        {
            main.GetViewport().GetCamera3D().LookAtFromPosition(place + new Godot.Vector3(1.6f, 2.4f, 1.6f), place, Godot.Vector3.Up);
        }
    }

    private void ShowFigure()
    {
        List<PlayerSnapshot> alive = main.Session!.Client.GetRemotePlayers().Where(player => player.Alive).ToList();
        if (alive.Count == 0)
        {
            return;
        }

        PlayerSnapshot player = alive[m_Figure++ % alive.Count];
        Godot.Vector3 position = WorldView.ToGodot(player.Position);
        float yaw = player.Yaw + 0.6f;
        Godot.Camera3D camera = main.GetViewport().GetCamera3D();
        camera.LookAtFromPosition(
            position + new Godot.Vector3(-MathF.Sin(yaw) * 2.6f, 1.5f, -MathF.Cos(yaw) * 2.6f), position + new Godot.Vector3(0, 1, 0), Godot.Vector3.Up);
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

        if (m_LookAtHill && client.Markers.FirstOrDefault(marker => marker.Radius > 0) is MarkerMessage hill)
        {
            Vector3 way = hill.Position + new Vector3(0, 0.8f, 0) - state.EyePosition;
            (yaw, pitch) = (MathF.Atan2(-way.X, -way.Z), MathF.Asin(way.Y / MathF.Max(way.Length(), 0.1f)));
        }

        return (m_Buttons, m_Turn ?? yaw, m_Look ?? pitch, m_Slot);
    }

    /// <summary>A simulated player that walks around and shoots now and then. Not a real bot: it shows that several clients work at the same time.</summary>
    private sealed class Extra : IDisposable
    {
        private readonly GameClient m_Client;
        private readonly Random m_Random;
        private readonly int m_Number;
        private bool m_Introduced;
        private double m_TickTime;
        private float m_Yaw;
        private InputButtons m_Buttons = InputButtons.Forward;

        public Extra(IPEndPoint server, int number, ModCache cache)
        {
            m_Number = number;
            m_Random = new Random(number);
            m_Client = new GameClient(server, $"Statist {number}", "", cache)
            {
                WantedPrimary = (byte)(number % 5),
            };
        }

        public static PlayerSnapshot? NearestVisible(GameClient client)
        {
            Vector3 eye = client.State.EyePosition;
            return client.GetRemotePlayers()
                .Where(player => player.Alive && (player.Team == 0 || player.Team != client.Team))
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
            if (!m_Introduced)
            {
                m_Introduced = true;
                m_Client.SendCosmetics(new Cosmetics((byte)(m_Number % 3 == 0 ? 1 : 0), []));
            }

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

                m_Client.Tick(buttons, yaw, pitch, m_Client.State.Primary.IsEmpty ? (byte)2 : (byte)1);
            }

            while (m_Client.TryGetEvent(out _))
            {
            }
        }

        public void Dispose() => m_Client.Dispose();
    }
}
