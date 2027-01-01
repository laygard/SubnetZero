using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>The marked places in the world: a ring that follows the ground, a low wall of light on it and a thin beam to be seen from far away.</summary>
public sealed partial class MarkerView : Node3D
{
    private const int Segments = 72;
    private const float RingWidth = 0.22f;
    private const float WallHeight = 1.1f;
    private const float WallOpacity = 0.42f;
    private const float BeamWidth = 0.35f;
    private const float BeamFrom = 2.6f;
    private const float BeamTo = 26;
    private const float BeamOpacity = 0.34f;
    private const float AboveGround = 0.04f;
    private const float HighestStep = 1.6f;
    private const float DeepestStep = 3;
    private const float ColorSpeed = 8;

    /// <summary>The beam ends below the points and texts at the upper edge of the screen, and it is not needed right beside the place.</summary>
    private const string BeamCode = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
        uniform vec3 tint : source_color = vec3(1.0);
        varying float far;

        void vertex() {
            far = distance((MODEL_MATRIX * vec4(0.0, VERTEX.y, 0.0, 1.0)).xz, CAMERA_POSITION_WORLD.xz);
        }

        void fragment() {
            ALBEDO = tint;
            ALPHA = COLOR.a * smoothstep(0.17, 0.26, SCREEN_UV.y) * smoothstep(5.0, 11.0, far);
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [BeamCode];

    private static Shader? m_BeamShader;

    private readonly Dictionary<string, (MeshInstance3D Node, StandardMaterial3D Material, ShaderMaterial Beam, MarkerMessage Marker)> m_Shown = [];

    public void Show(IReadOnlyCollection<MarkerMessage> markers, GameMap map, float delta)
    {
        foreach (string gone in m_Shown.Keys.Where(id => markers.All(marker => marker.Id != id)).ToList())
        {
            m_Shown[gone].Node.QueueFree();
            m_Shown.Remove(gone);
        }

        foreach (MarkerMessage marker in markers)
        {
            Color color = HudTheme.MarkerColor(marker.Color);
            bool known = m_Shown.TryGetValue(marker.Id, out var shown);
            if (known && (shown.Marker.Position == marker.Position || marker.Player != 0) && shown.Marker.Player == marker.Player && shown.Marker.Radius == marker.Radius)
            {
                shown.Node.Position = WorldView.ToGodot(marker.Position);
                // A change of the owner fades over instead of flashing.
                shown.Material.AlbedoColor = shown.Material.AlbedoColor.Lerp(color, 1 - Mathf.Exp(-ColorSpeed * delta));
                shown.Beam.SetShaderParameter("tint", shown.Material.AlbedoColor);
                continue;
            }

            if (known)
            {
                shown.Node.QueueFree();
            }

            StandardMaterial3D material = RingMaterial(color);
            ShaderMaterial beam = BeamMaterial();
            beam.SetShaderParameter("tint", color);
            var node = new MeshInstance3D
            {
                Position = WorldView.ToGodot(marker.Position),
                Mesh = marker.Radius > 0 ? BuildRing(marker, map) : null,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            node.AddChild(new MeshInstance3D { Mesh = BuildBeam(), MaterialOverride = beam, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(node);
            m_Shown[marker.Id] = (node, material, beam, marker);
        }
    }

    private static StandardMaterial3D RingMaterial(Color color) => new()
    {
        AlbedoColor = color,
        VertexColorUseAsAlbedo = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private static ShaderMaterial BeamMaterial() => new() { Shader = m_BeamShader ??= ShaderPrograms.Get(BeamCode) };

    /// <summary>To get the graphics card ready before a mode shows its first marker.</summary>
    public static Node3D CreateSample()
    {
        // All shapes here send their corners in the same way.
        ArrayMesh shape = BuildBeam();
        var sample = new MeshInstance3D { Mesh = shape, MaterialOverride = RingMaterial(Colors.White) };
        sample.AddChild(new MeshInstance3D { Mesh = shape, MaterialOverride = BeamMaterial() });
        return sample;
    }

    private static ArrayMesh BuildRing(MarkerMessage marker, GameMap map)
    {
        var sheet = new Sheet();
        Vector3 On(int i, float radius)
        {
            (float sin, float cos) = MathF.SinCos(i % Segments * MathF.Tau / Segments);
            return new Vector3(sin * radius, GroundAt(map, marker.Position, sin * marker.Radius, cos * marker.Radius) + AboveGround, cos * radius);
        }

        Vector3 wall = Vector3.Up * WallHeight;
        for (int i = 0; i < Segments; i++)
        {
            sheet.Quad(On(i, marker.Radius - RingWidth), On(i + 1, marker.Radius - RingWidth), On(i + 1, marker.Radius), On(i, marker.Radius), 0.95f, 0.95f);
            sheet.Quad(On(i, marker.Radius), On(i + 1, marker.Radius), On(i + 1, marker.Radius) + wall, On(i, marker.Radius) + wall, WallOpacity, 0);
        }

        return sheet.Finish();
    }

    /// <summary>Crossed stripes look the same from everywhere. They begin above the heads, so nobody can hide behind them.</summary>
    private static ArrayMesh BuildBeam()
    {
        var sheet = new Sheet();
        foreach (Vector3 side in new[] { Vector3.Right, Vector3.Back })
        {
            Vector3 half = side * BeamWidth / 2;
            sheet.Quad(-half + (Vector3.Up * BeamFrom), half + (Vector3.Up * BeamFrom), half + (Vector3.Up * BeamTo), -half + (Vector3.Up * BeamTo), BeamOpacity, 0);
        }

        return sheet.Finish();
    }

    private sealed class Sheet
    {
        private readonly List<Vector3> m_Points = [];
        private readonly List<Color> m_Colors = [];

        /// <summary>Two triangles, c and d are the upper ones.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float lower, float upper)
        {
            m_Points.AddRange([a, b, c, a, c, d]);
            Color low = new(1, 1, 1, lower), high = new(1, 1, 1, upper);
            m_Colors.AddRange([low, low, high, low, high, high]);
        }

        public ArrayMesh Finish()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = m_Points.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = m_Colors.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    /// <summary>Height of the ground beside the middle, compared with it. Next to a wall or a deep hole the ring stays level.</summary>
    private static float GroundAt(GameMap map, System.Numerics.Vector3 middle, float x, float z)
    {
        System.Numerics.Vector3 from = middle + new System.Numerics.Vector3(x, HighestStep, z);
        return map.FirstHit(from, -System.Numerics.Vector3.UnitY, HighestStep + DeepestStep) is (float distance, _) && distance > 0.05f ? HighestStep - distance : 0;
    }
}
