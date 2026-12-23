using System;
using System.IO;
using System.Text;
using System.Threading;

namespace SubnetZero.DedicatedServer;

/// <summary>Writes to the console and, if wanted, to a file that never grows without end. Can be used from any thread.</summary>
internal sealed class ServerLog : IDisposable
{
    private readonly Lock m_Lock = new();
    private readonly Action<string> m_Console;
    private readonly string m_Path;
    private readonly long m_MaxBytes;
    private readonly int m_Files;
    private FileStream? m_Stream;

    /// <param name="path">Empty for no file.</param>
    /// <param name="files">Number of files that are kept, including the current one.</param>
    /// <exception cref="IOException">The file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be written.</exception>
    public ServerLog(Action<string> console, string path = "", long maxBytes = 10 << 20, int files = 5)
    {
        m_Console = console;
        m_Path = path;
        m_MaxBytes = maxBytes;
        m_Files = files;
        if (path.Length > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            m_Stream = Open();
        }
    }

    public void Write(string text)
    {
        lock (m_Lock)
        {
            m_Console($"{DateTime.Now:HH:mm:ss} {text}");
            try
            {
                WriteToFile($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A full disk is no reason to end the match.
                m_Stream?.Dispose();
                m_Stream = null;
                m_Console(Texts.LogFailed(exception.Message));
            }
        }
    }

    public void Dispose()
    {
        lock (m_Lock)
        {
            m_Stream?.Dispose();
            m_Stream = null;
        }
    }

    /// <summary>server.log becomes server.1.log, server.1.log becomes server.2.log and so on.</summary>
    private string OldFile(int number) => Path.ChangeExtension(m_Path, $".{number}{Path.GetExtension(m_Path)}");

    private void WriteToFile(string line)
    {
        if (m_Stream is null)
        {
            return;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(line);
        if (m_Stream.Length > 0 && m_Stream.Length + bytes.Length > m_MaxBytes)
        {
            Rotate();
        }

        m_Stream.Write(bytes);
        m_Stream.Flush();
    }

    private void Rotate()
    {
        m_Stream!.Dispose();
        if (m_Files == 1)
        {
            File.Delete(m_Path);
        }

        for (int number = m_Files - 1; number > 0; number--)
        {
            string from = number == 1 ? m_Path : OldFile(number - 1);
            if (File.Exists(from))
            {
                File.Move(from, OldFile(number), overwrite: true);
            }
        }

        m_Stream = Open();
    }

    /// <summary>Others may read the file while the server is running.</summary>
    private FileStream Open() => new(m_Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
}
