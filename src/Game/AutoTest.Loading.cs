using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>"loading": measures how long the picture stands still while a match starts and while the map changes.</summary>
public sealed partial class AutoTest
{
    private const double WatchedAfterwards = 3;
    private const double NoticedMilliseconds = 40;

    private readonly List<double> m_Gaps = [];
    private ulong m_LastFrame;
    private double m_PhaseStart;
    private double m_PlayingSince = double.MaxValue;
    private int m_LoadingStep;

    private string LoadingMap => Argument("--map") ?? "base:wadi";
    private static string LoadingNextMap => Argument("--next-map") ?? "base:freibad";

    private void DriveLoading()
    {
        ulong now = Time.GetTicksUsec();
        if (m_LastFrame != 0 && m_LoadingStep is 1 or 2)
        {
            m_Gaps.Add((now - m_LastFrame) / 1000.0);
            if (m_Gaps[^1] > NoticedMilliseconds)
            {
                GD.Print($"LOADING frame of {m_Gaps[^1]:0} ms at {(now / 1000000.0) - m_PhaseStart:0.00} s, {m_Main.Session?.Client.Status}, {(m_Main.Session?.LoadingProgress ?? 0) * 100:0} %");
            }
        }

        m_LastFrame = now;
        GameClient? client = m_Main.Session?.Client;
        string wanted = m_LoadingStep == 2 ? LoadingNextMap : LoadingMap;
        bool playing = m_Main.IsPlaying && client!.Life != 0 && client.Map.Id == wanted;
        switch (m_LoadingStep)
        {
            case 0 when m_Time > 1.5:
                BeginLoadingStep();
                m_Main.StartHosting();
                break;
            case 1 when playing && HasBeenPlaying(now):
                ReportGaps("start");
                m_Main.Session!.Host!.Ask(server => server.StartMap(LoadingNextMap));
                BeginLoadingStep();
                break;
            case 2 when playing && HasBeenPlaying(now):
                ReportGaps("change of the map");
                m_LoadingStep++;
                Finish(true, "start and change of the map measured");
                break;
        }
    }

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
