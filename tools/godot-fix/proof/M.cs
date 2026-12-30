using System;
using System.Reflection;
using System.Threading;
using Godot;

/// <summary>
/// Makes the fault in GodotSharp.dll show within a minute: many small values that only the finalizer releases,
/// while the runtime moves its memory all the time. The original crashes or hangs, the repaired one finishes.
/// </summary>
public partial class M : Node
{
    public override void _Ready()
    {
        bool repaired = false;
        foreach (AssemblyMetadataAttribute mark in typeof(Node).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            repaired |= mark.Key == "SubnetZero.GodotFix";
        GD.Print(repaired ? "GodotSharp.dll: repaired" : "GodotSharp.dll: original");
        bool stop = false;
        long made = 0;
        for (int thread = 0; thread < 2; thread++)
        {
            int seed = thread;
            Start(() =>
            {
                var random = new Random(seed);
                var alive = new object[4000];
                int count = 0;
                while (!Volatile.Read(ref stop))
                {
                    object value = (count++ % 4) switch
                    {
                        0 => new NodePath("a/b:c" + (count % 50)),
                        1 => new StringName("n" + (count % 500)),
                        2 => new Godot.Collections.Array { count },
                        _ => new byte[random.Next(16, 200)],
                    };
                    if (random.Next(4) == 0)
                        alive[random.Next(alive.Length)] = value;
                    if (count % 1000 == 0)
                        Interlocked.Add(ref made, 1000);
                }
            });
        }

        // Keeps every core busy, so that threads get interrupted at bad moments, as on a computer with other work.
        for (int core = 0; core < System.Environment.ProcessorCount; core++)
        {
            Start(() =>
            {
                while (!Volatile.Read(ref stop))
                    Thread.SpinWait(100);
            });
        }

        Start(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                Thread.Sleep(1);
                GC.Collect(1, GCCollectionMode.Forced, blocking: true, compacting: true);
            }
        });
        Thread.Sleep(60000);
        stop = true;
        Thread.Sleep(200);
        GD.Print($"finished: {made} values, {GC.CollectionCount(0)} clean-ups");
        GetTree().Quit();
    }

    private static void Start(ThreadStart work) => new Thread(work) { IsBackground = true }.Start();
}
