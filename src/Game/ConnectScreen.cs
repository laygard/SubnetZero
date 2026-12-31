using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;
using SubnetZero.ModApi;

namespace SubnetZero.Game;

public enum ConnectStage
{
    Connect,
    Mods,
    Map,
}

/// <summary>What is known about the server and how far everything is. Whatever is missing is not shown.</summary>
public sealed record ConnectView
{
    /// <summary>The address, as long as there is no map to show.</summary>
    public string Address { get; init; } = "";

    public string Server { get; init; } = "";

    /// <summary>Players and ping.</summary>
    public string Details { get; init; } = "";

    public string? MapId { get; init; }
    public GameMap? Map { get; init; }
    public GameModeInfo? Mode { get; init; }

    /// <summary>What the host has set.</summary>
    public IReadOnlyList<MatchFact> Rules { get; init; } = [];

    /// <summary>Where the picture of the map comes from.</summary>
    public ModContent? Content { get; init; }

    public ConnectStage Stage { get; init; }

    /// <summary>Finished share of the current step, or null if nobody can know it.</summary>
    public float? Share { get; init; }

    public string StageText { get; init; } = "";
    public string StageDetails { get; init; } = "";

    /// <summary>What became of the mods, once that is over.</summary>
    public string ModsResult { get; init; } = "";

    /// <summary>What the player has to answer before it goes on.</summary>
    public ConnectQuestion? Question { get; init; }

    /// <summary>The connection stays, only the map is new.</summary>
    public bool OnlyMap { get; init; }

    /// <summary>The match had already begun. There are no steps to show for it.</summary>
    public bool HasBegun { get; init; }
}

/// <param name="Title">Stands in place of the map. Empty if there is nothing to ask, only to confirm.</param>
public sealed record ConnectQuestion(string Title, string Text, IReadOnlyList<ConnectChoice> Choices);

/// <param name="Use">Null if it cannot be chosen at the moment.</param>
public sealed record ConnectChoice(string Text, string Details, Action? Use);

/// <param name="Password">Asks for a password. The action gets what was typed.</param>
public sealed record ConnectProblem(string Title, string Text, Action? Retry = null, Action<string>? Password = null);

/// <summary>
/// The screen between the menu and the game: a large picture of the map, what is played there, and three steps with their real progress.
/// If something goes wrong, the reason and the way on are shown at the same place.
/// </summary>
public sealed partial class ConnectScreen : Control
{
    private const int BlocksPerStep = 28;
    private const float Border = 56;
    private const float StepGap = 40;
    private const float PlateWidth = 478;
    private const float TextWidth = 860;

    /// <summary>What the buttons above the tip need.</summary>
    private const float ChoicesHeight = 72;
    private const float TallChoicesHeight = 112;
    private const int MostAnswers = 3;
    private const float FadeSeconds = 0.3f;
    private const float PictureSeconds = 0.5f;
    private const float ZoomSeconds = 48;
    private const float MostZoom = 0.05f;
    private const double TipSeconds = 7;
    private const float BlockGap = 6;
    private const float PlanHeight = 430;
    private const float PlanFromBelow = 642;
    private const float RulesTop = 156;
    private const float RuleHeight = 28;
    private const int RulesPerColumn = 8;
    private const int MostRules = 2 * RulesPerColumn;

    private static readonly Font m_Large = ResourceLoader.Exists("res://anton.ttf") ? GD.Load<Font>("res://anton.ttf") : HudTheme.Font;
    private static readonly GradientTexture2D m_FromBelow = Shade(new Vector2(0, 1), new Vector2(0, 0), (0, 0.9f), (0.32f, 0.62f), (0.75f, 0.1f), (1, 0.28f));
    private static readonly GradientTexture2D m_FromLeft = Shade(new Vector2(0, 0), new Vector2(1, 0), (0, 0.6f), (0.55f, 0), (1, 0));

    private readonly Texture2D? m_Title = GD.Load<Texture2D>("res://title.jpg");
    private readonly Texture2D? m_Logo = GD.Load<Texture2D>("res://logo.png");
    private readonly HBoxContainer m_Choices = new();
    private readonly LineEdit m_Edit = new() { Secret = true, MaxLength = 32, CustomMinimumSize = new Vector2(320, 56) };
    private readonly HBoxContainer m_Answers = new() { Visible = false };
    private readonly Button[] m_AnswerButtons = [.. Enumerable.Range(0, MostAnswers).Select(_ => new Button())];
    private readonly Button m_First = new();
    private readonly Button m_Back = new();
    private readonly PlanView m_Plan = new();
    private ConnectView m_View = new();
    private ConnectProblem? m_Problem;
    private Texture2D? m_Picture;
    private Texture2D? m_OldPicture;
    private Task<Image?>? m_Reading;
    private Task<MapPicture>? m_Drawing;
    private string? m_PictureOf;
    private GameMap? m_PlanOf;
    private (GameMap? Map, string? Mode, ModContent? Content) m_Asked;
    private float m_PictureAge = PictureSeconds;
    private float m_Time;
    private float m_FadeLeft;
    private bool m_Leaving;
    private double m_TipLeft;
    private int m_Tip;
    private IReadOnlyList<string> m_Tips = [];

    /// <summary>Escape, or the way back after a problem.</summary>
    public event Action? Cancelled;

    public bool HasProblem => m_Problem is not null && Visible;

    /// <summary>The most important texts, for automatic tests.</summary>
    public string ShownText => !Visible ? "" : m_Problem is not null ? $"{m_Problem.Title}\n{m_Problem.Text}" : $"{Heading}\n{(m_View.Question is ConnectQuestion question ? $"{question.Title}: {string.Join(", ", question.Choices.Select(choice => $"[{choice.Text}] {choice.Details}{(choice.Use is null ? " -" : "")}"))}\n" : "")}{m_View.StageText} {m_View.StageDetails}\n{string.Join('\n', m_View.Rules.Select(rule => $"{rule.Name}: {rule.Value}"))}";

    /// <summary>The buttons leave the line with the tip free, for automatic tests.</summary>
    public bool AnswersFit => !m_Answers.Visible || m_Answers.Position.Y + m_Answers.Size.Y <= Size.Y - 160;

    public IReadOnlyList<MatchFact> ShownRules => Visible ? m_View.Rules : [];

    private string Heading => m_View.MapId is null ? m_View.Address : m_View.Map is null ? m_View.MapId : Loca.Text(m_View.Map.NameKey);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        AddChild(m_Plan);
        AddChild(m_Choices);
        m_Choices.AddThemeConstantOverride("separation", 14);
        foreach (Control choice in new Control[] { m_Edit, m_First, m_Back })
        {
            choice.AddThemeFontOverride("font", HudTheme.Font);
            choice.AddThemeFontSizeOverride("font_size", 26);
            m_Choices.AddChild(choice);
        }

        AddChild(m_Answers);
        m_Answers.AddThemeConstantOverride("separation", 14);
        for (int i = 0; i < m_AnswerButtons.Length; i++)
        {
            int number = i;
            Button button = m_AnswerButtons[i];
            button.AddThemeFontOverride("font", HudTheme.Font);
            button.AddThemeFontSizeOverride("font_size", 26);
            button.Pressed += () => Answer(number);
            m_Answers.AddChild(button);
        }

        m_First.Pressed += UseFirst;
        m_Back.Pressed += () => Cancelled?.Invoke();
        m_Edit.TextSubmitted += _ => UseFirst();
    }

    /// <summary>Shows how far everything is. Call it again with every change.</summary>
    public void Show(ConnectView view)
    {
        bool begins = !Visible || m_Leaving || m_Problem is not null;
        IReadOnlyList<string> tips = view.Stage == ConnectStage.Mods && view.Share is not null ? ["tip.mods_stay", .. ConnectTips.For(view.Mode)] : ConnectTips.For(view.Mode);
        if (begins || !tips.SequenceEqual(m_Tips))
        {
            // Somebody may be reading it. If it still fits, it stays until its time is over.
            int same = begins || m_Tips.Count == 0 ? -1 : tips.ToList().IndexOf(m_Tips[m_Tip % m_Tips.Count]);
            m_TipLeft = same < 0 ? TipSeconds : m_TipLeft;
            m_Tip = same >= 0 ? same : (int)(GD.Randi() % (uint)Math.Max(1, tips.Count));
            m_Tips = tips;
        }

        // Asked anew. What only changes its numbers keeps its buttons and the marked one.
        bool asks = view.Question is not null && (begins || m_View.Question?.Title != view.Question.Title);
        m_View = view;
        m_Problem = null;
        Begin();
        ShowAnswers(asks);
    }

    /// <summary>Chooses an answer, 0 is the first one.</summary>
    public void Answer(int number)
    {
        if (Visible && !m_Leaving && m_Problem is null && m_View.Question?.Choices.ElementAtOrDefault(number)?.Use is Action use)
        {
            use();
        }
    }

    private void ShowAnswers(bool asks)
    {
        IReadOnlyList<ConnectChoice> choices = m_View.Question?.Choices ?? [];
        for (int i = 0; i < m_AnswerButtons.Length; i++)
        {
            Button button = m_AnswerButtons[i];
            button.Visible = i < choices.Count;
            if (!button.Visible)
            {
                continue;
            }

            (string text, string details, Action? use) = choices[i];
            button.Text = details.Length == 0 ? text : $"{text}\n{details}";
            button.Disabled = use is null;
            button.CustomMinimumSize = new Vector2(choices.Count == 1 ? 220 : 0, 0);
            if (asks)
            {
                Paint(button, filled: choices.Count == 1);
            }
        }

        // A row never gets smaller by itself, and the question before may have had higher buttons.
        m_Answers.ResetSize();
        if (asks)
        {
            // Deferred: the key that led here must not press the button as well.
            m_AnswerButtons.FirstOrDefault(button => button is { Visible: true, Disabled: false })?.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>Something went wrong, or the player has to do something first. The picture and the server stay.</summary>
    public void Show(ConnectProblem problem)
    {
        m_Problem = problem;
        m_Edit.Visible = problem.Password is not null;
        m_Edit.Text = "";
        m_Edit.PlaceholderText = Loca.Text("connect.password");
        m_First.Visible = problem.Retry is not null || problem.Password is not null;
        m_First.Text = Loca.Text(problem.Password is null ? "leave.retry" : "connect.join");
        m_Back.Text = Loca.Text("connect.back");
        Paint(m_First, filled: true);
        Paint(m_Back, filled: !m_First.Visible);
        m_Edit.AddThemeStyleboxOverride("normal", Box(new Color(0.04f, 0.05f, 0.06f, 0.92f), HudTheme.Accent));
        m_Edit.AddThemeStyleboxOverride("focus", Box(new Color(0, 0, 0, 0), HudTheme.Accent));
        Begin();
        // Deferred: the key that led here must not press the button as well.
        (m_Edit.Visible ? m_Edit : m_First.Visible ? m_First : (Control)m_Back).CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>The game is ready behind it.</summary>
    public void FadeOut()
    {
        if (Visible && !m_Leaving)
        {
            m_Leaving = true;
            m_FadeLeft = FadeSeconds;
            m_Choices.Visible = false;
            m_Answers.Visible = false;
        }
    }

    public void Close()
    {
        Visible = false;
        m_Problem = null;
    }

    public override void _Input(InputEvent @event)
    {
        if (Visible && !m_Leaving && @event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            Cancelled?.Invoke();
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        m_Time += (float)delta;
        m_PictureAge += (float)delta;
        m_TipLeft -= delta;
        if (m_TipLeft <= 0 && m_Tips.Count > 0)
        {
            m_Tip = (m_Tip + 1) % m_Tips.Count;
            m_TipLeft = TipSeconds;
        }

        if (m_Leaving)
        {
            m_FadeLeft -= (float)delta;
            Modulate = new Color(1, 1, 1, Mathf.Clamp(m_FadeLeft / FadeSeconds, 0, 1));
            if (m_FadeLeft <= 0)
            {
                Close();
                return;
            }
        }

        TakePictures();
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawBackground();
        if (m_Logo is not null)
        {
            // Half as large as in the menu: here the map counts.
            DrawTextureRect(m_Logo, new Rect2(new Vector2(Border, 44), m_Logo.GetSize() / 2), false);
        }

        float right = Size.X - Border;
        if (m_View.Server.Length > 0)
        {
            var plate = new Rect2(right - PlateWidth, 44, PlateWidth, m_View.Details.Length > 0 ? 96 : 66);
            DrawStyleBox(HudTheme.Panel(HudTheme.Accent), plate);
            Write(new Vector2(plate.Position.X + 25, 88), m_View.Server, 30, HudTheme.Text, PlateWidth - 45);
            Write(new Vector2(plate.Position.X + 25, 118), m_View.Details, 21, HudTheme.Dim, PlateWidth - 45);
        }

        if (m_Problem is null or { Password: not null } && !m_View.HasBegun)
        {
            DrawRules();
        }

        float bottom = Size.Y - 200;
        if (m_Problem is not null)
        {
            DrawProblem(m_Problem, bottom);
        }
        else
        {
            string text = m_View.MapId is null ? Loca.Text("connect.waiting") : string.Join("\n\n", new[] { m_View.Mode?.DescriptionKey is string key ? Loca.Text(key) : "", m_View.Map is GameMap map ? ModeText.Describe(map) : "" }.Where(part => part.Length > 0));
            if (m_View.Question is ConnectQuestion { Title.Length: > 0 } question)
            {
                DrawTexts(Heading, question.Title, question.Text, bottom - TallChoicesHeight, 150);
                DrawTip();
                DrawSteps();
                return;
            }

            bottom -= m_View.Question is null ? 0 : ChoicesHeight;
            string above = m_View.MapId is null ? Loca.Text("connect.to") : m_View.Mode is null ? "" : Loca.Text(m_View.Mode.NameKey);
            DrawTexts(above, Heading.ToUpperInvariant(), text, bottom, 200);
            DrawTip();
        }

        if (!m_View.HasBegun)
        {
            DrawSteps();
        }
    }

    private void Begin()
    {
        Visible = true;
        Modulate = Colors.White;
        m_Leaving = false;
        m_Choices.Visible = m_Problem is not null;
        m_Answers.Visible = m_Problem is null && m_View.Question is not null;
        Ask();
    }

    private void UseFirst()
    {
        if (m_Problem?.Password is Action<string> password)
        {
            password(m_Edit.Text.Trim());
        }
        else
        {
            m_Problem?.Retry?.Invoke();
        }
    }

    /// <summary>Starts reading the picture and the plan of another map.</summary>
    private void Ask()
    {
        if (m_Asked == (m_View.Map, m_View.Mode?.Id, m_View.Content))
        {
            return;
        }

        m_Asked = (m_View.Map, m_View.Mode?.Id, m_View.Content);
        string? file = m_View.Map is GameMap map && m_View.Content is ModContent content ? FindPicture(map, content) : null;
        if (file != m_PictureOf)
        {
            m_PictureOf = file;
            m_Reading = BackgroundWork.Start(() => file is null ? null : Read(file));
        }

        if (m_View.Map != m_PlanOf)
        {
            m_PlanOf = m_View.Map;
            m_Plan.Map = null;
            m_Drawing = m_PlanOf is GameMap plan ? BackgroundWork.Start(() => MapPicture.Of(plan)) : null;
        }

        m_Plan.ShowsSites = m_View.Mode is not null && m_View.Content is not null && UsesSites(m_View.Mode, m_View.Content);
    }

    private void TakePictures()
    {
        if (m_Reading is { IsCompleted: true } reading)
        {
            m_Reading = null;
            m_OldPicture = m_Picture ?? m_Title;
            m_Picture = reading.IsCompletedSuccessfully && reading.Result is Image image ? ImageTexture.CreateFromImage(image) : m_Title;
            m_PictureAge = m_OldPicture == m_Picture ? PictureSeconds : 0;
        }

        if (m_Drawing is { IsCompleted: true } drawing)
        {
            m_Drawing = null;
            m_Plan.Map = drawing.IsCompletedSuccessfully ? m_PlanOf : null;
        }

        m_Plan.Visible = m_Plan.Map is not null && m_Problem is null;
        m_Plan.Position = new Vector2(Size.X - Border - PlateWidth, Size.Y - PlanFromBelow);
        m_Plan.Size = new Vector2(PlateWidth, PlanHeight);
        m_Choices.Position = new Vector2(Border, Size.Y - 236);
        m_Answers.Position = new Vector2(Border, Size.Y - 164 - (m_View.Question?.Title.Length > 0 ? TallChoicesHeight : ChoicesHeight));
    }

    /// <summary>The wide picture is made for this screen. Maps that have none show the one from the menu.</summary>
    private static string? FindPicture(GameMap map, ModContent content)
    {
        if (map.Model is not string model)
        {
            return null;
        }

        string start = model[..^Path.GetExtension(model).Length];
        return new[] { $"{start}_wide.jpg", $"{start}.jpg" }.Where(content.Exists).Select(content.Locate).FirstOrDefault();
    }

    private static Image? Read(string file)
    {
        var image = new Image();
        return image.LoadJpgFromBuffer(File.ReadAllBytes(file)) == Error.Ok ? image : null;
    }

    /// <summary>Whether A and B mean anything in this mode. Only its script knows.</summary>
    private static bool UsesSites(GameModeInfo mode, ModContent content)
    {
        try
        {
            return content.ReadModeScript(mode).Source.Contains("\"site_", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is ModException or IOException)
        {
            return false;
        }
    }

    private void DrawBackground()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.06f, 0.075f, 0.085f));
        float share = Mathf.Clamp(m_PictureAge / PictureSeconds, 0, 1);
        if (share < 1)
        {
            DrawCovering(m_OldPicture, 1);
        }

        DrawCovering(m_Picture ?? m_Title, share);
        DrawTextureRect(m_FromBelow, new Rect2(Vector2.Zero, Size), false);
        DrawTextureRect(m_FromLeft, new Rect2(Vector2.Zero, Size), false);
        if (m_Problem is not null)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.02f, 0.03f, 0.035f, 0.35f));
        }
    }

    private void DrawCovering(Texture2D? picture, float opacity)
    {
        if (picture is null)
        {
            return;
        }

        float zoom = 1 + (MostZoom * (0.5f - (0.5f * Mathf.Cos(m_Time / ZoomSeconds * Mathf.Tau))));
        Vector2 size = picture.GetSize();
        size *= Mathf.Max(Size.X / size.X, Size.Y / size.Y) * zoom;
        DrawTextureRect(picture, new Rect2((Size - size) / 2, size), false, new Color(1, 1, 1, opacity));
    }

    /// <summary>From the bottom up, so that long texts never reach the steps below.</summary>
    private void DrawTexts(string above, string heading, string text, float bottom, int headingSize)
    {
        const int textSize = 27;
        const int aboveSize = 34;
        float height = text.Length == 0 ? 0 : HudTheme.Font.GetMultilineStringSize(text, HorizontalAlignment.Left, TextWidth, textSize).Y;
        if (height > 0)
        {
            DrawMultilineString(HudTheme.Font, new Vector2(Border, bottom - height + HudTheme.Font.GetAscent(textSize)), text, HorizontalAlignment.Left, TextWidth, textSize, modulate: HudTheme.Text);
        }

        // Long names get smaller, they must not run into the plan.
        float space = Size.X - (2 * Border) - PlateWidth - 50;
        float width = m_Large.GetStringSize(heading, HorizontalAlignment.Left, -1, headingSize).X;
        int size = width > space ? (int)(headingSize * space / width) : headingSize;
        float line = bottom - height - 34;
        DrawString(m_Large, new Vector2(Border - 3, line), heading, HorizontalAlignment.Left, -1, size, HudTheme.Text);
        float capitals = size * 0.86f;
        Write(new Vector2(Border, line - capitals - 26), above, aboveSize, HudTheme.Accent, space);
    }

    /// <summary>What the host has set, between the server and the plan. A second column grows to the left.</summary>
    private void DrawRules()
    {
        IReadOnlyList<MatchFact> rules = MatchFacts.Shorten(m_View.Rules, MostRules);
        if (rules.Count == 0)
        {
            return;
        }

        const int size = 21;
        const float side = 25;
        int columns = (rules.Count + RulesPerColumn - 1) / RulesPerColumn;
        int lines = (rules.Count + columns - 1) / columns;
        var plate = new Rect2(Size.X - Border - (PlateWidth * columns), RulesTop, PlateWidth * columns, (lines * RuleHeight) + 28);
        DrawStyleBox(HudTheme.Panel(HudTheme.Accent), plate);
        for (int i = 0; i < rules.Count; i++)
        {
            MatchFact rule = rules[i];
            float left = plate.Position.X + side + (i / lines * PlateWidth);
            float y = RulesTop + 14 + ((i % lines) * RuleHeight) + 21;
            float value = WidthOf(rule.Value, size);
            Write(new Vector2(left, y), rule.Name, size, HudTheme.Dim, PlateWidth - (2 * side) - value - 12);
            Write(new Vector2(left + PlateWidth - (2 * side) - value, y), rule.Value, size, rule.Changed ? HudTheme.Accent : HudTheme.Text);
        }
    }

    private void DrawProblem(ConnectProblem problem, float bottom) =>
        DrawTexts(m_View.Server.Length > 0 ? m_View.Server : m_View.Address, problem.Title.ToUpperInvariant(), problem.Text, bottom - 72, 150);

    private void DrawTip()
    {
        float y = Size.Y - 132;
        const int size = 24;
        string escape = Loca.Text(m_View.OnlyMap ? "connect.menu" : "connect.cancel");
        float width = WidthOf(escape, size);
        float right = Size.X - Border;
        Write(new Vector2(right - width, y), escape, size, HudTheme.Dim);
        float key = WidthOf("Esc", 20) + 20;
        DrawKey(new Vector2(right - width - key - 10, y), "Esc");
        if (m_Tips.Count == 0)
        {
            return;
        }

        float x = Border;
        string word = Loca.Text("connect.tip");
        Write(new Vector2(x, y), word, size, HudTheme.Accent);
        x += WidthOf(word, size) + 12;
        foreach ((string text, bool isKey) in Loca.Parts(m_Tips[m_Tip % m_Tips.Count]))
        {
            if (isKey)
            {
                x += DrawKey(new Vector2(x, y), text) + 4;
            }
            else
            {
                Write(new Vector2(x, y), text, size, HudTheme.Text with { A = 0.86f });
                x += WidthOf(text, size) + 4;
            }
        }
    }

    /// <summary>Returns the width.</summary>
    private float DrawKey(Vector2 place, string name)
    {
        const int size = 20;
        float width = WidthOf(name, size) + 20;
        var style = Box(new Color(0.03f, 0.04f, 0.05f, 0.8f), HudTheme.Text with { A = 0.8f });
        style.SetCornerRadiusAll(4);
        style.SetBorderWidthAll(1);
        DrawStyleBox(style, new Rect2(place.X, place.Y - 21, width, 28));
        Write(place + new Vector2(10, 0), name, size, HudTheme.Text);
        return width;
    }

    private void DrawSteps()
    {
        ConnectStage[] stages = m_View.OnlyMap ? [ConnectStage.Map] : [ConnectStage.Connect, ConnectStage.Mods, ConnectStage.Map];
        float width = (Size.X - (2 * Border) - (StepGap * (stages.Length - 1))) / stages.Length;
        int blocks = m_View.OnlyMap ? BlocksPerStep * 3 : BlocksPerStep;
        for (int i = 0; i < stages.Length; i++)
        {
            ConnectStage stage = stages[i];
            var bar = new Rect2(Border + (i * (width + StepGap)), Size.Y - 96, width, 14);
            bool isCurrent = stage == m_View.Stage;
            bool isDone = stage < m_View.Stage;
            bool failed = isCurrent && m_Problem is { Password: null };
            string name = isCurrent ? (failed ? FailedText(stage) : m_Problem is null ? m_View.StageText : NameOf(stage, done: false)) : NameOf(stage, isDone);
            string details = isCurrent ? (m_Problem is null ? m_View.StageDetails : "") : isDone && stage == ConnectStage.Mods ? m_View.ModsResult : "";
            Color color = failed ? HudTheme.Critical : HudTheme.Accent;
            HudTheme.DrawBlocks(this, bar, blocks, failed || isDone ? 1 : isCurrent && m_Problem is null ? m_View.Share ?? 0 : 0, color, gap: BlockGap);
            if (isCurrent && m_Problem is null && m_View.Share is null)
            {
                DrawSearching(bar, blocks, color);
            }

            Color text = failed ? HudTheme.Critical : isCurrent ? HudTheme.Text : HudTheme.Dim;
            Write(new Vector2(bar.Position.X, Size.Y - 50), name, 23, text, width);
            Write(new Vector2(bar.End.X - WidthOf(details, 23), Size.Y - 50), details, 23, text);
        }
    }

    /// <summary>A light that runs along the bar: something happens, but nobody knows how long it takes.</summary>
    private void DrawSearching(Rect2 bar, int blocks, Color color)
    {
        const int tail = 5;
        float width = (bar.Size.X - (BlockGap * (blocks - 1))) / blocks;
        int head = (int)(m_Time * 24) % (blocks + tail);
        for (int i = 0; i < tail; i++)
        {
            int block = head - i;
            if (block >= 0 && block < blocks)
            {
                DrawRect(new Rect2(bar.Position.X + (block * (width + BlockGap)), bar.Position.Y, width, bar.Size.Y), color with { A = 1 - (i / (float)tail) });
            }
        }
    }

    private static string NameOf(ConnectStage stage, bool done) => Loca.Text(stage switch
    {
        ConnectStage.Connect => done ? "connect.connected" : "connect.connecting",
        ConnectStage.Mods => "connect.mods",
        _ => "connect.map",
    });

    private static string FailedText(ConnectStage stage) => Loca.Text(stage switch
    {
        ConnectStage.Connect => "connect.failed",
        ConnectStage.Mods => "connect.failed_mods",
        _ => "connect.failed_map",
    });

    private void Write(Vector2 place, string text, int size, Color color, float width = -1) =>
        DrawString(HudTheme.Font, place, text, HorizontalAlignment.Left, width, size, color);

    private static float WidthOf(string text, int size) => HudTheme.Font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    private static void Paint(Button button, bool filled)
    {
        Color dark = new(0.04f, 0.05f, 0.06f, 0.75f);
        StyleBoxFlat normal = filled ? Box(HudTheme.Accent, HudTheme.Accent) : Box(dark, HudTheme.Text with { A = 0.7f });
        StyleBoxFlat bright = filled ? Box(HudTheme.Accent.Lightened(0.25f), HudTheme.Accent) : Box(dark.Lightened(0.15f), HudTheme.Text);
        StyleBoxFlat focus = Box(new Color(0, 0, 0, 0), Colors.White);
        focus.SetBorderWidthAll(3);
        button.AddThemeStyleboxOverride("disabled", Box(dark, HudTheme.Text with { A = 0.25f }));
        button.AddThemeColorOverride("font_disabled_color", HudTheme.Dim with { A = 0.6f });
        foreach ((string name, StyleBoxFlat style) in new[] { ("normal", normal), ("hover", bright), ("pressed", bright), ("focus", focus) })
        {
            button.AddThemeStyleboxOverride(name, style);
        }

        foreach (string name in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" })
        {
            button.AddThemeColorOverride(name, filled ? new Color(0.06f, 0.06f, 0.05f) : HudTheme.Text);
        }
    }

    private static StyleBoxFlat Box(Color color, Color border)
    {
        var style = new StyleBoxFlat { BgColor = color, BorderColor = border };
        style.SetBorderWidthAll(2);
        (style.ContentMarginLeft, style.ContentMarginRight, style.ContentMarginTop, style.ContentMarginBottom) = (30, 30, 11, 11);
        return style;
    }

    /// <param name="stops">Place from 0 to 1 and how dark it is there.</param>
    private static GradientTexture2D Shade(Vector2 from, Vector2 to, params (float Place, float Opacity)[] stops) => new()
    {
        Width = 64,
        Height = 256,
        FillFrom = from,
        FillTo = to,
        Gradient = new Gradient { Offsets = [.. stops.Select(stop => stop.Place)], Colors = [.. stops.Select(stop => new Color(0.02f, 0.03f, 0.035f, stop.Opacity))] },
    };

    /// <summary>The map from above on a dark plate.</summary>
    private sealed partial class PlanView : Control
    {
        private MapPlanView? m_View;
        private GameMap? m_Map;

        public GameMap? Map
        {
            get => m_Map;
            set
            {
                m_Map = value;
                m_View?.QueueFree();
                m_View = value is null ? null : new MapPlanView(value) { ShowsSites = ShowsSites };
                if (m_View is not null)
                {
                    AddChild(m_View);
                    m_View.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, margin: 20);
                }
            }
        }

        public bool ShowsSites
        {
            get;
            set
            {
                field = value;
                if (m_View is not null)
                {
                    m_View.ShowsSites = value;
                    m_View.QueueRedraw();
                }
            }
        }

        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

        public override void _Draw() => DrawStyleBox(HudTheme.Panel(HudTheme.Accent), new Rect2(Vector2.Zero, Size));
    }
}
