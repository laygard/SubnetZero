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

    private const float ArrowAbove = 2.35f;
    private const float ArrowHead = 2.6f;
    private const float ArrowShaft = 4.2f;

    /// <summary>From this far away on it grows with the distance, so it stays huge on the largest map.</summary>
    private const float ArrowGrowsFrom = 14;

    /// <summary>Seen through walls. It moves up and down and flashes like a warning light, and needs no light of its own at night.</summary>
    private const string ArrowCode = """
        shader_type spatial;
        render_mode unshaded, cull_back, shadows_disabled, depth_draw_never, depth_test_disabled, fog_disabled;
        uniform vec3 tint : source_color = vec3(1.0);
        varying vec3 facing;

        void vertex() {
            VERTEX.y += 0.35 + 0.35 * sin(TIME * 5.0);
            facing = NORMAL;
        }

        void fragment() {
            vec3 n = normalize(facing);
            float light = 0.68 + 0.24 * dot(n, normalize(vec3(0.5, 0.45, 0.75))) + 0.12 * sin(TIME * 10.0);
            float rim = pow(1.0 - clamp(dot(normalize(NORMAL), VIEW), 0.0, 1.0), 3.0);
            ALBEDO = mix(tint * light, vec3(1.0, 0.85, 0.7), rim * 0.35);
            // Drawn after everything else because of this, but nothing shines through.
            ALPHA = 1.0;
        }
        """;

    /// <summary>For <see cref="ShaderPrograms"/>.</summary>
    public static IEnumerable<string> Programs => [BeamCode, ArrowCode];

    private static Shader? m_ArrowShader;

    private static Shader? m_BeamShader;

    private readonly Dictionary<string, (MeshInstance3D Node, StandardMaterial3D Material, ShaderMaterial Beam, MarkerMessage Marker)> m_Shown = [];
    private readonly Dictionary<string, (Node3D Node, ShaderMaterial Head, ShaderMaterial Shaft)> m_Arrows = [];

    public void Show(IReadOnlyCollection<MarkerMessage> markers, GameMap map, float delta)
    {
        foreach (string gone in m_Shown.Keys.Where(id => markers.All(marker => marker.Id != id)).ToList())
        {
            m_Shown[gone].Node.QueueFree();
            m_Shown.Remove(gone);
        }

        foreach (string gone in m_Arrows.Keys.Where(id => markers.All(marker => marker.Id != id || !marker.Arrow)).ToList())
        {
            m_Arrows[gone].Node.QueueFree();
            m_Arrows.Remove(gone);
        }

        foreach (MarkerMessage marker in markers)
        {
            if (marker.Arrow)
            {
                ShowArrow(marker);
                continue;
            }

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

    private void ShowArrow(MarkerMessage marker)
    {
        if (!m_Arrows.TryGetValue(marker.Id, out var arrow))
        {
            m_Arrows[marker.Id] = arrow = BuildArrow();
            AddChild(arrow.Node);
        }

        Vector3 place = WorldView.ToGodot(marker.Position) + (Vector3.Up * ArrowAbove), eye = GetViewport().GetCamera3D()?.GlobalPosition ?? place;
        float scale = Math.Max(1, eye.DistanceTo(place) / ArrowGrowsFrom);
        (arrow.Node.Position, arrow.Node.Scale) = (place, Vector3.One * scale);
        // It ignores the depth of the picture, so the nearer half has to come last: from below the head, from above the shaft.
        bool below = eye.Y < place.Y + (ArrowHead * scale);
        (arrow.Head.RenderPriority, arrow.Shaft.RenderPriority) = below ? (11, 10) : (10, 11);
        Color color = HudTheme.MarkerColor(marker.Color);
        arrow.Head.SetShaderParameter("tint", color);
        arrow.Shaft.SetShaderParameter("tint", color);
    }

    private static (Node3D Node, ShaderMaterial Head, ShaderMaterial Shaft) BuildArrow()
    {
        var node = new Node3D();
        ShaderMaterial Part(float top, float bottom, float height, float middle)
        {
            var material = new ShaderMaterial { Shader = m_ArrowShader ??= ShaderPrograms.Get(ArrowCode) };
            node.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = height, RadialSegments = 40, Rings = 1 },
                Position = Vector3.Up * middle,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            return material;
        }

        return (node, Part(1.7f, 0, ArrowHead, ArrowHead / 2), Part(0.75f, 0.75f, ArrowShaft, ArrowHead + (ArrowShaft / 2)));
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
        sample.AddChild(BuildArrow().Node);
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
