using System.Linq;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Blur while aiming and while the view moves, see <see cref="LensBlur"/>.</summary>
public sealed partial class WorldView
{
    /// <summary>How much less movements smear with the sights at the eye. That is when precision counts.</summary>
    private const float CalmWhileAiming = 0.7f;

    private readonly LensBlur m_Lens = new();
    private readonly SightGlass m_SightGlass = new();
    private float m_AimBlur;

    private float SightScale => m_Graphics[GraphicsParts.Upscaling] == 0 || !HasEverything ? 1 : GraphicsParts.ScaleOf(m_Graphics[GraphicsParts.Scale]);

    /// <summary>What can be seen in the glass of the own sight. Has to be called for every picture.</summary>
    public void ShowSight(Camera3D camera, SightView? sight)
    {
        m_SightGlass.Show(camera, sight, m_Environment, SightScale);
        FollowSun(camera);
    }

    /// <summary>
    /// The same sun once more for the glass of a scope, with half as many stages of shadows. Each stage draws everything that throws a
    /// shadow again, and the narrow view through a scope hardly needs them.
    /// </summary>
    private readonly DirectionalLight3D m_LensSun = new() { Layers = LensSunLayer, Visible = false };

    private void FollowSun(Camera3D camera)
    {
        m_LensSun.Visible = m_SightGlass.IsDrawn && m_Sun.Visible;
        if (!m_LensSun.Visible)
        {
            return;
        }

        if ((camera.CullMask & LensSunLayer) != 0)
        {
            camera.CullMask &= ~LensSunLayer;
        }

        m_LensSun.GlobalBasis = m_Sun.GlobalBasis;
        (m_LensSun.LightColor, m_LensSun.LightEnergy, m_LensSun.LightAngularDistance, m_LensSun.LightCullMask, m_LensSun.SkyMode) = (m_Sun.LightColor, m_Sun.LightEnergy, m_Sun.LightAngularDistance, m_Sun.LightCullMask, m_Sun.SkyMode);
        (m_LensSun.ShadowEnabled, m_LensSun.ShadowCasterMask, m_LensSun.ShadowBlur, m_LensSun.ShadowBias, m_LensSun.ShadowNormalBias, m_LensSun.ShadowOpacity) = (m_Sun.ShadowEnabled, m_Sun.ShadowCasterMask, m_Sun.ShadowBlur, m_Sun.ShadowBias, m_Sun.ShadowNormalBias, m_Sun.ShadowOpacity);
        (m_LensSun.DirectionalShadowMaxDistance, m_LensSun.DirectionalShadowFadeStart, m_LensSun.DirectionalShadowBlendSplits) = (m_Sun.DirectionalShadowMaxDistance, m_Sun.DirectionalShadowFadeStart, m_Sun.DirectionalShadowBlendSplits);
        m_LensSun.DirectionalShadowMode = AutoTest.Switch("--lens-all-shadows") ? m_Sun.DirectionalShadowMode : DirectionalLight3D.ShadowMode.Parallel2Splits;
        m_LensSun.DirectionalShadowSplit1 = m_LensSun.DirectionalShadowMode == m_Sun.DirectionalShadowMode ? m_Sun.DirectionalShadowSplit1 : 0.35f;
        (m_LensSun.DirectionalShadowSplit2, m_LensSun.DirectionalShadowSplit3) = (m_Sun.DirectionalShadowSplit2, m_Sun.DirectionalShadowSplit3);
    }

    /// <summary>In how many directions the glass of a scope looks while loading.</summary>
    private const int SightTurns = 4;

    /// <summary>
    /// While loading: what the glass of a scope needs is made now, or the first aimed shots would have to wait for it. It is the same
    /// picture as later, but wide and once all around, so that it has drawn what stands there and the shadows of the lamps.
    /// </summary>
    /// <param name="turn">Which of the directions, null for the end.</param>
    private void PrepareSight(int? turn)
    {
        if (GetViewport().GetCamera3D() is Camera3D camera && HasEverything && m_Graphics[GraphicsParts.Scopes] > 0)
        {
            const float away = 0.08f;
            // As large as the largest scope at the eye, so that its buffers are there as well
            float approach = Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2) / Mathf.Tan(Mathf.DegToRad(camera.Fov * ViewModel.ScopeApproach) / 2);
            float radius = (m_Assets?.Content.Weapons.All ?? []).Where(weapon => weapon.HasLens)
                .Select(weapon => weapon.Aim!.Lens!.Value / ViewModel.EyeDistance(weapon)).DefaultIfEmpty(0.16f).Max() * away * approach;
            // 100 degrees instead of a few
            float larger = Mathf.Tan(Mathf.DegToRad(50)) / SightGlass.ReachOf(radius / away);
            float fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(camera.Fov) / 2) * larger));
            m_SightGlass.Show(camera, turn is null ? null : new SightView(camera.GlobalTransform.TranslatedLocal(new Vector3(0, 0, -away)), radius, away, fov, 1), m_Environment, SightScale, (turn ?? 0) * Mathf.Tau / SightTurns);
            FollowSun(camera);
        }
    }

    public SightGlass SightGlass => m_SightGlass;

    /// <summary>Has to be called for every picture in which somebody aims.</summary>
    /// <param name="aim">0 to 1, how far the sights are at the eye.</param>
    /// <param name="sights">Distance of the sights in meters.</param>
    public void ShowAim(float aim, float sights)
    {
        m_AimBlur = Mathf.SmoothStep(0.6f, 1, aim);
        m_Lens.SightDistance = sights;
    }

    /// <summary>Translates its program while loading. Otherwise the first aimed shot would have to wait for it.</summary>
    private void PrepareLens(GraphicsChoice graphics)
    {
        if (HasEverything && (graphics[GraphicsParts.AimBlur] > 0 || graphics[GraphicsParts.MotionBlur] > 0))
        {
            m_Lens.Prepare();
        }
    }

    private void UpdateLens(float delta)
    {
        float aim = m_Graphics[GraphicsParts.AimBlur] > 0 ? AutoTest.Switch("--lens-always") ? 1 : m_AimBlur : 0;
        int level = m_Graphics[GraphicsParts.MotionBlur];
        bool isOn = HasEverything && (aim > 0.01f || level > 0);
        (m_Lens.Aim, m_Lens.Delta) = (aim, delta);
        m_Lens.Shutter = level switch { 0 => 0, 1 => 1f / 120, _ => 1f / 60 } * (1 - (CalmWhileAiming * m_AimBlur));
        m_Lens.LongestSmear = level == 1 ? 0.02f : 0.04f;
        m_AimBlur = 0;
        if (m_Lens.Enabled != isOn)
        {
            m_Lens.Enabled = isOn;
            m_Lens.Restart();
        }
    }
}
