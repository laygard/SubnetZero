using Godot;

namespace SubnetZero.Game;

/// <summary>The glass of a sight right now.</summary>
/// <param name="Place">Its middle, with the Z axis to the eye.</param>
/// <param name="Radius">In meters.</param>
/// <param name="Rest">How far it is from the eye while nothing moves, in meters.</param>
/// <param name="ZoomFov">Vertical field of view of a screen that would show everything as large as this glass, 0 if it does not magnify.</param>
/// <param name="Share">0 to 1, how far the sight is at the eye.</param>
public readonly record struct SightView(Transform3D Place, float Radius, float Rest, float ZoomFov, float Share);

/// <summary>
/// What one sees in the glass of a real sight: a scope shows its own picture of the world, larger than around it, and a red dot lies far
/// away on the target instead of on the glass. Both stay exactly where the shot goes, also while the weapon moves.
/// The picture is laid over the finished one of the world, so it is as sharp as the screen, and FSR 2 cannot smear it.
/// </summary>
public sealed partial class SightGlass : CanvasLayer
{
    /// <summary>More of the world than the glass shows at rest, for when the weapon moves.</summary>
    private const float Margin = 1.3f;

    /// <summary>Its picture appears on the last part of the way to the eye.</summary>
    private const float From = 0.6f, Until = 0.95f;

    /// <summary>And is calculated a little earlier, because rays need a few pictures until their light is calm.</summary>
    private const float Ahead = 0.25f;
    private const int SizeStep = 64, Smallest = 192, Largest = 1024;

    private const string Code = """
        shader_type canvas_item;
        render_mode unshaded;

        uniform sampler2D world : filter_linear, repeat_disable;
        // The glass as the camera sees it
        uniform vec3 middle;
        uniform vec3 facing;
        uniform float radius;
        // Half of what the camera sees, to the side and up, as tangents
        uniform vec2 seen;
        // Tangent of the edge of the glass at rest
        uniform float rest;
        // Half of the picture of the world, as a tangent on the screen
        uniform float reach;
        uniform float shown;
        uniform bool magnifies;
        uniform bool fine;

        float line(float away, float width, float pixel) {
            return 1.0 - smoothstep(width - pixel * 0.5, width + pixel * 0.5, abs(away));
        }

        void fragment() {
            vec2 way = (SCREEN_UV * 2.0 - 1.0) * vec2(seen.x, -seen.y);
            vec3 ray = vec3(way, -1.0);
            float far = dot(middle, facing) / dot(ray, facing);
            float edge = length(ray * far - middle) / radius;
            float pixel = 2.0 * seen.y * SCREEN_PIXEL_SIZE.y / rest;
            float inside = 1.0 - smoothstep(1.0 - pixel * 1.5, 1.0, edge);
            // From the middle of the view, where the shot goes. 1 is the edge of the glass at rest.
            vec2 at = way / rest;
            float out_there = length(at);
            if (magnifies) {
                // Glass splits colors a little at its edge.
                vec2 spot = way / reach * vec2(0.5, -0.5);
                float split = 0.006 * pow(clamp(edge, 0.0, 1.0), 5.0);
                vec3 color = vec3(texture(world, 0.5 + spot * (1.0 + split)).r, texture(world, 0.5 + spot).g, texture(world, 0.5 + spot * (1.0 - split)).b);
                // The dark ring of the tube, and what an eye beside the middle does not see
                color *= 1.0 - 0.94 * smoothstep(0.86, 1.0, edge);
                color *= 1.0 - smoothstep(1.02, 1.24, out_there);
                // Etched lines: thick bars outside, a thin cross inside, open in the middle
                float thin = max(0.0045, pixel * 0.6);
                float side = line(at.y, thin, pixel) * step(0.05, abs(at.x));
                float down = line(at.x, thin, pixel) * step(0.05, abs(at.y));
                float bars = line(at.y, 0.016, pixel) * smoothstep(0.54, 0.54 + pixel, abs(at.x)) + line(at.x, 0.016, pixel) * smoothstep(0.54, 0.54 + pixel, -at.y);
                float marks = 0.0;
                if (fine) {
                    // Short marks for the distance
                    vec2 step_of = vec2(0.12);
                    vec2 near = abs(at - round(at / step_of) * step_of);
                    marks = max((1.0 - smoothstep(thin - pixel * 0.5, thin + pixel * 0.5, near.x)) * step(abs(at.y), 0.022) * step(abs(at.x), 0.5) * step(0.06, abs(at.x)),
                        (1.0 - smoothstep(thin - pixel * 0.5, thin + pixel * 0.5, near.y)) * step(abs(at.x), 0.022) * step(-0.5, at.y) * step(at.y, -0.06));
                }
                color *= 1.0 - 0.92 * clamp(max(max(side, down), max(bars, marks)), 0.0, 1.0);
                float dot_ = 1.0 - smoothstep(max(0.014, pixel * 1.1) - pixel * 0.5, max(0.014, pixel * 1.1) + pixel * 0.5, out_there);
                color = mix(color, vec3(1.0, 0.1, 0.05), dot_);
                COLOR = vec4(color, inside * shown);
            } else {
                // Thin glass with a coating that throws back a little red, so what is behind it looks a trace more blue.
                float rim = smoothstep(0.55, 1.0, edge);
                float size = max(0.042, pixel * 1.6);
                float core = 1.0 - smoothstep(size - pixel, size + pixel * 0.5, out_there);
                float halo = exp(-pow(out_there / (size * 2.2), 2.0)) * 0.4;
                float light = clamp(core + halo, 0.0, 1.0) * inside;
                float film = (0.05 + 0.1 * rim) * inside;
                vec3 color = mix(vec3(0.16, 0.42, 0.5), mix(vec3(1.0, 0.05, 0.02), vec3(1.0, 0.45, 0.36), core * 0.55), light / max(light + film * (1.0 - light), 0.001));
                COLOR = vec4(color, (light + film * (1.0 - light)) * shown);
            }
        }
        """;

    // Kept, because the engine would get a new name for each of them in every picture.
    private static readonly StringName MiddleName = "middle", FacingName = "facing", RadiusName = "radius", SeenName = "seen", RestName = "rest", ShownName = "shown", MagnifiesName = "magnifies", ReachName = "reach", FineName = "fine", WorldName = "world";

    private readonly SubViewport m_View = new() { Size = new Vector2I(Smallest, Smallest), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, PositionalShadowAtlasSize = 2048 };
    private readonly Camera3D m_Eye = new() { Current = true, CullMask = WorldView.OverlayLayers & ~WorldView.LampLayer & ~WorldView.SunLayer };
    private readonly ShaderMaterial m_Material = new() { Shader = ShaderPrograms.Get(Code) };
    private readonly ColorRect m_Area;
    private Godot.Environment? m_Air;
    private Godot.Environment? m_AirOf;

    public SightGlass()
    {
        // Below the last touch of the picture and the display.
        Layer = -3;
        Visible = false;
        m_Area = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = m_Material };
        AddChild(m_Area);
        AddChild(m_View);
        m_View.AddChild(m_Eye);
        // Without one of its own it would run the effects of the large picture.
        m_Eye.Compositor = new Compositor();
    }

    /// <summary>Whether the scope calculates a picture of the world right now.</summary>
    public bool IsDrawn { get; private set; }

    /// <summary>Half of the picture of the world, as a tangent on the screen.</summary>
    /// <param name="rest">The same of the glass.</param>
    public static float ReachOf(float rest) => rest * Margin;

    public Vector2I PictureSize => m_View.Size;

    public void SetEffects(Godot.Collections.Array<CompositorEffect> effects) => m_Eye.Compositor.CompositorEffects = effects;

    /// <summary>Of the picture in a scope, for measuring what it costs.</summary>
    public Rid PictureView => m_View.GetViewportRid();

    /// <summary>For every picture. Without a sight nothing is drawn, and it costs nothing.</summary>
    /// <param name="scale">Share of the lines of the screen that is calculated for the world.</param>
    /// <param name="turn">Shows another direction than the camera, for what has to be made before somebody aims there.</param>
    public void Show(Camera3D? camera, in SightView? sight, Godot.Environment? air, float scale, float turn = 0)
    {
        float shown = sight is SightView near ? Mathf.SmoothStep(From, Until, near.Share) : 0;
        Visible = shown > 0 && camera is not null;
        bool magnifies = camera is not null && sight is SightView { ZoomFov: > 0, Share: > Ahead };
        IsDrawn = magnifies;
        m_View.RenderTargetUpdateMode = magnifies ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (!(Visible || magnifies) || camera is null || sight is not SightView glass)
        {
            return;
        }

        Vector2 screen = camera.GetViewport().GetVisibleRect().Size;
        float half = Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2), rest = glass.Radius / glass.Rest;
        Transform3D place = camera.GlobalTransform.AffineInverse() * glass.Place;
        Vector3 middle = place.Origin;
        if (middle.Z > -camera.Near)
        {
            Visible = IsDrawn = false;
            m_View.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            return;
        }

        // Only as much of the screen as the glass can cover
        Vector2 center = screen / 2 * new Vector2(1 + (middle.X / -middle.Z / (half * screen.X / screen.Y)), 1 - (middle.Y / -middle.Z / half));
        float wide = (glass.Radius / -middle.Z * 1.1f / half * screen.Y / 2) + 2;
        m_Area.Position = center - new Vector2(wide, wide);
        m_Area.Size = new Vector2(wide, wide) * 2;
        m_Material.SetShaderParameter(MiddleName, middle);
        m_Material.SetShaderParameter(FacingName, place.Basis.Z.Normalized());
        m_Material.SetShaderParameter(RadiusName, glass.Radius);
        m_Material.SetShaderParameter(SeenName, new Vector2(half * screen.X / screen.Y, half));
        m_Material.SetShaderParameter(RestName, rest);
        m_Material.SetShaderParameter(ShownName, shown);
        m_Material.SetShaderParameter(MagnifiesName, magnifies);
        if (!magnifies)
        {
            return;
        }

        // As large as it was when the scope still filled the screen
        float larger = half / Mathf.Tan(Mathf.DegToRad(glass.ZoomFov) / 2), reach = ReachOf(rest);
        m_Material.SetShaderParameter(ReachName, reach);
        m_Material.SetShaderParameter(FineName, glass.ZoomFov < 30);
        m_Material.SetShaderParameter(WorldName, m_View.GetTexture());
        m_Eye.GlobalTransform = turn == 0 ? camera.GlobalTransform : new Transform3D(new Basis(Vector3.Up, turn) * camera.GlobalBasis, camera.GlobalPosition);
        (m_Eye.Fov, m_Eye.Near, m_Eye.Far) = (Mathf.RadToDeg(2 * Mathf.Atan(reach / larger)), camera.Near, camera.Far);
        Follow(camera.GetViewport(), air);
        // Real pixels, because the menus can have a scale of their own
        float pixels = camera.GetViewport() is SubViewport view ? view.Size.Y : camera.GetWindow().Size.Y;
        int size = Mathf.Clamp(Mathf.CeilToInt(pixels * reach / half * Mathf.Max(scale, 0.7f) / SizeStep) * SizeStep, Smallest, Largest);
        // It may be larger than needed. Every other size means new buffers in the middle of a fight, and the view narrows on the way to the eye.
        if (size > m_View.Size.X || size * 2 <= m_View.Size.X)
        {
            m_View.Size = new Vector2I(size, size);
        }
    }

    /// <summary>The same light and air, without everything that has to look at the whole world once more.</summary>
    private void Follow(Viewport like, Godot.Environment? air)
    {
        // The engine has prepared all materials for this number of samples. Another one would stop the picture.
        m_View.Msaa3D = like.Msaa3D;
        m_View.ScreenSpaceAA = like.Msaa3D == Viewport.Msaa.Disabled ? Viewport.ScreenSpaceAAEnum.Smaa : Viewport.ScreenSpaceAAEnum.Disabled;
        m_View.AnisotropicFilteringLevel = like.AnisotropicFilteringLevel;
        m_View.MeshLodThreshold = like.MeshLodThreshold * 1.5f;
        if (air is null)
        {
            return;
        }

        if (m_AirOf != air || m_Air is null)
        {
            m_AirOf = air;
            m_Air = (Godot.Environment)air.Duplicate();
            // Dark corners are measured in the picture. In a larger one they would be larger, too, and everything in it a little darker.
            (m_Air.SdfgiEnabled, m_Air.SsilEnabled, m_Air.SsaoEnabled, m_Air.SsrEnabled, m_Air.VolumetricFogEnabled, m_Air.GlowEnabled) = (false, false, false, false, false, false);
            m_Eye.Environment = m_Air;
        }

        // Lightning, the alarm and the weather change these at any time.
        m_Air.Sky = air.Sky;
        (m_Air.AmbientLightColor, m_Air.AmbientLightEnergy, m_Air.AmbientLightSkyContribution) = (air.AmbientLightColor, air.AmbientLightEnergy, air.AmbientLightSkyContribution);
        (m_Air.FogLightColor, m_Air.FogDensity, m_Air.FogAerialPerspective, m_Air.FogLightEnergy, m_Air.FogEnabled) = (air.FogLightColor, air.FogDensity, air.FogAerialPerspective, air.FogLightEnergy, air.FogEnabled);
        // Under water these are others. Two different ones would make the engine calculate what the sky lights twice for every picture.
        (m_Air.FogSunScatter, m_Air.FogSkyAffect) = (air.FogSunScatter, air.FogSkyAffect);
        (m_Air.AdjustmentContrast, m_Air.AdjustmentBrightness, m_Air.AdjustmentSaturation, m_Air.TonemapExposure) = (air.AdjustmentContrast, air.AdjustmentBrightness, air.AdjustmentSaturation, air.TonemapExposure);
    }
}
