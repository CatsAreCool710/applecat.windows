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

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using AppleCat.Core;

namespace AppleCat;

/// <summary>A window with fields and buttons, all named, sized and coloured the same way.</summary>
internal class Dialog : Window
{
    private readonly Border _whole = new() { Margin = new Thickness(12) };

    public Dialog(Window? owner, string title, bool canResize = false)
    {
        Title = title;
        ShowInTaskbar = false;
        if (owner is { IsLoaded: true })
        {
            Owner = owner;
        }

        WindowStartupLocation = Owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ResizeMode = canResize ? ResizeMode.CanResize : ResizeMode.NoResize;
        SizeToContent = canResize ? SizeToContent.Manual : SizeToContent.WidthAndHeight;
        MaxHeight = SystemParameters.WorkArea.Height;
        MaxWidth = SystemParameters.WorkArea.Width;
        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(ForegroundProperty, Theme.Text);
        Content = _whole;
        Theme.Size(_whole);
    }

    /// <summary>A size for normal text, larger with larger text, as far as the screen allows.</summary>
    protected void Size(double width, double height)
    {
        MaxWidth = SystemParameters.WorkArea.Width;
        Width = Math.Min(width * Theme.Scale, MaxWidth);
        Height = Math.Min(height * Theme.Scale, MaxHeight);
        MinWidth = Width * 0.8;
        MinHeight = Height * 0.5;
    }

    /// <summary>Puts the buttons at the bottom, then what the dialog is about in the rest.</summary>
    protected void Fill(UIElement body, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        foreach (var button in buttons)
        {
            row.Children.Add(button);
        }

        if (ResizeMode == ResizeMode.NoResize)
        {
            // With large text it can be taller than the screen, and the buttons have to stay in reach.
            body = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        KeyboardNavigation.SetTabIndex(row, 1);
        KeyboardNavigation.SetTabNavigation(row, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabIndex(body, 0);
        if (body is not ItemsControl)
        {
            // A list by itself keeps its own way: one stop, not one for each row.
            KeyboardNavigation.SetTabNavigation(body, KeyboardNavigationMode.Local);
        }

        _whole.Child = Stack(null, body, row);
    }

    /// <summary>
    /// Things under each other, the middle one taking what is left. Unlike with a DockPanel, their
    /// order for screen readers is the one on screen.
    /// </summary>
    internal static Grid Stack(UIElement? top, UIElement middle, UIElement bottom)
    {
        var grid = new Grid();
        foreach (var part in new[] { top, middle, bottom }.OfType<UIElement>())
        {
            Grid.SetRow(part, grid.RowDefinitions.Count);
            grid.RowDefinitions.Add(new RowDefinition { Height = part == middle ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            grid.Children.Add(part);
        }

        return grid;
    }

    protected static Button MakeButton(string title, Action click, bool isDefault = false, bool isCancel = false)
    {
        var button = new FieldButton
        {
            Content = title,
            IsDefault = isDefault,
            IsCancel = isCancel,
            MinWidth = 80,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(12, 4, 12, 4),
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>Says what is wrong and puts focus where to mend it.</summary>
    protected void Refuse(string text, Control where)
    {
        MessageBox.Show(this, text, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        where.Focus();
    }
}

/// <summary>Fields under each other, each with its label.</summary>
internal sealed class Form : StackPanel
{
    public Form()
    {
        Margin = new Thickness(8);
        MinWidth = 420;
    }

    /// <summary>A label with an access key, and what it is for. Both can be hidden together.</summary>
    public T Add<T>(string label, T control)
        where T : Control
    {
        var name = label.Replace("_", "", StringComparison.Ordinal);
        AutomationProperties.SetName(control, name);
        if (control is PasswordBox)
        {
            Fields.SetKeys(control, label);
        }

        var text = new FieldLabel { Content = label + ":", Target = control, Padding = new Thickness(0, 0, 0, 2) };
        var both = new StackPanel { Margin = new Thickness(0, 0, 0, 8), Children = { text, control } };
        control.Tag = both;
        Children.Add(both);
        return control;
    }

    public TextBox AddText(string label, string value, bool hasLines = false)
    {
        var box = new FieldText { Text = value };
        if (hasLines)
        {
            box.AcceptsReturn = true;
            box.MinLines = 3;
            box.MaxLines = 6;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        return Add(label, box);
    }

    /// <summary>For a password. Shows that one is saved without showing it.</summary>
    public PasswordBox AddPassword(string label, string? value) => Add(label, new PasswordBox { Password = value ?? "" });

    public ComboBox AddChoice(string label, IEnumerable<string> choices, int selected)
    {
        var box = new FieldChoice { ItemsSource = choices.ToList() };
        box.SelectedIndex = selected;
        return Add(label, box);
    }

    public CheckBox AddCheck(string label, bool value)
    {
        var box = new FieldCheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 0, 0, 6) };
        box.Tag = box;
        Children.Add(box);
        return box;
    }

    /// <summary>Shows or hides a field with its label.</summary>
    public static void Show(Control control, bool isShown) =>
        ((UIElement)control.Tag).Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;

}

/// <summary>Pages of fields, with their names in a list at the side. The selected one is shown.</summary>
internal sealed class Pages : DockPanel
{
    private readonly List<Form> _forms = [];
    private readonly List<string> _titles = [];
    private readonly RowList _names;
    private readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 8, 4) };
    private readonly ScrollViewer _page = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };

    public Pages(string name)
    {
        _names = new RowList(name) { Width = 170, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 0, 8, 0), Margin = new Thickness(0, 0, 8, 0) };
        SetDock(_names, Dock.Left);
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        SetDock(_title, Dock.Top);
        Children.Add(_names);
        Children.Add(_title);
        Children.Add(_page);
        _names.SelectionChanged += (_, _) => ShowPage();
        _names.Chosen += _ => _page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        PreviewKeyDown += OnKeys;
    }

    public void Add(string title, Form form)
    {
        _titles.Add(title);
        _forms.Add(form);
        _names.Items.Add(title);
        if (_forms.Count == 1)
        {
            _names.SelectedIndex = 0;
        }
    }

    public int Count => _forms.Count;

    public void Select(int page) => _names.SelectedIndex = page;

    /// <summary>Puts focus on the name of the page that is shown.</summary>
    public void FocusName() => _names.FocusRow();

    /// <summary>Brings up the page that a field is on, so that it can take focus.</summary>
    public void GoTo(Control field)
    {
        _names.SelectedIndex = Math.Max(0, _forms.FindIndex(f => f.IsAncestorOf(field)));
        UpdateLayout();
    }

    private void ShowPage()
    {
        if (_names.SelectedIndex is >= 0 and var at)
        {
            _title.Text = _titles[at];
            _page.Content = _forms[at];
            _page.ScrollToTop();
        }
    }

    /// <summary>Ctrl+Tab and Ctrl+Page Down go to the next page from anywhere, as they do with tabs.</summary>
    private void OnKeys(object sender, KeyEventArgs e)
    {
        var step = (Keyboard.Modifiers, e.Key) switch
        {
            (ModifierKeys.Control, Key.Tab or Key.PageDown) => 1,
            (ModifierKeys.Control | ModifierKeys.Shift, Key.Tab) or (ModifierKeys.Control, Key.PageUp) => -1,
            _ => 0,
        };
        if (step != 0)
        {
            e.Handled = true;
            _names.SelectedIndex = (_names.SelectedIndex + step + _forms.Count) % _forms.Count;
            _names.FocusRow();
        }
    }
}

/// <summary>Asks for one or two short texts.</summary>
internal sealed class AskWindow : Dialog
{
    private readonly TextBox _first;
    private readonly TextBox? _second;

    internal AskWindow(Window owner, string title, string label, string value, string? secondLabel, Func<string, string?>? whyNot = null)
        : base(owner, title)
    {
        var form = new Form();
        _first = form.AddText(label, value);
        _second = secondLabel is null ? null : form.AddText(secondLabel, "");
        Fill(form, MakeButton("OK", Accept, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));

        // It stays open on a mistake, so that only that has to be typed again.
        void Accept()
        {
            if (whyNot?.Invoke(_first.Text.Trim()) is { } problem)
            {
                MessageBox.Show(this, problem + ".", title, MessageBoxButton.OK, MessageBoxImage.Warning);
                _first.Focus();
                _first.SelectAll();
                return;
            }

            DialogResult = true;
        }

        Loaded += (_, _) =>
        {
            _first.Focus();
            _first.SelectAll();
        };
    }

    /// <summary>What was typed, or null when it was cancelled.</summary>
    public static string? For(Window owner, string title, string label, string value = "", Func<string, string?>? whyNot = null) => For(owner, title, label, value, null, whyNot)?.First;

    public static (string First, string Second)? For(Window owner, string title, string label, string value, string? secondLabel, Func<string, string?>? whyNot = null)
    {
        var window = new AskWindow(owner, title, label, value, secondLabel, whyNot);
        return window.ShowDialog() == true ? (window._first.Text, window._second?.Text.Trim() ?? "") : null;
    }
}

/// <summary>How a conversation is encrypted: with a FiSH key, and in private chats Off-the-Record.</summary>
internal sealed class EncryptionWindow : Dialog
{
    private readonly PasswordBox _key;
    private string? _command;

    internal EncryptionWindow(Window owner, Conversation conversation)
        : base(owner, $"Encryption of {conversation.Name}")
    {
        var form = new Form();
        Control? first = null;
        if (conversation.Kind == ConversationKind.Chat && Otr.IsAvailable)
        {
            first = AddOtr(form, conversation);
        }

        var hasKey = conversation.Network.Fish.Has(conversation.Name);
        _key = form.AddPassword(hasKey ? "New _FiSH key" : "_FiSH key", null);
        var buttons = new List<Button>
        {
            MakeButton(hasKey ? "Change _key" : "Encrypt with _key", () =>
            {
                if (_key.Password.Length == 0)
                {
                    Refuse("Type the key first.", _key);
                    return;
                }

                Do($"/setkey {conversation.Name} {_key.Password}");
            }),
        };
        if (hasKey)
        {
            buttons.Add(MakeButton("Forget ke_y", () => Do("/delkey " + conversation.Name)));
        }

        Fill(form, [.. buttons, MakeButton("Close", () => { }, isCancel: true)]);
        Loaded += (_, _) => (first ?? _key).Focus();
    }

    /// <summary>The command that does what was chosen, or null when it was only looked at.</summary>
    public static string? For(Window owner, Conversation conversation)
    {
        var window = new EncryptionWindow(owner, conversation);
        window.ShowDialog();
        return window._command;
    }

    private TextBox AddOtr(Form form, Conversation conversation)
    {
        var otr = conversation.Network.Otr;
        var nick = conversation.Name;
        var state = otr.StateOf(nick);
        var question = otr.QuestionOf(nick);
        var info = Commands.OtrInfo(conversation.Network, nick).Replace(". ", ".\n", StringComparison.Ordinal)
            + (question is null ? "" : question.Length > 0 ? $"\n{nick} asks: {question}" : $"\n{nick} asks for a secret that you both know");
        var text = form.AddText("_Off-the-Record", info, hasLines: true);
        text.IsReadOnly = true;
        text.TextWrapping = TextWrapping.Wrap;
        text.MaxWidth = 560;

        var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 12), MaxWidth = 560, HorizontalAlignment = HorizontalAlignment.Left };
        void Add(string title, Action click)
        {
            var button = MakeButton(title, click);
            button.Margin = new Thickness(0, 0, 8, 8);
            row.Children.Add(button);
        }

        if (state is OtrState.Off or OtrState.Ended)
        {
            Add("_Start Off-the-Record", () => Do("/otr init"));
        }

        if (state != OtrState.Off)
        {
            Add("_End Off-the-Record", () => Do("/otr finish"));
        }

        if (state == OtrState.On)
        {
            if (question is not null)
            {
                Add("_Answer…", () =>
                {
                    if (AskWindow.For(this, "Answer " + nick, question.Length > 0 ? "_Answer to: " + question.Replace("_", "__", StringComparison.Ordinal) : "_Secret that you both know") is { Length: > 0 } answer)
                    {
                        Do("/otr auth " + answer);
                    }
                });
            }

            Add("_Verify with a question…", () =>
            {
                if (AskWindow.For(this, "Verify " + nick, "_Question that only the two of you can answer", "", "_Answer") is { First: { Length: > 0 } asked, Second: { Length: > 0 } answer })
                {
                    Do($"/otr authq {asked.Replace("?", "", StringComparison.Ordinal).Trim()}? {answer}");
                }
            });
            var isVerified = otr.KeyOf(nick) is { IsVerified: true };
            Add(isVerified ? "Re_move verification" : "_Mark key as verified", () => Do(isVerified ? "/otr distrust" : "/otr trust"));
        }

        form.Children.Add(row);
        return text;
    }

    private void Do(string command)
    {
        _command = command;
        DialogResult = true;
    }
}

/// <summary>Asks for one of a few things.</summary>
internal sealed class PickWindow : Dialog
{
    private readonly RowList _list;

    private PickWindow(Window owner, string title, string label, IReadOnlyList<string> choices)
        : base(owner, title)
    {
        var form = new Form();
        _list = form.Add(label, new RowList(title) { MaxHeight = 320, ItemsSource = choices });
        _list.SelectedIndex = 0;
        _list.Chosen += _ => DialogResult = true;
        Fill(form, MakeButton("OK", () => DialogResult = true, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => _list.FocusRow();
    }

    /// <summary>Which one was picked, or null when it was cancelled.</summary>
    public static int? For(Window owner, string title, string label, IReadOnlyList<string> choices)
    {
        var window = new PickWindow(owner, title, label, choices);
        return window.ShowDialog() == true && window._list.SelectedIndex >= 0 ? window._list.SelectedIndex : null;
    }
}

/// <summary>Text to read by word and line, select and copy.</summary>
internal sealed class TextWindow : Dialog
{
    public TextWindow(Window owner, string title, string text, bool startsAtEnd = false)
        : base(owner, title, canResize: true)
    {
        Size(760, 560);
        ShowInTaskbar = true;
        var box = new FieldText
        {
            Text = text,
            IsReadOnly = true,
            IsReadOnlyCaretVisible = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        AutomationProperties.SetName(box, title);
        Fill(box, MakeButton("Close", Close, isCancel: true));
        Loaded += (_, _) =>
        {
            box.CaretIndex = startsAtEnd ? box.Text.LastIndexOf('\n') + 1 : 0;
            box.Focus();
            if (startsAtEnd)
            {
                box.ScrollToEnd();
            }
        };
    }
}

/// <summary>Finds a conversation by part of its name.</summary>
internal sealed class GoToWindow : Dialog
{
    private readonly RowList _found = new("Conversations") { Height = 260 };

    public GoToWindow(Window owner, ChatApp app)
        : base(owner, "Go to conversation")
    {
        var form = new Form();
        var text = form.AddText("_Name", "");
        form.Add("_Conversations", _found);
        void Search()
        {
            var found = app.Search(text.Text);
            _found.ItemsSource = found.Select(c => new Place(c)).ToList();
            _found.SelectedIndex = found.Count > 0 ? 0 : -1;
        }

        text.TextChanged += (_, _) =>
        {
            Search();
            app.Announcer.Answer(_found.SelectedItem is Place first ? $"{first}, 1 of {_found.Items.Count}" : "None");
        };
        text.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Down && _found.Items.Count > 0)
            {
                e.Handled = true;
                _found.FocusRow(_found.Items[Math.Min(1, _found.Items.Count - 1)]);
            }
        };
        _found.Chosen += _ => Choose();
        Fill(form, MakeButton("Go", Choose, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) =>
        {
            Search();
            text.Focus();
        };
    }

    public Conversation? Chosen { get; private set; }

    private void Choose()
    {
        if (_found.SelectedItem is Place place)
        {
            Chosen = place.Conversation;
            DialogResult = true;
        }
    }

    private sealed record Place(Conversation Conversation)
    {
        public override string ToString() => !Conversation.IsTalk || Conversation.Network.App.Networks.Count(n => n.IsShown) == 1
            ? Conversation.Spoken : $"{Conversation.Spoken}, {Conversation.Network.Title}";
    }
}

/// <summary>Searches the history on this computer.</summary>
internal sealed class SearchWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly Conversation _conversation;
    private readonly TextBox _text;
    private readonly TextBox _sender;
    private readonly ComboBox _where;
    private readonly RowList _found = new("Messages found") { MinHeight = 200 };
    private readonly TextBlock _count = new() { Margin = new Thickness(0, 6, 0, 0) };

    public SearchWindow(Window owner, ChatApp app, Conversation conversation, string text)
        : base(owner, "Search history", canResize: true)
    {
        Size(760, 620);
        _app = app;
        _conversation = conversation;
        var form = new Form();
        _text = form.AddText("Search _for", text);
        _sender = form.AddText("_Nick (blank for all)", "");
        var name = conversation.IsTalk ? conversation.Name : null;
        _where = form.AddChoice("_In", name is null ? [conversation.Network.Title, "Everywhere"] : [name, conversation.Network.Title, "Everywhere"], 0);
        _found.Chosen += Open;
        Fill(Stack(form, _found, _count), MakeButton("Search", Search, isDefault: true), MakeButton("Close", Close, isCancel: true));
        Loaded += (_, _) =>
        {
            _text.Focus();
            _text.SelectAll();
            if (text.Length > 0)
            {
                Search();
            }
        };
    }

    /// <summary>The message to go to.</summary>
    public event Action<FoundLine>? Opened;

    private async void Search()
    {
        var hasName = _conversation.IsTalk;
        var scope = _where.SelectedIndex + (hasName ? 0 : 1);
        var found = await _app.History.SearchAsync(
            _text.Text,
            scope < 2 ? _conversation.Network.Config.Id : null,
            scope == 0 ? _conversation.Network.HistoryKey(_conversation.Name) : null,
            _sender.Text.Trim() is { Length: > 0 } sender ? sender : null);
        _found.ItemsSource = found.Select(f => new Hit(f, scope > 0)).ToList();
        _count.Text = found.Length switch
        {
            0 => "Nothing found",
            >= 500 => "The newest 500 messages found",
            _ => Wording.Count(found.Length, "message found", "messages found"),
        };
        _app.Announcer.Answer(_count.Text);
        if (found.Length > 0)
        {
            _found.FocusRow(_found.Items[0]);
        }
    }

    private void Open(object item) => Opened?.Invoke(((Hit)item).Found);

    private sealed record Hit(FoundLine Found, bool HasPlace)
    {
        public override string ToString()
        {
            var line = Found.Line;
            var text = Irc.Text.FormattedText.Strip(line.Text);
            return $"{(HasPlace ? Found.Conversation + ", " : "")}{line.Sender}{(line.Kind == LineKind.Action ? " " : ": ")}{text}, {Wording.Moment(line.Time)}";
        }
    }
}

/// <summary>The channels of a network, to look through and join.</summary>
internal sealed class ChannelListWindow : Dialog
{
    private readonly ChatApp _app;
    private readonly ChatNetwork _network;
    private readonly TextBox _filter;
    private readonly ComboBox _order;
    private readonly RowList _channels = new("Channels") { MinHeight = 200 };
    private readonly TextBlock _count = new() { Margin = new Thickness(0, 6, 0, 0), Text = "Loading channels" };
    private bool _isWaiting = true;

    public ChannelListWindow(Window owner, ChatApp app, ChatNetwork network, string text = "")
        : base(owner, $"Channels on {network.Title}", canResize: true)
    {
        Size(760, 620);
        _app = app;
        _network = network;
        var form = new Form();
        _filter = form.AddText("_Find", text);
        _order = form.AddChoice("_Sort by", ["Users", "Name"], 0);
        _filter.TextChanged += (_, _) =>
        {
            if (!_isWaiting)
            {
                Filter();
                app.Announcer.Answer(_count.Text);
            }
        };
        _order.SelectionChanged += (_, _) => Filter();
        _channels.Chosen += _ => Join();
        Fill(Stack(form, _channels, _count), MakeButton("_Join", Join), MakeButton("_Refresh", Ask), MakeButton("Close", Close, isCancel: true));
        app.ChannelsListed += OnListed;
        Closed += (_, _) => app.ChannelsListed -= OnListed;
        Loaded += (_, _) =>
        {
            _filter.Focus();
            Ask();
        };
    }

    private async void Ask()
    {
        _isWaiting = true;
        Say("Loading channels");
        if (!await _network.ListChannelsAsync())
        {
            _isWaiting = false;
            Say("Not connected");
        }
    }

    private void Say(string text)
    {
        _count.Text = text;
        _app.Announcer.Answer(text);
    }

    private void OnListed(ChatNetwork network)
    {
        if (network == _network && _isWaiting)
        {
            _isWaiting = false;
            Filter();
            _app.Announcer.Answer(_count.Text);
        }
    }

    private void Filter()
    {
        if (_isWaiting)
        {
            return;
        }

        var wanted = _filter.Text.Trim();
        var found = _network.Channels
            .Select(c => new Listed(c.Channel, c.Users, Irc.Text.FormattedText.Strip(c.Topic)))
            .Where(c => c.Name.Contains(wanted, StringComparison.CurrentCultureIgnoreCase) || c.Topic.Contains(wanted, StringComparison.CurrentCultureIgnoreCase));
        found = _order.SelectedIndex == 0
            ? found.OrderByDescending(c => c.People).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            : found.OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase);
        var all = found.ToList();
        _channels.ItemsSource = all;
        _count.Text = Wording.Count(all.Count, "channel", "channels");
    }

    private void Join()
    {
        if (_channels.SelectedItem is Listed channel)
        {
            _ = _app.JoinAsync(_network, channel.Name);
            Close();
        }
        else
        {
            _app.Announcer.Answer("No channel selected");
        }
    }

    private sealed record Listed(string Name, int People, string Topic)
    {
        public override string ToString() => $"{Name}, {Wording.Count(People, "user", "users")}{(Topic.Length > 0 ? ": " + Topic : "")}";
    }
}

/// <summary>Every line to and from the servers, for finding out what goes wrong.</summary>
internal sealed class RawWindow : Dialog
{
    private const int Most = 5000;
    private readonly System.Collections.ObjectModel.ObservableCollection<RawText> _lines = [];

    public RawWindow(Window owner, ChatApp app)
        : base(owner, "Raw log", canResize: true)
    {
        Size(860, 560);
        ShowInTaskbar = true;
        var list = new RowList("Raw log") { ItemsSource = _lines };
        Fill(list,
            MakeButton("_Copy all", () => Clipboards.Copy(app, string.Join(Environment.NewLine, _lines), "Copied")),
            MakeButton("C_lear", _lines.Clear),
            MakeButton("Close", Close, isCancel: true));
        void Add(ChatNetwork network, Irc.Net.RawLineEvent line)
        {
            _lines.Add(new RawText($"{network.Title} {(line.IsFromServer ? "in" : "out")}: {line.Line}"));
            if (_lines.Count > Most && list.SelectedIndex != 0)
            {
                _lines.RemoveAt(0);
            }

            if (!list.IsKeyboardFocusWithin)
            {
                list.ScrollIntoView(_lines[^1]);
            }
        }

        app.RawLine += Add;
        app.ShowRawLines(true);
        Closed += (_, _) =>
        {
            app.RawLine -= Add;
            app.ShowRawLines(false);
        };
        Loaded += (_, _) => list.FocusRow();
    }

    /// <summary>Not a plain string: two lines that say the same are still two rows.</summary>
    private sealed class RawText(string text)
    {
        public override string ToString() => text;
    }
}

/// <summary>Puts text on the clipboard, which another program can be holding on to.</summary>
internal static class Clipboards
{
    public static void Copy(ChatApp app, string text, string answer)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true);
            app.Announcer.Answer(answer);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            app.Announcer.Answer("The clipboard is in use. Try again");
        }
    }
}
