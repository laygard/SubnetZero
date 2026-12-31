using System.Collections.Generic;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>
/// Lets the graphics card get to know a new world while the loading screen goes on. The engine collects everything that was built
/// and only translates it for the card when it draws something in 3D the next time, also what is hidden. As the loading screen has
/// no 3D, that was one single picture: half a minute without any sign of life at the very first start. So a tiny scene that
/// nobody sees asks for it here. The engine then translates on its own threads, and the main thread only has to wait if it draws
/// too early.
/// </summary>
public sealed partial class ShaderWarmUp : Node
{
    /// <summary>Usually everything is known already. Then nobody has to be told anything.</summary>
    private const double NoticedSeconds = 3;

    /// <summary>Something is wrong then, and a picture that stands still is better than waiting for ever.</summary>
    private const double Patience = 180;

    /// <summary>New things may ask for more. They get known in a few rounds.</summary>
    private const int MostRounds = 4;

    /// <summary>The last ones are still at work when the first free thread reports that nothing is left to begin.</summary>
    private const double SecondsForLast = 0.4;

    /// <summary>Reflections and the like need a few pixels.</summary>
    private const int Pixels = 64;

    /// <summary>Something of the engine that any of its threads may call.</summary>
    private static readonly RefCounted m_Marker = new();

    /// <summary>Marks of loadings that were cancelled. The engine wants to hear that somebody saw the end of each.</summary>
    private static readonly List<long> m_Abandoned = [];
    private long m_Task = -1;
    private bool m_KnowsEffects;

    /// <summary>True as soon as it takes longer than usual, which only happens at the first start and after an update of the driver.</summary>
    public bool IsLong => Seconds > NoticedSeconds;

    /// <summary>For how long it has been at work.</summary>
    public double Seconds { get; private set; }

    /// <summary>
    /// The engine translates every material for the effects that are in use. If it learned of one later, it would begin again with
    /// all of them, so it sees the effects before there are any materials. To be called before the map is built.
    /// </summary>
    /// <param name="graphics">What is switched on.</param>
    public IEnumerable<LoadStep> LearnEffects(Viewport like, GraphicsChoice graphics)
    {
        if (m_KnowsEffects || !WorldView.HasEverything)
        {
            yield break;
        }

        m_KnowsEffects = true;
        // One by one, because each of them has programs of its own that the main thread waits for.
        var environment = new Environment { BackgroundMode = Environment.BGMode.Color };
        (GraphicsPart Part, System.Action Add)[] effects =
        [
            (GraphicsParts.Corners, () => environment.SsaoEnabled = true),
            (GraphicsParts.NearLight, () => environment.SsilEnabled = true),
            (GraphicsParts.Glow, () => environment.GlowEnabled = true),
            (GraphicsParts.Reflections, () => environment.SsrEnabled = true),
            (GraphicsParts.Haze, () => environment.VolumetricFogEnabled = true),
            (GraphicsParts.BouncedLight, () => environment.SdfgiEnabled = true),
        ];
        Mark("effects");
        ulong start = Time.GetTicksMsec();
        foreach ((GraphicsPart part, System.Action add) in effects)
        {
            if (graphics[part] == 0)
            {
                continue;
            }

            add();
            foreach (LoadStep step in WaitForThreads(start))
            {
                yield return step;
            }

            foreach (LoadStep step in Draw(like, environment))
            {
                yield return step;
            }

            Mark("knows " + part.Id);
        }

        Seconds = 0;
    }

    /// <summary>Goes on until the engine has translated everything that exists now.</summary>
    public IEnumerable<LoadStep> Run(Viewport like)
    {
        if (!WorldView.HasEverything)
        {
            yield break;
        }

        ulong start = Time.GetTicksMsec();
        ulong asked = 0;
        Seconds = 0;
        for (int round = 0; round < MostRounds; round++)
        {
            Mark("round " + round);
            // First the shaders themselves, then what the card makes of them. The tiny picture has to wait for the shaders.
            foreach (LoadStep step in WaitForThreads(start))
            {
                yield return step;
            }

            Mark("threads done");
            foreach (LoadStep step in Draw(like, null))
            {
                yield return step;
            }

            ulong now = Asked();
            if (now == asked)
            {
                break;
            }

            asked = now;
        }

        Seconds = 0;
        Mark("ready");
    }

    /// <summary>Nothing may be left behind if the loading was cancelled.</summary>
    public override void _ExitTree() => Forget();

    /// <summary>How much the engine wanted to translate so far.</summary>
    private static ulong Asked() => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface)
        + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh);

    /// <summary>With "--marks" the tests write down when a step was finished and how much the engine had to translate until then. "draw" should stay 0: somebody waited for those.</summary>
    public static void Mark(string what)
    {
        if (AutoTest.Switch("--marks"))
        {
            ulong Of(RenderingServer.RenderingInfo info) => RenderingServer.GetRenderingInfo(info);
            GD.Print($"MARK {Time.GetTicksMsec() / 1000.0:0.00} {what}: canvas {Of(RenderingServer.RenderingInfo.PipelineCompilationsCanvas)} mesh {Of(RenderingServer.RenderingInfo.PipelineCompilationsMesh)} surface {Of(RenderingServer.RenderingInfo.PipelineCompilationsSurface)} draw {Of(RenderingServer.RenderingInfo.PipelineCompilationsDraw)} special {Of(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization)}");
        }
    }

    private static double SecondsSince(ulong start) => (Time.GetTicksMsec() - start) / 1000.0;

    /// <summary>One picture of nothing, with the same effects as the real ones.</summary>
    private IEnumerable<LoadStep> Draw(Viewport like, Environment? environment)
    {
        var stage = new SubViewport
        {
            Size = new Vector2I(Pixels, Pixels), OwnWorld3D = true, Msaa3D = like.Msaa3D, UseTaa = like.UseTaa || like.Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        stage.AddChild(new Camera3D { Environment = environment, Current = true });
        // Lamps need a kind of shadow of their own.
        stage.AddChild(new OmniLight3D { ShadowEnabled = true, Position = new Vector3(0, 0, -2) });
        AddChild(stage);
        try
        {
            // It has no picture before the first of these ends.
            yield return LoadStep.Wait;
            yield return LoadStep.Wait;
        }
        finally
        {
            stage.QueueFree();
        }
    }

    /// <summary>The engine works through its list one by one. So everything before a mark has begun as soon as somebody reaches it.</summary>
    private IEnumerable<LoadStep> WaitForThreads(ulong start)
    {
        Forget();
        m_Task = WorkerThreadPool.AddTask(new Callable(m_Marker, RefCounted.MethodName.GetReferenceCount), highPriority: true);
        ulong began = Time.GetTicksMsec();
        bool waited = false;
        while (!WorkerThreadPool.IsTaskCompleted(m_Task) && SecondsSince(start) < Patience)
        {
            Seconds = SecondsSince(start);
            waited = SecondsSince(began) > SecondsForLast;
            yield return LoadStep.Wait;
        }

        ulong reached = Time.GetTicksMsec();
        while (waited && SecondsSince(reached) < SecondsForLast)
        {
            yield return LoadStep.Wait;
        }
    }

    private void Forget()
    {
        if (m_Task >= 0)
        {
            m_Abandoned.Add(m_Task);
            m_Task = -1;
        }

        // Never waits: whoever cancels or closes the window wants to be gone at once.
        foreach (long task in m_Abandoned.FindAll(WorkerThreadPool.IsTaskCompleted))
        {
            WorkerThreadPool.WaitForTaskCompletion(task);
            m_Abandoned.Remove(task);
        }
    }
}
