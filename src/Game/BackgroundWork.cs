using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;

namespace SubnetZero.Game;

/// <summary>One thing to load, such as a file.</summary>
/// <param name="Weight">Share of the whole work, compared to the others.</param>
/// <param name="Run">Runs in the background and must not touch anything that is shared or already on the screen.</param>
public sealed record LoadWork(double Weight, Func<LoadResult> Run);

/// <param name="Store">Takes over the result. Runs in the main thread.</param>
/// <param name="Discard">Called instead if nobody wants it any more. Runs in any thread.</param>
public sealed record LoadResult(Action Store, Action? Discard = null);

/// <summary>Does work on a few threads and hands over the results one by one to the main thread.</summary>
public sealed class BackgroundWork : IDisposable
{
    private const int MostThreads = 4;
    private const double PatienceAtTheEnd = 8;

    private static readonly ConcurrentDictionary<Thread, BackgroundWork> m_Running = [];
    private static readonly ConcurrentDictionary<Task, bool> m_Single = [];

    private readonly ConcurrentQueue<LoadWork> m_Waiting;
    private readonly ConcurrentQueue<(double Weight, LoadResult Result)> m_Finished = [];
    private volatile bool m_Stopped;
    private int m_Left;

    public BackgroundWork(IReadOnlyCollection<LoadWork> work)
    {
        m_Waiting = new ConcurrentQueue<LoadWork>(work);
        m_Left = work.Count;
        // The picture, and often a server as well, need some of the processor for themselves.
        int threads = Math.Min(work.Count, Math.Clamp(System.Environment.ProcessorCount / 2, 1, MostThreads));
        for (int i = 0; i < threads; i++)
        {
            var thread = new Thread(Work) { IsBackground = true, Name = "Loading", Priority = ThreadPriority.BelowNormal };
            m_Running[thread] = this;
            thread.Start();
        }
    }

    /// <summary>Everything is done and taken over.</summary>
    public bool IsDone => m_Left == 0;

    /// <summary>Takes over one result. False if none is ready at the moment.</summary>
    public bool TryStore(out double weight)
    {
        weight = 0;
        if (m_Stopped || !m_Finished.TryDequeue(out (double Weight, LoadResult Result) next))
        {
            return false;
        }

        m_Left--;
        weight = next.Weight;
        next.Result.Store();
        return true;
    }

    /// <summary>Does not wait. What is being read at this moment is thrown away as soon as it is there.</summary>
    public void Dispose()
    {
        m_Stopped = true;
        DiscardFinished();
    }

    /// <summary>One single thing in the background that uses the engine, such as reading a picture. The game waits for it before it closes.</summary>
    public static Task<T> Start<T>(Func<T> work)
    {
        Task<T> task = Task.Run(work);
        m_Single[task] = true;
        task.ContinueWith(done => m_Single.TryRemove(done, out _), TaskScheduler.Default);
        return task;
    }

    /// <inheritdoc cref="Start{T}(Func{T})"/>
    public static Task Start(Action work) => Start(() =>
    {
        work();
        return true;
    });

    /// <summary>The game closes, so nobody waits for a result any more.</summary>
    public static bool IsStopping { get; private set; }

    /// <summary>Before the game closes: the engine must not disappear while a thread still uses it.</summary>
    public static void StopAll()
    {
        IsStopping = true;
        foreach (BackgroundWork work in m_Running.Values)
        {
            work.Dispose();
        }

        ulong start = Time.GetTicksMsec();
        while ((!m_Running.IsEmpty || m_Single.Keys.Any(task => !task.IsCompleted)) && Time.GetTicksMsec() - start < PatienceAtTheEnd * 1000)
        {
            // They may be waiting for the graphics card, which only answers while the main thread asks it to.
            RenderingServer.ForceSync();
            Thread.Sleep(5);
        }
    }

    private void Work()
    {
        try
        {
            while (!m_Stopped && m_Waiting.TryDequeue(out LoadWork? next))
            {
                LoadResult result;
                try
                {
                    result = next.Run();
                }
                catch (Exception exception)
                {
                    // Reported there, where everything else is reported.
                    result = new LoadResult(() => GD.PushError(exception.ToString()));
                }

                m_Finished.Enqueue((next.Weight, result));
            }

            if (m_Stopped)
            {
                DiscardFinished();
            }
        }
        finally
        {
            m_Running.TryRemove(Thread.CurrentThread, out _);
        }
    }

    private void DiscardFinished()
    {
        while (m_Finished.TryDequeue(out (double Weight, LoadResult Result) unwanted))
        {
            unwanted.Result.Discard?.Invoke();
        }
    }
}
