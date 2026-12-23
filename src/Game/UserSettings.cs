using System;
using System.Text.Json;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Personal settings and the last used host values. Passwords are deliberately not saved.</summary>
public sealed class UserSettings
{
    private const string Path = "user://settings.json";

    private static readonly JsonSerializerOptions m_JsonOptions = new() { WriteIndented = true };

    public string PlayerName { get; set; } = "";
    public string Language { get; set; } = "";
    public float MouseSensitivity { get; set; } = 1f;
    public bool FullScreen { get; set; }
    public string HostName { get; set; } = "";
    public int HostMaxPlayers { get; set; } = 16;

    public static UserSettings Load()
    {
        UserSettings settings = new();
        if (FileAccess.FileExists(Path))
        {
            try
            {
                settings = JsonSerializer.Deserialize<UserSettings>(FileAccess.GetFileAsString(Path)) ?? settings;
            }
            catch (JsonException exception)
            {
                GD.PushWarning($"Settings are damaged and will be reset: {exception.Message}");
            }
        }

        settings.PlayerName = TextRules.Clean(settings.PlayerName, TextRules.MaxPlayerNameLength);
        if (settings.PlayerName.Length == 0)
        {
            string user = TextRules.Clean(System.Environment.UserName, TextRules.MaxPlayerNameLength);
            settings.PlayerName = user.Length > 0 ? user : "Player";
        }

        settings.HostName = TextRules.Clean(settings.HostName, TextRules.MaxServerNameLength);
        if (settings.HostName.Length == 0)
        {
            settings.HostName = "SubnetZero";
        }

        if (string.IsNullOrEmpty(settings.Language))
        {
            settings.Language = OS.GetLocaleLanguage() == "de" ? "de" : "en";
        }

        settings.MouseSensitivity = Math.Clamp(settings.MouseSensitivity, 0.1f, 10f);
        settings.HostMaxPlayers = Math.Clamp(settings.HostMaxPlayers, 2, ushort.MaxValue);
        return settings;
    }

    public void Save()
    {
        using FileAccess? file = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"Settings could not be saved: {FileAccess.GetOpenError()}");
            return;
        }

        file.StoreString(JsonSerializer.Serialize(this, m_JsonOptions));
    }

    public void Apply()
    {
        Loca.SetLanguage(Language);
        if (DisplayServer.GetName() != "headless")
        {
            DisplayServer.WindowSetMode(FullScreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Maximized);
        }
    }
}
