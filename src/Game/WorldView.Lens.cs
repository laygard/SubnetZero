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

    /// <summary>What can be seen in the glass of the own sight. Has to be called for every picture.</summary>
    public void ShowSight(Camera3D camera, SightView? sight) =>
        m_SightGlass.Show(camera, sight, m_Environment, m_Graphics[GraphicsParts.Upscaling] == 0 || !HasEverything ? 1 : GraphicsParts.ScaleOf(m_Graphics[GraphicsParts.Scale]));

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
