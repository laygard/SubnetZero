using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

/// <summary>Runs the parts of C# mods that belong on the computers of the players. The player has agreed to each of them.</summary>
public sealed class ClientMods : IDisposable
{
    private readonly CSharpLoader m_Loader = new();
    private readonly List<Context> m_Mods = [];

    /// <param name="failed">Called with a message for every library that does not work.</param>
    public ClientMods(IEnumerable<CSharpMod> libraries, Func<string, bool> isTrusted, Node scene, object client, Action<string> failed)
    {
        foreach (CSharpMod library in libraries)
        {
            try
            {
                IClientMod mod = m_Loader.Load<IClientMod>(library, isTrusted);
                var context = new Context(library.ModId, scene, client);
                m_Mods.Add(context);
                context.Guard(() => mod.Start(context));
            }
            catch (Exception exception) when (exception is ModException or IOException or UnauthorizedAccessException)
            {
                failed(exception.Message);
            }
        }
    }

    public void Update(double delta) => m_Mods.ForEach(mod => mod.Update(delta));

    public void Dispose()
    {
        m_Mods.ForEach(mod => mod.Close());
        m_Mods.Clear();
        m_Loader.Dispose();
    }

    private sealed class Context(string modId, Node scene, object client) : IClientModContext
    {
        private bool m_Failed;

        public event Action<double>? Updated;

        public event Action? Closed;

        public string ModId => modId;
        public object Scene => scene;
        public object Client => client;

        public void Log(string text) => GD.Print($"[{modId}] {text}");

        public void Update(double delta) => Guard(() => Updated?.Invoke(delta));

        public void Close() => Guard(() => Closed?.Invoke());

        public void Guard(Action action)
        {
            if (m_Failed)
            {
                return;
            }

            try
            {
                action();
            }
            catch (Exception exception)
            {
                // Any kind of error can come out of foreign code. The game goes on without it.
                m_Failed = true;
                GD.PushError($"[{modId}] {exception}");
            }
        }
    }
}
