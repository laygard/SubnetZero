using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using Godot.Collections;

namespace SubnetZero.Game;

/// <summary>
/// The shape of a map as rays of the graphics card see it. Everything that never moves is one large piece. Things and walls that can
/// break are pieces of their own, and players are simple bodies. Each triangle knows where it faces and what color it has on average.
/// It is read from the finished map over many pictures, so nobody has to wait for it.
/// </summary>
public sealed class RayScene
{
    /// <summary>Share of the time of one picture, for reading shapes back from the engine.</summary>
    private const double Patience = 0.2;

    /// <summary>In meters. Smaller loose things change nothing about the light.</summary>
    private const float Smallest = 0.35f;
    /// <summary>Which rays find a piece. Only those that ask for water find it, light goes through.</summary>
    private const byte Solid = 1, Water = 2;

    private const int MaxPieces = 2048;
    private const int MaxBodies = 40;
    private const int MaxLooks = 255;

    /// <summary>What never moves, and water that never moves.</summary>
    private const int MaxStill = 8;
    private const int MostInstances = MaxPieces + MaxBodies + MaxStill;

    /// <summary>In pictures. A new shape only takes part once the graphics card has surely finished building it, whatever else it does.</summary>
    private const int BuildTime = 4;

    /// <summary>In meters. Nothing real is that far away, and rays into such a world never have to be sent.</summary>
    private const float Farthest = 100_000;

    /// <summary>Two for each triangle.</summary>
    private const int MoreFaces = 1 << 18;

    private const RenderingDevice.BufferCreationBits Geometry = RenderingDevice.BufferCreationBits.DeviceAddressBit | RenderingDevice.BufferCreationBits.AccelerationStructureBuildInputReadOnlyBit;

    /// <summary>Shapes that the game made itself. Asking the engine for one means waiting until the graphics card has nothing left to do, several times.</summary>
    private static readonly ConditionalWeakTable<Mesh, List<(Vector3[] Places, Color[] Tints)>> m_Made = [];

    /// <summary>The same for shapes from files, which are still in the main memory, and for what was cut out of them.</summary>
    private static readonly ConditionalWeakTable<Mesh, Func<int, Godot.Collections.Array>> m_Sources = [];

    /// <summary>How many shapes are converted at once.</summary>
    private const int MostAtOnce = 12;

    /// <summary>A surface of a shape. Opening it takes a while, so that belongs into the background.</summary>
    private sealed record Raw(Func<Corners> Open, int Look, Transform3D Space, bool IsWater);

    private sealed record Corners(Vector3[] Places, int[] Order, Color[]? Tints);

    /// <summary>What the graphics card gets: corners, three numbers per triangle, and what each triangle looks like.</summary>
    private sealed record Shape(float[] Places, int[] Order, uint[] Faces);

    private sealed class Piece(MeshInstance3D node)
    {
        public MeshInstance3D Node { get; } = node;
        public RDAccelerationStructureInstance? Instance { get; set; }
        public Transform3D Space { get; set; }
        public bool IsSeen { get; set; }
        public bool IsWater { get; init; } = node.Mesh is { } mesh && mesh.GetSurfaceCount() > 0 && IsWaterLike(node.GetActiveMaterial(0));
        public byte Mask => !IsSeen ? (byte)0 : IsWater ? Water : Solid;
    }

    private readonly RenderingDevice m_Device;
    private readonly List<Rid> m_Owned = [];
    private readonly Queue<MeshInstance3D> m_Unread = [];
    private readonly List<Raw> m_Still = [];
    private readonly List<Raw> m_StillWater = [];
    private readonly List<Piece> m_Pieces = [];
    private readonly List<(Piece Piece, List<Raw> Raw)> m_New = [];
    private readonly HashSet<ulong> m_KnownNodes = [];
    private readonly System.Collections.Generic.Dictionary<ulong, (Rid Tree, uint Face)> m_Trees = [];
    private readonly System.Collections.Generic.Dictionary<ulong, int> m_Looks = [];
    private readonly List<uint> m_Faces = [];
    private readonly List<RDAccelerationStructureInstance> m_Instances = [];
    private readonly Array<RDAccelerationStructureInstance> m_Seen = [];
    private readonly List<RDAccelerationStructureInstance> m_Bodies = [];
    private readonly System.Collections.Generic.Dictionary<Rid, ulong> m_Fresh = [];
    private ulong m_LastBuilt;
    private readonly long m_Hit;
    private int m_FacesWritten;
    private int m_FacesFit;
    private readonly Rid m_World;
    private Task<Shape[]>? m_Work;
    private Rid m_BodyTree;
    private int m_Next;
    private bool m_IsChanged;
    private bool m_AreFacesChanged;
    private bool m_IsWaterNext;
    private int m_BodiesSeen;

    /// <summary>Colors and pictures of the materials, in the order of their numbers.</summary>
    public List<(Color Tint, Texture2D? Picture, Color Glow, float Thin, bool IsLamp)> Looks { get; } = [];

    /// <summary>Two numbers for each triangle.</summary>
    public Rid Faces { get; private set; }

    /// <summary>What rays can be sent into.</summary>
    public Rid World => m_World;

    /// <summary>Whether any of it is water. Looking for some costs time.</summary>
    public bool HasWater { get; private set; }

    /// <summary>Whether all of the map is in it.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Whether rays may be sent into it. A world that was never built, or whose last build failed, can stop the graphics card.</summary>
    public bool IsBuilt { get; private set; }

    /// <param name="hit">What the engine wants to know for each piece, see <see cref="RayLight"/>.</param>
    public RayScene(RenderingDevice device, long hit)
    {
        (m_Device, m_Hit) = (device, hit);
        m_World = Own(device.TlasCreate(MostInstances, RenderingDevice.AccelerationStructureFlagBits.PreferFastTraceBit));
    }

    /// <summary>Remembers the surfaces of a shape that was made just now, three corners for each triangle.</summary>
    public static void Keep(ArrayMesh made, List<(Vector3[] Places, Color[] Tints)> surfaces) => m_Made.AddOrUpdate(made, surfaces);

    /// <summary>How much of the world never moves: walls, floors and ceilings.</summary>
    public int StillTriangles { get; private set; }

    /// <summary>How many things are in it that can move or disappear, for tests.</summary>
    public int Pieces => m_Pieces.Count;

    /// <summary>Whether something should be here and nobody has ever told about it.</summary>
    public bool Misses(MeshInstance3D node) =>
        node.Mesh is Mesh mesh && (node.Layers & (WorldView.WorldLayer | WorldView.MovingLayer)) != 0 && node.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly
        && !m_KnownNodes.Contains(node.GetInstanceId()) && Enumerable.Range(0, mesh.GetSurfaceCount()).Any(i => IsSolid(node.GetActiveMaterial(i)) || IsWaterLike(node.GetActiveMaterial(i)));

    /// <summary>Remembers where the surfaces of a shape can be read without asking the graphics card.</summary>
    public static void Keep(Mesh mesh, Func<int, Godot.Collections.Array> surfaces) => m_Sources.AddOrUpdate(mesh, surfaces);

    /// <summary>Everything of it that is seen and not known yet.</summary>
    /// <param name="moves">Whether it can move or disappear.</param>
    public void Take(IEnumerable<MeshInstance3D> nodes, Func<MeshInstance3D, bool> moves)
    {
        foreach (MeshInstance3D node in nodes)
        {
            if (node.Mesh is not Mesh mesh || (node.Layers & WorldView.WorldLayer) == 0 && (node.Layers & WorldView.MovingLayer) == 0 || node.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly || !m_KnownNodes.Add(node.GetInstanceId()))
            {
                continue;
            }

            if (moves(node))
            {
                Vector3 size = mesh.GetAabb().Size * node.GlobalBasis.Scale;
                if (Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)) >= Smallest && m_Pieces.Count < MaxPieces)
                {
                    m_Pieces.Add(new Piece(node));
                    m_Unread.Enqueue(node);
                }
            }
            else if (node.IsVisibleInTree())
            {
                m_Unread.Enqueue(node);
            }
        }
    }

    /// <summary>Once for each picture.</summary>
    /// <param name="bodies">Where players stand, and how tall they are.</param>
    /// <param name="delta">What the last picture took.</param>
    public void Step(IEnumerable<(Vector3 Feet, float Height)> bodies, float delta)
    {
        if (m_Work is null)
        {
            ReadSome(Mathf.Max(delta, 0.01f));
        }
        else if (m_Work.IsCompleted)
        {
            foreach (Shape shape in m_Work.Result)
            {
                Build(shape);
            }

            m_Work = null;
        }

        if (IsReady)
        {
            Follow();
            Place(bodies);
        }
    }

    /// <summary>Before rays are sent, from the thread that draws.</summary>
    public void Update()
    {
        // A ray must not find a triangle that nothing is known about yet.
        if (m_IsChanged && !m_AreFacesChanged)
        {
            m_IsChanged = false;
            ulong now = Engine.GetProcessFrames();
            // Whoever is hidden stays out completely. Mesa 25 reads memory that is not its own when some have no mask.
            m_Seen.Clear();
            foreach (RDAccelerationStructureInstance instance in m_Instances)
            {
                if (instance.Mask == 0 || !IsSound(instance.Transform) || m_Seen.Count == MostInstances)
                {
                    continue;
                }

                if (m_Fresh.TryGetValue(instance.Blas, out ulong since) && now < since + BuildTime)
                {
                    // Not yet, but soon.
                    m_IsChanged = true;
                    continue;
                }

                m_Seen.Add(instance);
            }

            if (now >= m_LastBuilt + BuildTime)
            {
                m_Fresh.Clear();
            }

            IsBuilt = m_Device.TlasBuild(m_World, m_Seen) == Error.Ok;
        }
    }

    /// <summary>What was squeezed to nothing or is nowhere has no inside, and the graphics card may search in it forever.</summary>
    private static bool IsSound(Transform3D space) => space.IsFinite() && Mathf.Abs(space.Basis.Determinant()) > 1e-9f && IsNear(space.Origin);

    private static bool IsNear(Vector3 place) => place.IsFinite() && place.LengthSquared() < Farthest * Farthest;

    /// <summary>Gives everything back. No ray may be on its way any more.</summary>
    public void Release()
    {
        // What was made last is built from what was made first.
        for (int i = m_Owned.Count - 1; i >= 0; i--)
        {
            m_Device.FreeRid(m_Owned[i]);
        }

        m_Owned.Clear();
        m_Fresh.Clear();
        if (Faces.IsValid)
        {
            m_Device.FreeRid(Faces);
            Faces = default;
        }

        IsReady = IsBuilt = false;
    }

    // ---------- Reading ----------

    private void ReadSome(float delta)
    {
        ulong start = Time.GetTicksUsec();
        while (m_Unread.Count > 0 && Time.GetTicksUsec() - start < Patience * delta * 1e6)
        {
            MeshInstance3D node = m_Unread.Dequeue();
            if (!GodotObject.IsInstanceValid(node) || node.Mesh is not Mesh mesh)
            {
                continue;
            }

            Piece? piece = m_Pieces.Find(piece => piece.Node == node);
            if (piece is null)
            {
                foreach (Raw raw in Read(node, mesh, node.GlobalTransform))
                {
                    (raw.IsWater ? m_StillWater : m_Still).Add(raw);
                }
            }
            else if (m_Trees.TryGetValue(KeyOf(node, mesh), out (Rid Tree, uint Face) known))
            {
                Hang(piece, known);
            }
            else
            {
                List<Raw> raw = [.. Read(node, mesh, Transform3D.Identity)];
                if (raw.Count > 0)
                {
                    m_New.Add((piece, raw));
                    if (m_New.Count == MostAtOnce)
                    {
                        break;
                    }
                }
            }
        }

        if (m_New.Count > 0)
        {
            List<Raw>[] shapes = [.. m_New.Select(piece => piece.Raw)];
            m_Work = Task.Run(() => System.Array.ConvertAll(shapes, Convert));
        }
        else if (m_Unread.Count == 0 && m_Still.Count > 0)
        {
            List<Raw> raw = [.. m_Still];
            m_Still.Clear();
            m_Work = Task.Run(() => (Shape[])[Convert(raw)]);
        }
        else if (m_Unread.Count == 0 && m_StillWater.Count > 0)
        {
            List<Raw> raw = [.. m_StillWater];
            m_StillWater.Clear();
            m_IsWaterNext = true;
            m_Work = Task.Run(() => (Shape[])[Convert(raw)]);
        }
        else if (m_Unread.Count == 0)
        {
            if (m_AreFacesChanged)
            {
                WriteFaces();
            }

            IsReady = IsReady || m_Instances.Count > 0;
        }
    }

    /// <summary>The same shape can have other colors.</summary>
    private static ulong KeyOf(MeshInstance3D node, Mesh mesh)
    {
        ulong key = mesh.GetInstanceId();
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            key = (key * 31) + (node.GetActiveMaterial(i)?.GetInstanceId() ?? 0);
        }

        return key;
    }

    private IEnumerable<Raw> Read(MeshInstance3D node, Mesh mesh, Transform3D space)
    {
        m_Made.TryGetValue(mesh, out List<(Vector3[] Places, Color[] Tints)>? made);
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
        {
            Material? material = node.GetActiveMaterial(i);
            bool isWater = IsWaterLike(material);
            if (!isWater && !IsSolid(material))
            {
                continue;
            }

            bool isTinted = material is not BaseMaterial3D { VertexColorUseAsAlbedo: false };
            Func<Corners> open;
            if (made is not null)
            {
                (Vector3[] corners, Color[] colors) = made[i];
                open = () => new Corners(corners, [.. Enumerable.Range(0, corners.Length / 3 * 3)], isTinted ? colors : null);
            }
            else if (m_Sources.TryGetValue(mesh, out Func<int, Godot.Collections.Array>? source))
            {
                int surface = i;
                open = () => Open(source(surface), isTinted);
            }
            else
            {
                Godot.Collections.Array arrays = mesh is PrimitiveMesh simple ? simple.GetMeshArrays() : mesh.SurfaceGetArrays(i);
                open = () => Open(arrays, isTinted);
            }

            yield return new Raw(open, LookOf(material), space, isWater);
        }
    }

    private static Corners Open(Godot.Collections.Array arrays, bool isTinted)
    {
        Vector3[] places = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int[] order = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? [] : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (order.Length == 0)
        {
            order = [.. Enumerable.Range(0, places.Length / 3 * 3)];
        }

        Color[]? tints = !isTinted || arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        return new Corners(places, order, tints?.Length == places.Length ? tints : null);
    }

    /// <summary>Light goes through leaves, blades and panes, at least mostly.</summary>
    private static bool IsSolid(Material? material) => material switch
    {
        BaseMaterial3D simple => simple.Transparency == BaseMaterial3D.TransparencyEnum.Disabled && simple.ShadingMode != BaseMaterial3D.ShadingModeEnum.Unshaded,
        ShaderMaterial { Shader: Shader shader } => !shader.Code.Contains("ALPHA =", StringComparison.Ordinal) && !shader.Code.Contains("unshaded", StringComparison.Ordinal),
        _ => true,
    };

    private static bool IsWaterLike(Material? material) => material?.ResourceName == WaterSurface.Name;

    private int LookOf(Material? material)
    {
        ulong id = material?.GetInstanceId() ?? 0;
        if (m_Looks.TryGetValue(id, out int number))
        {
            return number;
        }

        (Color tint, Texture2D? picture, Color glow) = material switch
        {
            BaseMaterial3D simple => (simple.AlbedoColor, simple.AlbedoTexture, simple.EmissionEnabled ? simple.Emission * simple.EmissionEnergyMultiplier : Colors.Black),
            ShaderMaterial shader => (ColorIn(shader), PictureIn(shader), Colors.Black),
            _ => (new Color(0.6f, 0.6f, 0.6f), null, Colors.Black),
        };
        if (Looks.Count >= MaxLooks)
        {
            return 0;
        }

        m_Looks[id] = number = Looks.Count;
        // Awnings and washing shine when the sun is behind them.
        bool isThin = material is ShaderMaterial cloth && (cloth.Shader?.Code.Contains("BACKLIGHT", StringComparison.Ordinal) ?? false);
        Looks.Add((tint, picture, glow, isThin ? 0.45f : 0, material?.ResourceName.StartsWith(WorldView.LampMaterial, StringComparison.Ordinal) ?? false));
        return number;
    }

    private static Texture2D? PictureIn(ShaderMaterial material) =>
        material.GetShaderParameter("albedo_map").As<Texture2D>() ?? material.GetShaderParameter("albedo_picture").As<Texture2D>();

    private static Color ColorIn(ShaderMaterial material) => material.GetShaderParameter("tint") is { VariantType: Variant.Type.Color } tint ? tint.AsColor() : Colors.White;

    // ---------- Converting ----------

    private static Shape Convert(List<Raw> surfaces)
    {
        List<(Vector3[] Places, int[] Order, Color[]? Tints, int Look, Transform3D Space)> all = [.. surfaces.Select(raw => (raw.Open(), raw)).Select(entry => (entry.Item1.Places, entry.Item1.Order, entry.Item1.Tints, entry.raw.Look, entry.raw.Space))];
        int corners = all.Sum(raw => raw.Places.Length), numbers = all.Sum(raw => raw.Order.Length);
        var places = new float[corners * 3];
        var order = new int[numbers];
        var faces = new uint[numbers / 3 * 2];
        int corner = 0, number = 0;
        foreach ((Vector3[] Places, int[] Order, Color[]? Tints, int Look, Transform3D Space) raw in all)
        {
            for (int i = 0; i < raw.Places.Length; i++)
            {
                Vector3 place = raw.Space * raw.Places[i];
                place = IsNear(place) ? place : Vector3.Zero;
                int at = (corner + i) * 3;
                (places[at], places[at + 1], places[at + 2]) = (place.X, place.Y, place.Z);
            }

            for (int i = 0; i + 2 < raw.Order.Length; i += 3)
            {
                (int a, int b, int c) = (raw.Order[i], raw.Order[i + 1], raw.Order[i + 2]);
                Vector3 normal = raw.Space.Basis * (raw.Places[c] - raw.Places[a]).Cross(raw.Places[b] - raw.Places[a]);
                Color tint = raw.Tints is null ? Colors.White : (raw.Tints[a] + raw.Tints[b] + raw.Tints[c]) / 3;
                int face = (number + i) / 3 * 2;
                (order[number + i], order[number + i + 1], order[number + i + 2]) = (corner + a, corner + b, corner + c);
                faces[face] = Pack(normal.LengthSquared() is > 0 and < float.PositiveInfinity ? normal.Normalized() : Vector3.Up);
                faces[face + 1] = Byte(tint.R) | (Byte(tint.G) << 8) | (Byte(tint.B) << 16) | ((uint)raw.Look << 24);
            }

            corner += raw.Places.Length;
            number += raw.Order.Length;
        }

        return new Shape(places, order, faces);
    }

    private static uint Byte(float share) => (uint)Mathf.RoundToInt(Mathf.Clamp(share, 0, 1) * 255);

    /// <summary>A direction folded onto a square, 16 bits for each side of it.</summary>
    private static uint Pack(Vector3 way)
    {
        way /= Mathf.Abs(way.X) + Mathf.Abs(way.Y) + Mathf.Abs(way.Z);
        (float x, float y) = way.Z >= 0 ? (way.X, way.Y) : ((1 - Mathf.Abs(way.Y)) * (way.X >= 0 ? 1 : -1), (1 - Mathf.Abs(way.X)) * (way.Y >= 0 ? 1 : -1));
        return (uint)Mathf.RoundToInt(((x * 0.5f) + 0.5f) * 65535) | ((uint)Mathf.RoundToInt(((y * 0.5f) + 0.5f) * 65535) << 16);
    }

    // ---------- Building ----------

    private Rid Own(Rid thing)
    {
        m_Owned.Add(thing);
        return thing;
    }

    private void Build(Shape shape)
    {
        uint first = (uint)m_Faces.Count / 2;
        m_Faces.AddRange(shape.Faces);
        m_AreFacesChanged = true;
        Rid tree = shape.Order.Length > 0 ? Plant(shape) : default;
        if (!tree.IsValid)
        {
            // Nothing that a ray could hit
            if (m_New.Count > 0)
            {
                m_New.RemoveAt(0);
            }
            else
            {
                m_IsWaterNext = false;
            }

            return;
        }

        if (m_New.Count > 0)
        {
            Piece piece = m_New[0].Piece;
            m_New.RemoveAt(0);
            if (GodotObject.IsInstanceValid(piece.Node) && piece.Node.Mesh is Mesh mesh)
            {
                m_Trees[KeyOf(piece.Node, mesh)] = (tree, first);
                Hang(piece, (tree, first));
            }
        }
        else
        {
            RDAccelerationStructureInstance still = Instance((tree, first), Transform3D.Identity, twoSided: true);
            m_Instances.Add(still);
            if (m_IsWaterNext)
            {
                still.Mask = Water;
                HasWater = true;
                m_IsWaterNext = false;
            }
            else
            {
                StillTriangles += shape.Order.Length / 3;
            }

            m_IsChanged = true;
        }
    }

    private Rid Plant(Shape shape)
    {
        ReadOnlySpan<byte> places = MemoryMarshal.AsBytes<float>(shape.Places), order = MemoryMarshal.AsBytes<int>(shape.Order);
        var geometry = new RDAccelerationStructureGeometry
        {
            Flags = RenderingDevice.AccelerationStructureGeometryFlagBits.OpaqueBit,
            VertexBuffer = Own(m_Device.VertexBufferCreate((uint)places.Length, places, Geometry)),
            VertexStride = 12,
            VertexCount = (uint)shape.Places.Length / 3,
            VertexFormat = RenderingDevice.DataFormat.R32G32B32Sfloat,
            IndexBuffer = Own(m_Device.IndexBufferCreate((uint)shape.Order.Length, RenderingDevice.IndexBufferFormat.Uint32, order, false, Geometry)),
            IndexCount = (uint)shape.Order.Length,
        };
        Rid tree = Own(m_Device.BlasCreate([geometry], RenderingDevice.AccelerationStructureFlagBits.PreferFastTraceBit));
        if (!tree.IsValid || m_Device.BlasBuild(tree) != Error.Ok)
        {
            return default;
        }

        m_Fresh[tree] = m_LastBuilt = Engine.GetProcessFrames();
        return tree;
    }

    private RDAccelerationStructureInstance Instance((Rid Tree, uint Face) shape, Transform3D space, bool twoSided) => new()
    {
        Blas = shape.Tree,
        Id = shape.Face,
        Mask = Solid,
        Transform = space,
        HitSbtRange = m_Hit,
        Flags = twoSided ? RenderingDevice.AccelerationStructureInstanceFlagBits.TriangleFacingCullDisableBit : 0,
    };

    private void Hang(Piece piece, (Rid Tree, uint Face) shape)
    {
        piece.Space = piece.Node.GlobalTransform;
        piece.IsSeen = piece.Node.IsVisibleInTree();
        piece.Instance = Instance(shape, piece.Space, twoSided: true);
        piece.Instance.Mask = piece.Mask;
        HasWater |= piece.IsWater;
        m_Instances.Add(piece.Instance);
        m_IsChanged = true;
    }

    private void WriteFaces()
    {
        m_AreFacesChanged = false;
        if (m_Faces.Count > m_FacesFit)
        {
            if (Faces.IsValid)
            {
                m_Device.FreeRid(Faces);
            }

            // Room for walls that break later, so that only what is new has to be sent.
            m_FacesFit = m_Faces.Count + Mathf.Max(m_Faces.Count / 4, MoreFaces);
            m_FacesWritten = 0;
            Faces = m_Device.StorageBufferCreate((uint)m_FacesFit * sizeof(uint));
        }

        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(m_Faces)[m_FacesWritten..]);
        if (bytes.Length > 0)
        {
            m_Device.BufferUpdate(Faces, (uint)m_FacesWritten * sizeof(uint), (uint)bytes.Length, bytes);
        }

        m_FacesWritten = m_Faces.Count;
    }

    // ---------- Moving ----------

    /// <summary>A part of them in each picture, that is soon enough for light.</summary>
    private void Follow()
    {
        const int parts = 6;
        for (int left = (m_Pieces.Count + parts - 1) / parts; left > 0; left--)
        {
            m_Next = (m_Next + 1) % m_Pieces.Count;
            Piece piece = m_Pieces[m_Next];
            if (piece.Instance is null)
            {
                continue;
            }

            bool isSeen = GodotObject.IsInstanceValid(piece.Node) && piece.Node.IsVisibleInTree();
            Transform3D space = isSeen ? piece.Node.GlobalTransform : piece.Space;
            if (isSeen == piece.IsSeen && space == piece.Space)
            {
                continue;
            }

            (piece.IsSeen, piece.Space) = (isSeen, space);
            piece.Instance.Mask = piece.Mask;
            piece.Instance.Transform = space;
            m_IsChanged = true;
        }
    }

    private void Place(IEnumerable<(Vector3 Feet, float Height)> bodies)
    {
        int count = 0;
        foreach ((Vector3 feet, float height) in bodies)
        {
            if (count == MaxBodies)
            {
                break;
            }

            if (count == m_Bodies.Count)
            {
                if (!m_BodyTree.IsValid)
                {
                    uint first = (uint)m_Faces.Count / 2;
                    Shape shape = Body(LookOf(null));
                    m_Faces.AddRange(shape.Faces);
                    m_BodyTree = Plant(shape);
                    WriteFaces();
                    m_Trees[0] = (m_BodyTree, first);
                }

                m_Bodies.Add(Instance(m_Trees[0], Transform3D.Identity, twoSided: false));
                m_Instances.Add(m_Bodies[^1]);
            }

            var space = new Transform3D(Basis.FromScale(new Vector3(1, height, 1)), feet);
            if (m_Bodies[count].Transform != space || count >= m_BodiesSeen)
            {
                m_Bodies[count].Transform = space;
                m_Bodies[count].Mask = Solid;
                m_IsChanged = true;
            }

            count++;
        }

        for (int i = count; i < m_BodiesSeen; i++)
        {
            m_Bodies[i].Mask = 0;
            m_IsChanged = true;
        }

        m_BodiesSeen = count;
    }

    /// <summary>Slimmer than a real one, because rays also start on the clothes. It is closed, and rays from inside go through.</summary>
    private static Shape Body(int look)
    {
        (float Height, float Radius)[] rings = [(0.02f, 0.1f), (0.5f, 0.13f), (0.8f, 0.17f), (0.86f, 0.07f), (0.98f, 0.07f)];
        const int sides = 8;
        var places = new List<Vector3>();
        foreach ((float height, float radius) in rings)
        {
            places.AddRange(Enumerable.Range(0, sides).Select(i => new Vector3(Mathf.Cos(Mathf.Tau * i / sides) * radius, height, Mathf.Sin(Mathf.Tau * i / sides) * radius)));
        }

        var order = new List<int>();
        for (int ring = 0; ring < rings.Length - 1; ring++)
        {
            for (int i = 0; i < sides; i++)
            {
                int a = (ring * sides) + i, b = (ring * sides) + ((i + 1) % sides);
                order.AddRange([a, b, a + sides, b, b + sides, a + sides]);
            }
        }

        for (int i = 1; i < sides - 1; i++)
        {
            int top = (rings.Length - 1) * sides;
            order.AddRange([top, top + i, top + i + 1, 0, i + 1, i]);
        }

        return Convert([new Raw(() => new Corners([.. places], [.. order], [.. places.Select(_ => new Color(0.35f, 0.33f, 0.3f))]), look, Transform3D.Identity, false)]);
    }
}
