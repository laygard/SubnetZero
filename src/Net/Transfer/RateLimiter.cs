using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace SubnetZero.Net;

/// <summary>Keeps transfers from taking the whole network away from a running game. Shared by all connections of one sender.</summary>
internal sealed class RateLimiter(double bytesPerSecond)
{
    private const double BurstSeconds = 0.1;

    private readonly Lock m_Lock = new();
    private long m_FreeAt = Stopwatch.GetTimestamp();

    /// <summary>0 for no limit. Can change at any time.</summary>
    public double BytesPerSecond { get; set; } = bytesPerSecond;

    /// <summary>Waits until this many bytes may be sent.</summary>
    public async ValueTask TakeAsync(int bytes, CancellationToken stop)
    {
        double rate = BytesPerSecond;
        if (rate <= 0)
        {
            return;
        }

        double wait;
        lock (m_Lock)
        {
            long now = Stopwatch.GetTimestamp();
            m_FreeAt = Math.Max(m_FreeAt, now - (long)(BurstSeconds * Stopwatch.Frequency)) + (long)(bytes / rate * Stopwatch.Frequency);
            wait = (double)(m_FreeAt - now) / Stopwatch.Frequency;
        }

        if (wait > 0.002)
        {
            await Task.Delay(TimeSpan.FromSeconds(wait), stop);
        }
    }
}
