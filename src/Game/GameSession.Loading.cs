using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;
using SubnetZero.Net;

namespace SubnetZero.Game;

/// <summary>Builds the world in small steps, so that the picture goes on: before the first match and whenever the map changes.</summary>
public sealed partial class GameSession
{
    private const double WeightOfRest = 400_000;

    /// <summary>
    /// How long the shaders take on a new graphics card, compared to everything that is loaded and built. First they are translated
    /// for any card, then for this one. That lasts most of the time, so the bar needs the room for it.
    /// </summary>
    private const double ShadersPerWorld = 2.5;
    private const double PipelinesPerWorld = 4;

    /// <summary>The same on a card that is known. Only the first visit to a map takes a moment.</summary>
    private const double UsualPipelinesPerWorld = 0.15;

    /// <summary>The first pictures of a new world take longer than the others. Nobody has to see that.</summary>
    private const int HiddenPictures = 3;

    /// <summary>Before those the map appears in so many parts.</summary>
    private const int RevealingPictures = 10;

    /// <summary>So many seconds the loading screen waits for the rays at most. After that they come in during the match.</summary>
    private const float RayPatience = 10;
    private const double WeightPerPicture = 500_000;

    /// <summary>A player who may only watch gets no place on the map.</summary>
    private const double PatienceForStart = 2;

    private LoadingJob? m_Job;
    private BackgroundWork? m_Files;
    private ModAssets.MapModel? m_NewModel;
    private bool m_Entered;
    private int m_PicturesLeft;
    private double m_EnteredFor;
    private bool m_IsPrepared;

    /// <summary>True until the first picture of the map can be shown.</summary>
    public bool IsLoading { get; private set; } = true;

    /// <summary>The first time takes everything, later only the map is new.</summary>
    public bool IsChangingMap { get; private set; }

    /// <summary>The world stands, but the player first reads what is played here. Until <see cref="Enter"/> the server lets nobody shoot at them.</summary>
    public bool WaitsForPlayer { get; private set; }

    /// <summary>Whether it waits for the player at all before the first match.</summary>
    public bool AsksFirst { get; init; }

    /// <summary>Finished share of the work for the map, 0 to 1.</summary>
    public float LoadingProgress => m_Job?.Progress ?? (m_Entered || WaitsForPlayer ? 1 : 0);

    /// <summary>The world stands, the graphics card gets to know it.</summary>
    public bool IsPreparingGraphics { get; private set; }

    /// <summary>Every program exists that the engine can translate without a graphics card.</summary>
    public bool KnowsShaders { get; private set; }

    /// <summary>That takes unusually long, because it has never happened on this computer before.</summary>
    public bool TakesLonger => m_World.WarmUp.IsLong || (m_World.WarmUp.IsNewCard && !WaitsForPlayer);

    /// <summary>For how long the graphics card has been at it.</summary>
    public int PreparingSeconds => (int)m_World.WarmUp.Seconds;

    /// <summary>Returns true while there is nothing to play yet.</summary>
    private bool UpdateLoading(double delta)
    {
        bool connected = m_Client.Status == ClientStatus.Connected;
        if (m_Job is not null && m_ShownMap != m_Client.Map.Original)
        {
            // Changed again before it was finished.
            StopLoading();
        }

        if (m_Job is null && ((m_Client.CanBuildWorld && !WaitsForPlayer) || (connected && m_ShownMap != m_Client.Map.Original)))
        {
            IsLoading = true;
            IsChangingMap = connected;
            m_Entered = false;
            IsPreparingGraphics = false;
            m_ShownMap = m_Client.Map.Original;
            m_Hud.Visible = false;
            // Nobody sees the half finished world, so it does not have to be drawn.
            GetViewport().Disable3D = true;
            m_Job = new LoadingJob(BuildWorld);
        }

        if (!IsLoading)
        {
            return false;
        }

        if (m_Job is null)
        {
            // First its picture behind the loading screen.
            return !m_Entered || !FinishLoading(delta);
        }

        if (connected)
        {
            StandStill(delta);
        }

        if (AdvanceJob(m_Job))
        {
            StopLoading();
            if (AsksFirst && !connected)
            {
                WaitsForPlayer = true;
                // Covered by the screen with the rules, for as long as somebody reads.
                GetViewport().Disable3D = true;
            }
            else
            {
                Enter();
            }
        }

        return true;
    }

    /// <summary>Lets the player into the finished world.</summary>
    /// <param name="team">Where to begin, 0 if the server should decide.</param>
    public void Enter(byte team = 0)
    {
        WaitsForPlayer = false;
        GetViewport().Disable3D = false;
        m_Client.EnterWorld(team);
        m_Entered = true;
        m_PicturesLeft = HiddenPictures;
        m_World.OneFigurePerPicture = true;
        m_EnteredFor = 0;
    }

    private static bool AdvanceJob(LoadingJob job)
    {
        try
        {
            return job.Advance();
        }
        catch (Exception exception)
        {
            // Half a world is still better than a screen that never ends.
            GD.PushError(exception.ToString());
            return true;
        }
    }

    /// <summary>The game already runs, but the loading screen stays until its picture is really there.</summary>
    private bool FinishLoading(double delta)
    {
        m_EnteredFor += delta;
        if (delta > WorldView.SlowPicture)
        {
            // Smooth is impossible here, so at least it should be over soon.
            m_World.OneFigurePerPicture = false;
            m_PicturesLeft = Math.Min(m_PicturesLeft, 1);
        }

        if ((m_Client.Life != 0 && !m_World.MissesFigures) || m_EnteredFor > PatienceForStart)
        {
            m_PicturesLeft--;
        }

        if (m_PicturesLeft > 0)
        {
            return true;
        }

        m_Entered = false;
        IsLoading = false;
        IsChangingMap = false;
        m_World.OneFigurePerPicture = false;
        m_Hud.Visible = true;
        return true;
    }

    /// <summary>The server has to hear something, or it takes this player for lost.</summary>
    private void StandStill(double delta)
    {
        double tickSeconds = m_Client.TickSeconds;
        m_TickTime = Math.Min(m_TickTime + delta, tickSeconds * MaxTicksPerFrame);
        while (m_TickTime >= tickSeconds)
        {
            m_TickTime -= tickSeconds;
            m_Client.Tick(InputButtons.None, m_Yaw, m_Pitch);
        }

        // Shots of the last map or from behind the loading screen.
        while (m_Client.TryGetEvent(out _))
        {
        }
    }

    private void StopLoading()
    {
        m_Job?.Dispose();
        m_Job = null;
        m_Files?.Dispose();
        m_Files = null;
        if (m_NewModel?.Root is Node3D model && !model.IsInsideTree())
        {
            model.QueueFree();
        }

        m_NewModel = null;
        if (IsInsideTree())
        {
            GetViewport().Disable3D = false;
        }
    }

    private IEnumerable<LoadStep> BuildWorld(LoadingJob job)
    {
        bool first = !m_IsPrepared;
        ModAssets assets = m_Assets ??= new ModAssets(m_Client.Content) { TextureLevel = m_Settings.Graphics[GraphicsParts.Textures] };
        ModContent content = m_Client.Content;
        GameMap map = m_Client.Map.Original;
        Loca.Mods = content;

        List<LoadWork> files = [assets.MapWork(map, model => m_NewModel = model), .. assets.LawnWork(map, sown => m_World.Sown = sown), .. assets.TextureWork(map), .. assets.ModelWork(map.Details.Select(detail => detail.Model), ModAssets.PrepareDetail), .. assets.ModelWork(Enumerable.Range(0, m_Client.Decor.Count).Select(index => m_Client.Decor[index].Type).Where(type => type.IsLoose).Select(type => type.Model), keepsShapes: true), .. assets.ModelWork(Enumerable.Range(0, m_Client.Decor.Count).Select(index => m_Client.Decor[index].Type).Where(type => !type.IsLoose).Select(type => type.Model).Concat(ParkedModels(map, content)))];
        if (first)
        {
            // Loaded now, so that the picture does not stop when a weapon or a player appears for the first time.
            files.AddRange(assets.ModelWork(content.Characters.SelectMany(character => character.Looks.Select(look => look.Model).Prepend(character.Model)), PlayerFigure.SplitAnimations, standsAround: false));
            files.AddRange(assets.ModelWork(content.Characters.SelectMany(character => character.Looks.Select(look => look.Arms).Prepend(character.Arms)), OwnArms.Prepare, standsAround: false));
            files.AddRange(assets.ModelWork(content.Weapons.All.SelectMany(weapon => new[] { weapon.Model, weapon.Projectile?.Model }), standsAround: false));
        }

        double field = m_Client.Decor.Count * DecorView.WeightPerPiece;
        double weightOfWorld = files.Sum(file => file.Weight) + WorldView.WeightOf(map) + field + WeightOfRest + (RevealingPictures * WeightPerPicture);
        double weightOfShaders = first && m_World.WarmUp.IsNewCard ? weightOfWorld * ShadersPerWorld : 0;
        double weightOfPipelines = weightOfWorld * (weightOfShaders > 0 ? PipelinesPerWorld : UsualPipelinesPerWorld);
        job.Plan(weightOfWorld + weightOfShaders + weightOfPipelines);
        yield return LoadStep.Next;

        if (first)
        {
            // Before there is anything that the engine would have to translate once more.
            m_World.AddLight(m_Settings.Graphics);
            double left = weightOfShaders;
            void Learned(double share)
            {
                left -= weightOfShaders * share;
                job.Finish(weightOfShaders * share);
            }

            foreach (LoadStep step in m_World.WarmUp.LearnEffects(GetViewport(), m_Settings.Graphics, Learned))
            {
                yield return step;
            }

            // Less was left to do if an earlier loading was cancelled.
            job.Finish(left);
        }

        foreach (LoadStep step in m_World.LearnRays())
        {
            yield return step;
        }

        KnowsShaders = true;

        m_Files = new BackgroundWork(files);
        while (!m_Files.IsDone)
        {
            if (m_Files.TryStore(out double weight))
            {
                job.Finish(weight);
                yield return LoadStep.Next;
            }
            else
            {
                yield return LoadStep.Wait;
            }
        }

        if (m_NewModel is ModAssets.MapModel model)
        {
            m_World.HasOldThings = true;
            foreach (LoadStep step in m_World.Build(map, assets, model, m_Settings.Graphics, job))
            {
                yield return step;
            }
        }

        m_Loose.Map = map;
        m_Loose.Clear();
        yield return LoadStep.Next;
        m_Shards.Clear();
        m_Decor.IsStill = m_Client.DecorStaysStill;
        foreach (LoadStep step in m_Decor.Build(m_Client.Decor, assets, job))
        {
            yield return step;
        }

        m_World.HasOldThings = false;

        if (first)
        {
            m_Hud.UseAssets(assets);
            WishWeapons();
            m_ClientMods = new ClientMods(m_Client.Libraries, m_Settings.TrustedLibraries.ContainsKey, this, m_Client, problem => m_Hud.ShowNotice(Loca.Text("mods.problem", problem)));
            yield return LoadStep.Next;
            m_Client.WishGrenades([.. WishedGrenades()]);
            UpdateLook();
            SendKillCamWish();
            m_IsPrepared = true;
        }

        job.Finish(WeightOfRest);
        IsPreparingGraphics = true;
        yield return LoadStep.Wait;
        // What stays for the whole map moves to where it is left alone. Otherwise the first cleaning in the middle of a fight has to look at all of it.
        GC.Collect();
        GC.Collect();
        yield return LoadStep.Next;

        // Before the server lets the player in: nobody should be shot while the graphics card is still busy.
        LookAcross(map);
        foreach (LoadStep step in m_World.Reveal(RevealingPictures, share => job.Finish(weightOfPipelines * share), () => job.Finish(WeightPerPicture)))
        {
            yield return step;
        }

        // Rays read the whole map first. That takes a moment, which nobody should notice in a match.
        for (ulong start = Time.GetTicksMsec(); m_World.WantsRays && !m_World.KnowsRayMap && Time.GetTicksMsec() - start < RayPatience * 1000;)
        {
            yield return LoadStep.Wait;
        }

        m_World.WarmUp.RememberCard();
    }

    /// <summary>Vehicles that stand on the map or behind its border, and their windows. They are the largest models after the map itself.</summary>
    private static IEnumerable<string?> ParkedModels(GameMap map, ModContent content)
    {
        HashSet<string> scenery = [.. map.Scenery.Select(thing => thing.Type)];
        return map.Fixtures.Select(fixture => fixture.Type).Concat(content.Decor.Where(type => scenery.Contains(type.Id)))
            .SelectMany(type => (type.Panes ?? []).Select(pane => (string?)pane.Model).Append(type.Model));
    }

    /// <summary>From a starting point to the middle, where the first real picture will come from as well.</summary>
    private void LookAcross(GameMap map)
    {
        if (map.Spawns.Count == 0)
        {
            return;
        }

        m_Camera.Position = WorldView.ToGodot(map.Spawns[0].Position) + new Vector3(0, PlayerState.StandingHeight - PlayerState.EyeBelowTop, 0);
        var middle = new Vector3(0, m_Camera.Position.Y, 0);
        if (m_Camera.Position.DistanceTo(middle) > 1)
        {
            m_Camera.LookAt(middle);
        }
    }

    /// <summary>The weapons that the player has chosen before, if this server has them.</summary>
    private void WishWeapons()
    {
        foreach (string id in new[] { m_Settings.Primary, m_Settings.Secondary, m_Settings.Melee })
        {
            if (m_Client.Weapons.All.Any(weapon => weapon.Id == id))
            {
                byte number = m_Client.Weapons.NumberOf(id);
                m_Client.WantedPrimary = m_Client.Weapons[number].Slot == 1 ? number : m_Client.WantedPrimary;
                m_Client.WantedSecondary = m_Client.Weapons[number].Slot == 2 ? number : m_Client.WantedSecondary;
                m_Client.WantedMelee = m_Client.Weapons[number].Slot == 3 ? number : m_Client.WantedMelee;
            }
        }
    }
}
