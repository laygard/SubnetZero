using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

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

    /// <summary>The match also works without what is still missing then.</summary>
    private const double PatienceForMore = 30;

    /// <summary>New things may ask for more. They get known in a few rounds.</summary>
    private const int MostRounds = 4;

    /// <summary>Reflections and the like need a few pixels.</summary>
    private const int Pixels = 128;

    /// <summary>If all begin together, a picture that needs one of them waits behind the others.</summary>
    private const int ShadersAtOnce = 6;

    /// <summary>Shares of the time before anything is loaded, about as measured. The rest is for the kinds of materials.</summary>
    private const double ShareOfEffects = 0.4;
    private const double ShareOfShaders = 0.4;

    /// <summary>As measured on a real graphics card at the very first start.</summary>
    private const double PipelinesPerShaders = 1.7;

    /// <summary>In seconds, for the first visit to a map.</summary>
    private const double ShortestGuess = 4;

    /// <summary>How far the bar gets in the guessed time. If it takes longer, the rest goes slower and slower.</summary>
    private const double ShareInTime = 0.9;

    /// <summary>Something of the engine that any of its threads may call.</summary>
    private static readonly RefCounted m_Marker = new();

    /// <summary>Tasks that are of no more use. The engine wants to hear that somebody saw the end of each.</summary>
    private static readonly List<(long Task, Semaphore Gate)> m_Abandoned = [];
    private readonly List<long> m_Holding = [];
    private Semaphore m_Gate = new();
    private BackgroundWork? m_Shaders;

    /// <summary>Next to what the engine has translated, so that both disappear together.</summary>
    private const string KnownCardFile = "user://shader_cache/known_card.txt";
    private long m_Task = -1;
    private bool m_KnowsEffects;
    private double m_ShaderSeconds;

    /// <summary>True as soon as it takes longer than usual, which only happens at the first start and after an update of the driver.</summary>
    public bool IsLong => Seconds > NoticedSeconds;

    /// <summary>No map was ever finished with this version on this graphics card. Its driver then translates everything for the first time.</summary>
    public bool IsNewCard { get; private set; } = WorldView.HasEverything && (!FileAccess.FileExists(KnownCardFile) || FileAccess.GetFileAsString(KnownCardFile) != CardName);

    private static string CardName => $"{RenderingServer.GetVideoAdapterName()}, {RenderingServer.GetVideoAdapterApiVersion()}, {Protocol.GameVersion}";

    /// <summary>For how long it has been at work.</summary>
    public double Seconds { get; private set; }

    /// <summary>
    /// The engine translates every material for the effects that are in use. If it learns of one later, it begins again with all of
    /// them and waits for that in the same picture. So it has to see the effects before anything is loaded.
    /// </summary>
    /// <param name="graphics">What is switched on.</param>
    /// <param name="finish">Hears of every share of the work that is finished. All of them together are 1.</param>
    public IEnumerable<LoadStep> LearnEffects(Viewport like, GraphicsChoice graphics, System.Action<double> finish)
    {
        if (m_KnowsEffects || !WorldView.HasEverything)
        {
            yield break;
        }

        m_KnowsEffects = true;
        var environment = new Environment { BackgroundMode = Environment.BGMode.Color };
        Viewport.Scaling3DModeEnum scaling = Viewport.Scaling3DModeEnum.Bilinear;
        bool moves = false;
        (bool IsOn, System.Action Add)[] effects =
        [
            (true, () => { }),
            // For both the engine has to know how everything moves, which is a second set of programs.
            (NeedsMovement(like), () => moves = true),
            (graphics[GraphicsParts.Corners] > 0, () => environment.SsaoEnabled = true),
            (graphics[GraphicsParts.NearLight] > 0, () => environment.SsilEnabled = true),
            (graphics[GraphicsParts.Glow] > 0, () => environment.GlowEnabled = true),
            (graphics[GraphicsParts.Reflections] > 0, () => environment.SsrEnabled = true),
            (graphics[GraphicsParts.Haze] > 0, () => environment.VolumetricFogEnabled = true),
            (graphics[GraphicsParts.BouncedLight] > 0, () => environment.SdfgiEnabled = true),
            (like.Scaling3DMode != scaling, () => scaling = like.Scaling3DMode),
        ];
        Mark("effects");
        ulong start = Time.GetTicksMsec();
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].IsOn)
            {
                effects[i].Add();
            }

            // Each has programs of its own that the main thread waits for. If they are new, every one gets a picture of its own.
            if (IsNewCard ? !effects[i].IsOn : i < effects.Length - 1)
            {
                continue;
            }

            foreach (LoadStep step in WaitForThreads(start).Concat(Draw(like, environment, scaling, moves)))
            {
                yield return step;
            }

            finish(ShareOfEffects / effects.Count(effect => effect.IsOn));
            Mark("knows effect " + i);
        }

        // Before anything is loaded, because the main thread waits for the shader of every new material.
        IReadOnlyCollection<LoadWork> shaders = ShaderPrograms.Prepare();
        if (!IsNewCard)
        {
            ShaderPrograms.Release();
        }
        else
        {
            foreach (LoadWork[] few in shaders.Chunk(ShadersAtOnce))
            {
                m_Shaders = new BackgroundWork(few);
                while (!m_Shaders.IsDone)
                {
                    Seconds = SecondsSince(start);
                    if (!m_Shaders.TryStore(out _))
                    {
                        yield return LoadStep.Wait;
                    }
                }

                foreach (LoadStep step in WaitForThreads(start))
                {
                    yield return step;
                }

                finish(ShareOfShaders * few.Length / shaders.Count);
            }

            Mark("read shaders");
            foreach (LoadStep step in ShaderPrograms.PrepareKinds())
            {
                Seconds = SecondsSince(start);
                yield return step;
                finish((1 - ShareOfEffects - ShareOfShaders) / ShaderPrograms.Kinds);
            }

            m_ShaderSeconds = SecondsSince(start);
            Mark("knows shaders");
        }

        Seconds = 0;
    }

    /// <summary>Waits for more programs, which somebody names in the background.</summary>
    public IEnumerable<LoadStep> Learn(System.Threading.Tasks.Task naming)
    {
        ulong start = Time.GetTicksMsec();
        while (!naming.IsCompleted)
        {
            Seconds = SecondsSince(start);
            yield return LoadStep.Wait;
        }

        foreach (LoadStep step in WaitForThreads(start))
        {
            yield return step;
        }

        m_ShaderSeconds += SecondsSince(start);
        Seconds = 0;
        Mark("knows programs for rays");
    }

    /// <summary>Goes on until the engine has translated everything that exists now.</summary>
    /// <param name="sky">Every map may have another one.</param>
    /// <param name="finish">Hears of every share of the work that is finished. All of them together are 1.</param>
    public IEnumerable<LoadStep> Run(Viewport like, Sky? sky, System.Action<double> finish) =>
        // The engine does not say how far it is, but this takes about as long in relation to the shaders on every computer.
        Tell(Translate(like, sky), Mathf.Max(ShortestGuess, m_ShaderSeconds * PipelinesPerShaders), finish);

    /// <param name="guess">Seconds that it will probably take. The bar gets slower after that, but never stands still.</param>
    private IEnumerable<LoadStep> Tell(IEnumerable<LoadStep> steps, double guess, System.Action<double> finish)
    {
        double told = 0;
        foreach (LoadStep step in steps)
        {
            double time = Seconds / guess;
            double share = time < 1 ? time * ShareInTime : 1 - ((1 - ShareInTime) / time);
            finish(Mathf.Max(0, share - told));
            told = Mathf.Max(told, share);
            yield return step;
        }

        finish(1 - told);
    }

    private IEnumerable<LoadStep> Translate(Viewport like, Sky? sky)
    {
        if (!WorldView.HasEverything)
        {
            yield break;
        }

        ulong start = Time.GetTicksMsec();
        ulong asked = 0;
        Seconds = 0;
        var above = new Environment { BackgroundMode = Environment.BGMode.Sky, Sky = sky };
        for (int round = 0; round < MostRounds; round++)
        {
            Mark("round " + round);
            // First the shaders themselves, then what the card makes of them. The tiny picture has to wait for the shaders.
            foreach (LoadStep step in WaitForThreads(start))
            {
                yield return step;
            }

            Mark("threads done");
            foreach (LoadStep step in Draw(like, round == 0 ? above : null, Viewport.Scaling3DModeEnum.Bilinear, NeedsMovement(like)))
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

        // The first pictures of the map take long on a new card, too.
        Seconds = IsNewCard ? Seconds : 0;
        Mark("ready");
    }

    /// <summary>
    /// The first pictures of a map ask for faster forms of many programs, which the engine makes one after the other. Nobody has to wait
    /// for them, but until they are finished they keep the processor and the driver busy, so the match would begin with a stutter.
    /// </summary>
    /// <param name="finish">As for <see cref="Run"/>.</param>
    public IEnumerable<LoadStep> Finish(System.Action<double> finish) => Tell(WaitForMore(), ShortestGuess, finish);

    private IEnumerable<LoadStep> WaitForMore()
    {
        ulong start = Time.GetTicksMsec();
        foreach (LoadStep step in WorldView.HasEverything ? WaitForThreads(start, patience: PatienceForMore, all: true) : [])
        {
            yield return step;
        }

        Seconds = 0;
        Mark("finished");
    }

    /// <summary>A map is ready, so the next start will be a quick one.</summary>
    public void RememberCard()
    {
        if (!IsNewCard)
        {
            return;
        }

        IsNewCard = false;
        Seconds = 0;
        ShaderPrograms.Release();
        DirAccess.MakeDirRecursiveAbsolute(KnownCardFile.GetBaseDir());
        using FileAccess? file = FileAccess.Open(KnownCardFile, FileAccess.ModeFlags.Write);
        // Without it the next start only says once more that it takes longer.
        file?.StoreString(CardName);
    }

    /// <summary>Nothing may be left behind if the loading was cancelled.</summary>
    public override void _ExitTree()
    {
        if (AutoTest.Switch("--marks"))
        {
            GetTree().NodeAdded -= Meet;
        }

        m_Shaders?.Dispose();
        Forget();
    }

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

    /// <summary>With "--marks": how long something took that one picture had to wait for.</summary>
    /// <param name="start">From <see cref="Time.GetTicksUsec"/>, and the start of the next step afterwards.</param>
    public static void MarkWork(ref ulong start, string what)
    {
        const ulong shortest = 3000;
        ulong now = Time.GetTicksUsec();
        if (now - start > shortest && AutoTest.Switch("--marks"))
        {
            GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"WORK {now / 1e6:0.00} {(now - start) / 1000.0:0} ms for {what}"));
        }

        start = now;
    }

    private static ulong m_LastPicture;
    private static ulong m_LastWaits;
    private static double m_LastPause;

    /// <summary>Everything that the graphics card needs a program of its own for, only with "--marks", and what of it was new since the last report.</summary>
    private static readonly HashSet<string> m_Looks = [];
    private static readonly List<string> m_NewLooks = [];
    private readonly Queue<(ulong Since, GeometryInstance3D Node)> m_NewNodes = [];

    /// <summary>With "--marks" the tests also learn what appeared right before somebody had to wait.</summary>
    public override void _Ready()
    {
        if (AutoTest.Switch("--marks"))
        {
            GetTree().NodeAdded += Meet;
        }
    }

    private void Meet(Node node)
    {
        if (node is GeometryInstance3D shown)
        {
            NoteLooks(shown);
            m_NewNodes.Enqueue((Engine.GetProcessFrames(), shown));
        }
    }

    public override void _Process(double delta)
    {
        // Many get their materials only after they were hung up.
        while (m_NewNodes.TryPeek(out (ulong Since, GeometryInstance3D Node) first) && first.Since + 4 < Engine.GetProcessFrames())
        {
            if (IsInstanceValid(m_NewNodes.Dequeue().Node))
            {
                NoteLooks(first.Node);
            }
        }
    }

    private static void NoteLooks(GeometryInstance3D node)
    {
        Mesh? mesh = (node as MeshInstance3D)?.Mesh ?? (node as MultiMeshInstance3D)?.Multimesh?.Mesh ?? (node as CpuParticles3D)?.Mesh;
        for (int i = 0; i < (mesh?.GetSurfaceCount() ?? 0); i++)
        {
            Material? material = (node as MeshInstance3D)?.GetActiveMaterial(i) ?? node.MaterialOverride ?? mesh!.SurfaceGetMaterial(i);
            string look = material switch
            {
                ShaderMaterial { Shader: Shader shader } => "shader " + shader.GetInstanceId(),
                StandardMaterial3D usual => (PlainSurface.Has(usual) ? "for rays " : "of the engine ") + ShaderPrograms.KindOf(usual),
                _ => "nothing",
            };
            look += $" format {(mesh is ArrayMesh shape ? (long)shape.SurfaceGetFormat(i) : 0):x} {(node is MeshInstance3D { Skin: not null } ? "skin" : node.GetClass())}";
            if (m_Looks.Add(look))
            {
                m_NewLooks.Add($"[{node.Name}/{material?.ResourceName}: {look}]");
            }
        }
    }

    /// <summary>With "--marks", for every picture of a match: writes down the long ones with everything that could be the reason.</summary>
    public static void MarkLongPicture(string what)
    {
        if (!AutoTest.Switch("--marks"))
        {
            return;
        }

        // What is seen at once has to wait for these, too. The engine only counts somebody under "draw" who was not announced before.
        ulong waits = Asked() + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw);
        if (waits != m_LastWaits)
        {
            (ulong more, m_LastWaits) = (waits - m_LastWaits, waits);
            Mark($"{more} late programs for {string.Join(", ", m_NewLooks)}");
            m_NewLooks.Clear();
        }

        const ulong longest = 40000;
        ulong now = Time.GetTicksUsec(), last = m_LastPicture;
        double pause = System.GC.GetTotalPauseDuration().TotalMilliseconds;
        if (last > 0 && now - last > longest)
        {
            ulong Of(RenderingServer.RenderingInfo info) => RenderingServer.GetRenderingInfo(info);
            Mark(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"long picture {(now - last) / 1000.0:0} ms, {what}, collected {pause - m_LastPause:0} ms, draws {Of(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}, memory {Of(RenderingServer.RenderingInfo.VideoMemUsed) >> 20} MB"));
        }

        (m_LastPicture, m_LastPause) = (now, pause);
    }

    private static bool NeedsMovement(Viewport view) => view.UseTaa || view.Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2;

    private static double SecondsSince(ulong start) => (Time.GetTicksMsec() - start) / 1000.0;

    /// <summary>One picture of nothing, with the same effects as the real ones.</summary>
    private IEnumerable<LoadStep> Draw(Viewport like, Environment? environment, Viewport.Scaling3DModeEnum scaling, bool moves)
    {
        var stage = new SubViewport
        {
            Size = new Vector2I(Pixels, Pixels), OwnWorld3D = true, Msaa3D = like.Msaa3D, Scaling3DMode = scaling, Scaling3DScale = like.Scaling3DScale,
            // The engine refuses both at once.
            UseTaa = moves && scaling != Viewport.Scaling3DModeEnum.Fsr2,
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

    /// <summary>
    /// The engine works through its list one by one, but whoever took the last ones may need seconds for them. So all of its threads
    /// except one are held as soon as they have nothing left to do. The mark behind them is only reached when that one is free, too.
    /// </summary>
    /// <param name="all">Also for what the engine does without any hurry. That has a list of its own, and only some of the threads work on it.</param>
    private IEnumerable<LoadStep> WaitForThreads(ulong start, double patience = Patience, bool all = false)
    {
        Forget();
        m_Gate = new Semaphore();
        for (int i = 1; i < (all ? CalmThreads : Threads); i++)
        {
            m_Holding.Add(WorkerThreadPool.AddTask(new Callable(m_Gate, Semaphore.MethodName.Wait), highPriority: !all));
        }

        m_Task = WorkerThreadPool.AddTask(new Callable(m_Marker, RefCounted.MethodName.GetReferenceCount), highPriority: !all);
        while (!WorkerThreadPool.IsTaskCompleted(m_Task) && SecondsSince(start) < patience)
        {
            Seconds = SecondsSince(start);
            yield return LoadStep.Wait;
        }

        Forget();
    }

    /// <summary>How many the engine has. It decides that at the start.</summary>
    private static int Threads
    {
        get
        {
            int wanted = ProjectSettings.GetSetting("threading/worker_pool/max_threads", -1).AsInt32();
            return wanted < 0 ? OS.GetProcessorCount() : wanted;
        }
    }

    /// <summary>How many of them may do what has no hurry, as the engine decides it.</summary>
    private static int CalmThreads => Mathf.Clamp((int)(Threads * ProjectSettings.GetSetting("threading/worker_pool/low_priority_thread_ratio", 0.3f).AsSingle()), 1, Mathf.Max(1, Threads - 1));

    private void Forget()
    {
        foreach (long task in m_Holding)
        {
            m_Gate.Post();
            m_Abandoned.Add((task, m_Gate));
        }

        m_Holding.Clear();
        if (m_Task >= 0)
        {
            m_Abandoned.Add((m_Task, m_Gate));
            m_Task = -1;
        }

        // Never waits: whoever cancels or closes the window wants to be gone at once.
        foreach ((long Task, Semaphore Gate) done in m_Abandoned.FindAll(entry => WorkerThreadPool.IsTaskCompleted(entry.Task)))
        {
            WorkerThreadPool.WaitForTaskCompletion(done.Task);
            m_Abandoned.Remove(done);
        }
    }
}
