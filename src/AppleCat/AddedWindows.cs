// AppleCat, an accessible IRC client for Windows
// Copyright (C) 2026 Jeremiah Ticket
//
// This program is free software: you can redistribute it and/or modify it under
// the terms of the GNU General Public License as published by the Free Software
// Foundation, either version 3 of the License, or (at your option) any later
// version.
//
// This program is distributed in the hope that it will be useful, but WITHOUT ANY
// WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along with
// this program. If not, see <https://www.gnu.org/licenses/>.
//
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>A list as the core, a script or a plugin describes it.</summary>
internal sealed class ListWindow : Dialog
{
    private readonly RowList _list;
    private readonly TextBox? _filter;
    private readonly TextBox _about;
    private readonly Form _top = new();
    private readonly TextBlock _state = new() { Margin = new Thickness(8, 4, 8, 0) };
    private readonly List<(ListCommand Command, Button Button)> _buttons;

    public ListWindow(Window? owner, ListContent content, Action<string>? say = null)
        : base(owner, content.Title, canResize: true)
    {
        Content = content;
        OnItsOwn(owner);
        _list = new RowList(content.Title) { SelectionMode = content.TakesSeveral ? SelectionMode.Extended : SelectionMode.Single, Margin = new Thickness(8, 0, 8, 0) };
        _buttons = [.. content.Buttons.Select(b => (b, MakeButton(b.Title, () => Use(b))))];
        _about = _top.AddNote(content.About);
        _about.MaxWidth = double.PositiveInfinity;
        _filter = content.HasFilter ? _top.AddText("_Find", "") : null;
        var body = WithList(_top, _list, _state);
        Fill(body, [.. _buttons.Select(b => b.Button), MakeButton("Close", Close, isCancel: true)]);
        Size(680, 460);
        if (_filter is not null)
        {
            _filter.TextChanged += (_, _) => Refresh();
            WhenTypingPauses(_filter, () => say?.Invoke(_state.Text));
        }

        _list.SelectionChanged += (_, _) => ShowSelected();
        _list.Chosen += _ =>
        {
            if (_buttons.Find(b => b.Command.NeedsRow) is { Command: { } first })
            {
                Use(first);
            }
        };
        _list.ContextMenu = ChatWindow.MakeContextMenu(_list, FillMenu);
        content.Changed += Refresh;
        content.Closing += Close;
        Closed += (_, _) =>
        {
            content.Changed -= Refresh;
            content.Closing -= Close;
            content.WasClosed();
        };
        Refresh();
        Loaded += (_, _) => _list.FocusRow();
    }

    public new ListContent Content { get; }

    private IReadOnlyList<ListEntry> Chosen => _list.SelectedRows<ListEntry>();

    private void Use(ListCommand command) => Content.Use(command, Chosen);

    private void Refresh()
    {
        if (_about.Text != Content.About)
        {
            _about.Text = Content.About;
        }

        _about.Visibility = Content.About.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _top.Visibility = _filter is null ? _about.Visibility : Visibility.Visible;
        var rows = Content.Matching(_filter?.Text ?? "");
        _list.Refill(rows, r => r.Key);

        // An empty list has no row to read, so its name says why.
        var state = Content.Rows.Count == 0 ? Content.Empty : rows.Count == 0 ? "Nothing found" : "";
        AutomationProperties.SetName(_list, state.Length > 0 ? $"{Title}: {state}" : Title);
        _state.Text = state.Length > 0 ? state : rows.Count == Content.Rows.Count ? $"{rows.Count}" : $"{rows.Count} of {Content.Rows.Count}";
        ShowSelected();
    }

    private static bool CanUse(ListCommand command, IReadOnlyList<ListEntry> rows) => !command.NeedsRow || rows.Any(r => ListContent.CanUse(command, r));

    private void ShowSelected()
    {
        var isLost = false;
        foreach (var (command, button) in _buttons)
        {
            var can = CanUse(command, Chosen);
            isLost |= button.IsKeyboardFocused && !can;
            button.IsEnabled = can;
        }

        if (isLost)
        {
            // Focus would be nowhere once the button is off.
            _list.FocusRow();
        }
    }

    private void FillMenu(ContextMenu menu)
    {
        foreach (var (command, _) in _buttons.Where(b => b.Command.NeedsRow && CanUse(b.Command, Chosen)))
        {
            menu.Items.Add(ChatWindow.Item(command.Title, () => Use(command)));
        }
    }
}

/// <summary>What the number keys can do with a message, in words.</summary>
internal static class MessageActions
{
    public static IReadOnlyList<string> Names { get; } =
    [
        "Nothing", "Read it", "Copy it", "Copy it in the other format", "Copy its link", "Open its link", "Go to it in the message list", "View it in a window", "Reply to it", "Show its picture",
    ];

    private static readonly string[] Presses = ["Once", "Twice", "Three times"];

    /// <summary>"Once: read it. Twice: copy it. Three times: copy its link".</summary>
    public static string About(Preferences p, bool isOther) => string.Join(". ", Presses
        .Select((name, i) => (name, Action: p.ActionFor(isOther, i + 1))).Where(a => a.Action != MessageAction.Nothing)
        .Select(a => $"{a.name}: {char.ToLowerInvariant(Names[(int)a.Action][0])}{Names[(int)a.Action][1..]}"));
}

/// <summary>A picture, with what is in it as a text to read.</summary>
internal sealed class PictureWindow : Dialog
{
    internal PictureWindow(Window? owner, ChatApp app, ShownPicture picture, BitmapSource shown)
        : base(owner, picture.Title, canResize: true)
    {
        OnItsOwn(owner);
        var image = new Image { Source = shown, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        AutomationProperties.SetName(image, picture.Text.Length > 0 ? picture.Text : "Picture");
        var place = new ScrollViewer { Content = image, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, IsTabStop = false };
        AutomationProperties.SetName(place, "Picture");
        var form = new Form();
        var about = form.AddNote(picture.Text.Length > 0 ? picture.Text : "Nothing says what is in this picture.");
        AutomationProperties.SetName(about, "Description");
        var full = form.AddCheck("_Full size", false);
        void Resize()
        {
            var isFull = full.IsChecked == true;
            if (!isFull && place.IsKeyboardFocusWithin)
            {
                full.Focus();
            }

            place.Focusable = place.IsTabStop = isFull;
            image.Stretch = isFull ? Stretch.None : Stretch.Uniform;
            place.HorizontalScrollBarVisibility = place.VerticalScrollBarVisibility = isFull ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        }

        if (MovingPictures.Let(image, picture.Image, shown, s => image.Source = s, hasSwitch: true) is { } moving)
        {
            var play = form.AddCheck("_Play", Theme.Preferences.Animations == Motion.Always);
            play.Checked += (_, _) => moving.IsSwitchedOn = true;
            play.Unchecked += (_, _) => moving.IsSwitchedOn = false;
            moving.IsSwitchedOn = play.IsChecked == true;
        }

        full.Checked += (_, _) => Resize();
        full.Unchecked += (_, _) => Resize();
        List<Button> buttons =
        [
            MakeButton("_Copy picture", () =>
            {
                try
                {
                    Clipboard.SetImage(shown);
                    app.OwnSound(SoundEvent.Copied);
                    app.Announcer.Answer("Copied");
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    app.Announcer.Answer("The clipboard is in use. Try again");
                }
            }),
            MakeButton("_Save picture…", () => Save(picture)),
        ];
        if (picture.Link is { } link)
        {
            buttons.Add(MakeButton("Open _link", () => Outside.Browse(app, link)));
        }

        var body = new DockPanel();
        DockPanel.SetDock(form, Dock.Bottom);
        body.Children.Add(form);
        body.Children.Add(place);
        Fill(body, [.. buttons, MakeButton("Close", Close, isCancel: true)]);
        Size(760, 600);
        Loaded += (_, _) => about.Focus();
    }

    /// <summary>The window, or null when Windows can't read the picture.</summary>
    public static async Task<PictureWindow?> ForAsync(Window? owner, ChatApp app, ShownPicture picture) =>
        await Pictures.DecodeAsync(picture.Image, 2560) is BitmapSource shown && owner?.IsLoaded != false ? new(owner, app, picture, shown) : null;

    private void Save(ShownPicture picture)
    {
        var ending = Pictures.EndingOf(picture.Image);
        var name = string.Concat(Wording.Shorten(picture.Title, 80).Split(Path.GetInvalidFileNameChars())).Trim(' ', '.', '…');
        var picker = new Microsoft.Win32.SaveFileDialog { Title = "Save picture", Filter = $"Picture|*{ending}|All files|*.*", FileName = (name.Length > 0 ? name : "Picture") + ending };
        if (picker.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllBytes(picker.FileName, picture.Image.ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Refuse("The picture couldn't be saved: " + e.Message, this);
        }
    }
}

/// <summary>Asks what a script or plugin wants to know.</summary>
internal sealed class QuestionWindow : Dialog
{
    private readonly string[] _answers;

    public QuestionWindow(Window? owner, ChatApp app, Question question)
        : base(owner, question.Title)
    {
        _answers = [.. question.Fields.Select(f => f.Usual)];
        var form = new Form();
        var note = question.Text.Length > 0 || question.Fields.Count == 0 ? form.AddNote(question.Text.Length > 0 ? question.Text : question.Title) : null;
        List<Action> apply = [];
        List<(TextBox Field, Func<string, string?> WhyNot)> checks = [];
        HashSet<char> letters = [];
        for (var i = 0; i < question.Fields.Count; i++)
        {
            var (at, field) = (i, question.Fields[i]);
            SettingsWindow.AddSetting(form, app, field, letters, field.Usual, t => Question.WhyNot(field, t), v => _answers[at] = v, apply, checks);
        }

        // One that only wants a yes may open while the user is typing, so Enter doesn't say it.
        Fill(form, MakeButton(question.Yes, () =>
        {
            foreach (var (field, whyNot) in checks)
            {
                if (whyNot(field.Text.Trim()) is { } problem)
                {
                    Refuse(problem + ".", field);
                    return;
                }
            }

            apply.ForEach(a => a());
            DialogResult = true;
        }, isDefault: question.Fields.Count > 0), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) =>
        {
            if (question.Fields.Count == 0)
            {
                note!.Focus();
            }
            else
            {
                (form.Children[note is null ? 0 : 1] as FrameworkElement)?.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.First));
                if (System.Windows.Input.Keyboard.FocusedElement is not Control { IsLoaded: true } focused || GetWindow(focused) != this)
                {
                    form.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.First));
                }
            }
        };
    }

    /// <summary>What was filled in, or null when it was canceled.</summary>
    public IReadOnlyList<string>? Ask() => ShowDialog() == true ? _answers : null;
}

/// <summary>A page with headings from a script or plugin.</summary>
internal sealed class PageWindow : Dialog
{
    public PageWindow(Window? owner, ChatApp app, string title, string markdown)
        : base(owner, title, canResize: true)
    {
        Size(720, 520);
        OnItsOwn(owner);
        var close = MakeButton("Close", Close, isCancel: true);
        Fill(PageView.For(this, title, HelpPage.OfMarkdown(markdown), l => Outside.Browse(app, l), close), close);
    }
}
