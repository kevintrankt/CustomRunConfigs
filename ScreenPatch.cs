using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace CustomRunConfigs;

/// <summary>
/// Adds "Save Config" / "Load Config" buttons to the custom run screen.
/// Save captures character, ascension, seed, and modifiers under a name;
/// Load lists saved configs (with per-row delete) and applies one to the
/// screen so it can be previewed before embarking.
/// </summary>
[HarmonyPatch(typeof(NCustomRunScreen), "_Ready")]
internal static class ScreenPatch
{
    private static void Postfix(NCustomRunScreen __instance)
    {
        try
        {
            var seedInput = __instance.GetNode<LineEdit>("%SeedInput");
            var buttonRow = new HBoxContainer { Name = "CustomRunConfigsButtons" };
            buttonRow.AddThemeConstantOverride("separation", 12);

            Button saveButton = MakeButton("Save Config");
            Button loadButton = MakeButton("Load Config");
            buttonRow.AddChild(saveButton);
            buttonRow.AddChild(loadButton);
            seedInput.GetParent().AddChild(buttonRow);

            saveButton.Pressed += () => OnSavePressed(__instance);
            loadButton.Pressed += () => OnLoadPressed(__instance);
        }
        catch (Exception ex)
        {
            Log.Error($"[CustomRunConfigs] Failed to inject buttons: {ex}");
        }
    }

    private static Button MakeButton(string text)
    {
        var button = new Button { Text = text };
        button.AddThemeFontSizeOverride("font_size", 28);
        button.CustomMinimumSize = new Vector2(0, 44);
        return button;
    }

    /// <summary>True when this player is allowed to change lobby settings.</summary>
    private static bool CanEdit(NCustomRunScreen screen)
    {
        StartRunLobby? lobby = screen.Lobby;
        return lobby != null && lobby.NetService.Type != NetGameType.Client;
    }

    // ---------- capture / apply ----------

    /// <summary>
    /// Stable identity for a modifier tickbox. CharacterCards appears once per
    /// character with the same model id, so the character id is appended.
    /// </summary>
    private static string ModifierKey(ModifierModel modifier)
    {
        string key = modifier.Id.ToString();
        if (modifier is CharacterCards characterCards)
        {
            key += "|" + characterCards.CharacterModel;
        }
        return key;
    }

    private static RunConfig CaptureConfig(NCustomRunScreen screen, string name)
    {
        StartRunLobby lobby = screen.Lobby;
        return new RunConfig
        {
            Name = name,
            Character = lobby.LocalPlayer.character?.Id.ToString(),
            Ascension = lobby.Ascension,
            Seed = lobby.Seed,
            Modifiers = lobby.Modifiers.Select(ModifierKey).ToList(),
        };
    }

    private static void ApplyConfig(NCustomRunScreen screen, RunConfig config)
    {
        try
        {
            ApplyConfigCore(screen, config);
        }
        catch (Exception ex)
        {
            Log.Error($"[CustomRunConfigs] Failed to apply config '{config.Name}': {ex}");
        }
    }

    private static void ApplyConfigCore(NCustomRunScreen screen, RunConfig config)
    {
        if (!CanEdit(screen))
        {
            return;
        }
        StartRunLobby lobby = screen.Lobby;

        // Character: select its button so all normal selection side effects run.
        // Buttons are found by type rather than scene path, because other mods
        // (e.g. BaseLib's scrollable character list) re-parent the container.
        if (config.Character != null)
        {
            NCharacterSelectButton? target = DescendantsOfType<NCharacterSelectButton>(screen)
                .FirstOrDefault(b => b.Character.Id.ToString() == config.Character);
            if (target == null || target.IsLocked)
            {
                Log.Warn($"[CustomRunConfigs] Character {config.Character} unavailable; keeping current selection.");
            }
            else if (!target.IsSelected)
            {
                target.Select();
            }
        }

        // Ascension (clamped in case the config exceeds this lobby's max).
        int ascension = Math.Clamp(config.Ascension, 0, lobby.MaxAscension);
        if (ascension != lobby.Ascension)
        {
            lobby.SyncAscensionChange(ascension);
        }

        // Seed.
        var seedInput = screen.GetNode<LineEdit>("%SeedInput");
        seedInput.Text = config.Seed ?? "";
        lobby.SetSeed(string.IsNullOrEmpty(config.Seed) ? null : config.Seed);

        // Modifiers: set the tickboxes, then emit the list's changed signal so
        // the screen pushes the new set into the lobby through its normal path.
        var modifiersList = screen.GetNode<NCustomRunModifiersList>("%ModifiersList");
        var savedKeys = config.Modifiers.ToHashSet();
        foreach (NRunModifierTickbox tickbox in TickboxesOf(modifiersList))
        {
            if (tickbox.Modifier != null)
            {
                tickbox.IsTicked = savedKeys.Contains(ModifierKey(tickbox.Modifier));
            }
        }
        modifiersList.EmitSignal(NCustomRunModifiersList.SignalName.ModifiersChanged);

        Log.Info($"[CustomRunConfigs] Applied config '{config.Name}'.");
    }

    private static IEnumerable<NRunModifierTickbox> TickboxesOf(NCustomRunModifiersList modifiersList)
    {
        return DescendantsOfType<NRunModifierTickbox>(modifiersList);
    }

    /// <summary>Depth-first search of the subtree for nodes of a type, layout-agnostic.</summary>
    private static IEnumerable<T> DescendantsOfType<T>(Node root) where T : Node
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is T match)
            {
                yield return match;
            }
            else
            {
                foreach (T nested in DescendantsOfType<T>(child))
                {
                    yield return nested;
                }
            }
        }
    }

    // ---------- save dialog ----------

    private static void OnSavePressed(NCustomRunScreen screen)
    {
        if (!CanEdit(screen))
        {
            return;
        }
        StartRunLobby lobby = screen.Lobby;
        string defaultName = $"{lobby.LocalPlayer.character?.Id.Entry ?? "RUN"} A{lobby.Ascension}";

        ConfigOverlay overlay = ConfigOverlay.Open(screen, "Save Run Config");
        var nameInput = new LineEdit
        {
            Text = defaultName,
            PlaceholderText = "Config name",
            CustomMinimumSize = new Vector2(500, 52),
        };
        nameInput.AddThemeFontSizeOverride("font_size", 28);
        overlay.Content.AddChild(nameInput);

        void Save()
        {
            string name = nameInput.Text.Trim();
            if (name.Length == 0)
            {
                return;
            }
            ConfigStore.Save(CaptureConfig(screen, name));
            Log.Info($"[CustomRunConfigs] Saved config '{name}'.");
            overlay.Close();
        }

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 12);
        Button confirm = MakeButton("Save");
        Button cancel = MakeButton("Cancel");
        buttons.AddChild(confirm);
        buttons.AddChild(cancel);
        overlay.Content.AddChild(buttons);

        confirm.Pressed += Save;
        nameInput.TextSubmitted += _ => Save();
        cancel.Pressed += overlay.Close;
        nameInput.GrabFocus();
        nameInput.SelectAll();
    }

    // ---------- load dialog ----------

    private static void OnLoadPressed(NCustomRunScreen screen)
    {
        if (!CanEdit(screen))
        {
            return;
        }
        ConfigOverlay overlay = ConfigOverlay.Open(screen, "Load Run Config");

        List<RunConfig> configs = ConfigStore.LoadAll();
        if (configs.Count == 0)
        {
            var empty = new Label { Text = "No saved configs yet." };
            empty.AddThemeFontSizeOverride("font_size", 26);
            overlay.Content.AddChild(empty);
        }

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(760, Math.Min(560, 84 * Math.Max(configs.Count, 1))),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(rows);
        overlay.Content.AddChild(scroll);

        foreach (RunConfig config in configs.OrderBy(c => c.Name))
        {
            rows.AddChild(BuildConfigRow(screen, overlay, config));
        }

        Button close = MakeButton("Close");
        close.Pressed += overlay.Close;
        overlay.Content.AddChild(close);
    }

    private static Control BuildConfigRow(NCustomRunScreen screen, ConfigOverlay overlay, RunConfig config)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 12);

        string character = config.Character?.Split('.').LastOrDefault() ?? "?";
        string seed = string.IsNullOrEmpty(config.Seed) ? "random seed" : $"seed {config.Seed}";
        var label = new Label
        {
            Text = $"{config.Name}\n{character} · A{config.Ascension} · {config.Modifiers.Count} modifiers · {seed}",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
        };
        label.AddThemeFontSizeOverride("font_size", 24);
        row.AddChild(label);

        Button load = MakeButton("Load");
        load.Pressed += () =>
        {
            ApplyConfig(screen, config);
            overlay.Close();
        };
        row.AddChild(load);

        Button delete = MakeButton("Delete");
        delete.Pressed += () =>
        {
            ConfigStore.Delete(config.Name);
            row.QueueFree();
        };
        row.AddChild(delete);

        return row;
    }
}

/// <summary>
/// A modal overlay (dimmed backdrop + centered panel) built from plain Godot
/// controls, added on top of the custom run screen.
/// </summary>
internal class ConfigOverlay
{
    private readonly Control _root;

    public VBoxContainer Content { get; }

    private ConfigOverlay(Control root, VBoxContainer content)
    {
        _root = root;
        Content = content;
    }

    public static ConfigOverlay Open(Control host, string title)
    {
        var root = new Control { Name = "CustomRunConfigsOverlay" };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.6f),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(backdrop);

        var panel = new PanelContainer();
        root.AddChild(panel);

        var margin = new MarginContainer();
        foreach (string side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 24);
        }
        panel.AddChild(margin);

        var content = new VBoxContainer();
        content.AddThemeConstantOverride("separation", 16);
        margin.AddChild(content);

        var titleLabel = new Label { Text = title };
        titleLabel.AddThemeFontSizeOverride("font_size", 34);
        content.AddChild(titleLabel);

        host.AddChild(root);

        // Center the panel once its size is known.
        panel.Ready += () => panel.SetAnchorsAndOffsetsPreset(
            Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);

        return new ConfigOverlay(root, content);
    }

    public void Close()
    {
        _root.QueueFree();
    }
}
