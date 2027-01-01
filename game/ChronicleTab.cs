using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Crownless;

/// <summary>Everything that was reported since the game was started or loaded, the newest first.</summary>
public partial class ChronicleTab : PanelContainer
{
    private const float Height = 300;

    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(Ui.TabWidth + 60, Height) };
    private Label _text = null!;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        Ui.AddTitle(rows, L.T("Chronicle"));
        rows.AddChild(_scroll);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(content);
        _text = Ui.AddLabel(content);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        ShowEntries([]);
    }

    /// <param name="entries">The oldest first.</param>
    public void ShowEntries(IReadOnlyList<(string Date, string Text)> entries)
    {
        _text.Text = entries.Count == 0 ? L.T("Nothing has happened yet.")
            : string.Join("\n\n", entries.Reverse().Select(e => $"{e.Date}\n{e.Text}"));
    }
}
