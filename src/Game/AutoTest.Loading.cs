using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>"loading": measures how long the picture stands still while a match starts and while the map changes, then cancels at every stage.</summary>
public sealed partial class AutoTest
{
    private const double WatchedAfterwards = 3;
    private const double NoticedMilliseconds = 40;

    private readonly List<double> m_Gaps = [];
    private ulong m_LastFrame;
    private double m_PhaseStart;
    private double m_PlayingSince = double.MaxValue;
    private int m_LoadingStep;
    private int m_CancelRound;

    private string LoadingMap => Argument("--map") ?? "base:wadi";

    /// <summary>Never the first map again, that would not be a change and the test would wait for it without end.</summary>
    private string LoadingNextMap => Argument("--next-map") ?? (LoadingMap == "base:freibad" ? "base:wadi" : "base:freibad");

    /// <summary>What the rays did not know of a map.</summary>
    private string? m_RaysMiss;

    private void CheckRays(string when)
    {
        if (m_Main.Session!.MissingForRays() is string missing)
        {
            m_RaysMiss ??= $"{when}: the rays miss {missing}";
        }
    }

    private void DriveLoading()
    {
        ulong now = Time.GetTicksUsec();
        if (m_LastFrame != 0 && m_LoadingStep is 1 or 2)
        {
            m_Gaps.Add((now - m_LastFrame) / 1000.0);
            if (m_Gaps[^1] > NoticedMilliseconds)
            {
                GD.Print($"LOADING frame of {m_Gaps[^1]:0} ms at {(now / 1000000.0) - m_PhaseStart:0.00} s, {m_Main.Session?.Client.Status}, {(m_Main.Session?.LoadingProgress ?? 0) * 100:0.0} %{(m_Main.Session?.IsPreparingGraphics == true ? ", graphics" : "")}");
            }
        }

        m_LastFrame = now;
        GameClient? client = m_Main.Session?.Client;
        string wanted = m_LoadingStep == 2 ? LoadingNextMap : LoadingMap;
        bool playing = m_Main.IsPlaying && client!.Life != 0 && client.Map.Id == wanted;
        if (m_Main.Session?.LoadingProgress > 0.6f && m_LoadingStep is 1 or 2)
        {
            Screenshot(m_LoadingStep == 1 ? "map" : "change");
        }

        if (m_Main.Session?.PreparingSeconds is 5 && m_LoadingStep is 1)
        {
            Screenshot("first");
        }

        switch (m_LoadingStep)
        {
            case 0 when m_Time > 1.5 && Argument("--join") is not null:
                // Only this one connection.
                (m_LoadingStep, m_CancelRound) = (5, m_CancelPoints.Length);
                break;
            case 0 when m_Time > 1.5 && Switch("--cancel"):
                // Without two whole maps before that.
                m_LoadingStep = 5;
                break;
            case 0 when m_Time > 1.5:
                BeginLoadingStep();
                m_Main.StartHosting();
                break;
            case 1 when playing && HasBeenPlaying(now) && !m_Main.Session!.WaitsForRays:
                ReportGaps("start");
                CheckRays("start");
                m_Main.Session!.Host!.Ask(server => server.StartMap(LoadingNextMap));
                BeginLoadingStep();
                break;
            case 2 when playing && HasBeenPlaying(now) && !m_Main.Session!.WaitsForRays:
                ReportGaps("change of the map");
                CheckRays("change of the map");
                m_LoadingStep++;
                m_Main.Session!.Host!.Ask(server => server.StartMap(LoadingMap));
                break;
            // Escape while the map changes must not end the match of everybody.
            case 3 when m_Main.Session!.IsChangingMap:
                Press(Key.Escape);
                m_LoadingStep++;
                break;
            case 4 when m_Main.Menu.IsOpen:
                m_Main.CloseGame();
                m_LoadingStep++;
                break;
            case 5 when IsBackInMenu():
                // Each round is cancelled later than the one before.
                if (m_CancelRound == m_CancelPoints.Length)
                {
                    // Nobody is there, or with --join a server that wants the password from --password.
                    m_Main.Join(System.Net.IPEndPoint.Parse(Argument("--join") ?? "127.0.0.1:9"), "");
                    m_PhaseStart = m_Time;
                    m_LoadingStep = 7;
                    break;
                }

                m_Main.StartHosting();
                m_LoadingStep++;
                break;
            case 6 when m_CancelPoints[m_CancelRound].Reached(m_Main):
                Press(Key.Escape);
                GD.Print($"LOADING cancelled: {m_CancelPoints[m_CancelRound].Name}");
                m_CancelRound++;
                m_LoadingStep = 5;
                break;
            case 7 when m_Main.Connecting.HasProblem:
                Screenshot("problem");
                GD.Print($"LOADING problem after {m_Time - m_PhaseStart:0.0} s: {m_Main.Connecting.ShownText.Replace('\n', ' ')}");
                m_NextModStep = m_Time + 1;
                m_LoadingStep++;
                break;
            case 8 when m_Time > m_NextModStep && Argument("--password") is string password:
                foreach (char letter in password)
                {
                    Input.ParseInputEvent(new InputEventKey { Keycode = (Key)char.ToUpperInvariant(letter), Unicode = letter, Pressed = true });
                }

                Press(Key.Enter);
                m_LoadingStep = 10;
                break;
            case 8 when m_Time > m_NextModStep:
                Press(Key.Escape);
                m_LoadingStep++;
                break;
            case 10 when m_Main.Connecting.HasProblem && m_Time > m_NextModStep + 1:
                Finish(false, m_Main.Connecting.ShownText);
                m_LoadingStep++;
                break;
            case 10 when m_Main.Session?.LoadingProgress is > 0.6f and < 1:
                Screenshot("joined");
                break;
            case 10 when m_Main.IsPlaying:
                Finish(true, "joined with the password");
                m_LoadingStep++;
                break;
            case 9 when IsBackInMenu():
                if (Main.ShippedMods is string mods)
                {
                    ShaderPrograms.NoteModels(System.IO.Path.Combine(mods, "base"));
                }

                IReadOnlyList<string> missed = ShaderPrograms.Missed;
                bool complete = missed.Count == 0 && m_RaysMiss is null;
                Finish(complete, m_RaysMiss is not null ? m_RaysMiss : complete ? "start and change of the map measured, cancelled at every stage" : $"{missed.Count} shaders or materials are missing in {nameof(ShaderPrograms)}, see above");
                m_LoadingStep++;
                break;
        }
    }

    private static readonly (string Name, Func<Main, bool> Reached)[] m_CancelPoints =
    [
        ("while the server starts", main => main.Connecting.Visible && main.Session is null),
        ("while connecting", main => main.Session is { Client.Status: ClientStatus.Connecting }),
        ("at the beginning of the files", main => main.Session is { Client.CanBuildWorld: true }),
        ("in the middle of the files", main => main.Session is { LoadingProgress: > 0.4f }),
        ("at the end", main => main.Session is { LoadingProgress: > 0.95f }),
        // Where it takes less than a second there is nothing to cancel.
        ("while the graphics card gets ready", main => main.Session is { IsPreparingGraphics: true } session && (session.PreparingSeconds >= 1 || session.Client.Status == ClientStatus.Connected)),
        ("behind the first picture", main => main.Session is { IsLoading: true, Client.Status: ClientStatus.Connected }),
    ];

    private bool IsBackInMenu() => m_Main.Session is null && !m_Main.Connecting.Visible && m_Main.Menu.IsOpen && !GetViewport().Disable3D;

    private void BeginLoadingStep()
    {
        m_LoadingStep++;
        m_Gaps.Clear();
        m_LastFrame = Time.GetTicksUsec();
        m_PhaseStart = m_LastFrame / 1000000.0;
        m_PlayingSince = double.MaxValue;
    }

    private bool HasBeenPlaying(ulong now)
    {
        m_PlayingSince = Math.Min(m_PlayingSince, now / 1000000.0);
        return (now / 1000000.0) - m_PlayingSince > WatchedAfterwards;
    }

    private void ReportGaps(string name) => GD.Print(
        $"LOADING {name}: playing after {m_PlayingSince - m_PhaseStart:0.00} s, longest frames {string.Join(", ", m_Gaps.OrderDescending().Take(6).Select(gap => $"{gap:0}"))} ms of {m_Gaps.Count}");
}
