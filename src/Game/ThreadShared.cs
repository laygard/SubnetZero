using Godot;

namespace SubnetZero.Game;

/// <summary>
/// Makes pictures, shaders and materials safe for several threads at once. As long as only C# holds such a thing, the engine keeps
/// a weak handle to it, and a strong one from the first use to the last. It swaps the two without a lock, so two threads that both
/// are the first or the last ones to use it can crash the game (Godot 4.8, _instance_binding_reference_callback in csharp_script.cpp).
/// Held here, it is always in use, and nothing is swapped any more.
/// </summary>
internal sealed class ThreadShared
{
    private readonly Godot.Collections.Array m_Held = [];

    /// <summary>To be called before any other thread gets to know the thing.</summary>
    public T Hold<T>(T thing)
        where T : RefCounted
    {
        lock (m_Held)
        {
            m_Held.Add(thing);
        }

        return thing;
    }

    /// <summary>Only when no other thread uses any of it any more.</summary>
    public void Clear()
    {
        lock (m_Held)
        {
            m_Held.Clear();
        }
    }
}
