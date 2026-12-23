using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace SubnetZero.Net;

/// <summary>Access to the running server from other threads.</summary>
public sealed partial class ServerHost
{
    private readonly ConcurrentQueue<Action<GameServer>> m_Questions = new();

    /// <summary>Other mods wait for the end of the match.</summary>
    public bool ModChangePending => m_Next is not null;

    /// <summary>Runs something between two ticks on the thread of the server and waits for the result. Keep it short, the match stands still meanwhile.</summary>
    /// <exception cref="ObjectDisposedException">The server has stopped.</exception>
    public T Ask<T>(Func<GameServer, T> question)
    {
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        m_Questions.Enqueue(server =>
        {
            try
            {
                answer.SetResult(question(server));
            }
            catch (Exception exception)
            {
                // Belongs to whoever asked. The match goes on.
                answer.SetException(exception);
            }
        });
        while (Task.WaitAny([answer.Task], 100) < 0)
        {
            if (!m_Thread.IsAlive && !answer.Task.IsCompleted)
            {
                throw new ObjectDisposedException(nameof(ServerHost));
            }
        }

        return answer.Task.GetAwaiter().GetResult();
    }

    private void AnswerQuestions(GameServer server)
    {
        while (m_Questions.TryDequeue(out Action<GameServer>? question))
        {
            question(server);
        }
    }

    /// <summary>Rules that change while other mods wait for the end of the match must not get lost with the old server.</summary>
    private void ChangeSettingsOfPlan(Core.GameSettings settings)
    {
        while (m_Next is Plan plan)
        {
            Plan changed = plan with { Settings = settings with { MapId = plan.Settings.MapId, ModeId = plan.Settings.ModeId } };
            if (ReferenceEquals(Interlocked.CompareExchange(ref m_Next, changed, plan), plan))
            {
                return;
            }
        }
    }
}
