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

using System.Collections.Immutable;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Text;

namespace AppleCat;

/// <summary>An answer waits for the next one or a key that the window uses.</summary>
internal sealed class AnswerLine : TextBlock
{
    private int _number;

    public AnswerLine(Window window, Action? cleared = null)
    {
        // An action can handle the preview or the ordinary event. A key that answers again,
        // even with the same words, must leave its own answer in view.
        var beforeKey = 0;
        var beforeText = 0;
        window.PreviewKeyDown += (_, e) => After(e, beforeKey = _number);
        window.AddHandler(KeyDownEvent, new KeyEventHandler((_, e) => After(e, beforeKey)), true);
        window.PreviewTextInput += (_, e) => After(e, beforeText = _number);
        window.AddHandler(TextInputEvent, new TextCompositionEventHandler((_, e) => After(e, beforeText)), true);

        void After(RoutedEventArgs e, int before)
        {
            if (Text.Length > 0 && _number == before)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (e.Handled && _number == before && Text.Length > 0)
                    {
                        Text = "";
                        ToolTip = null;
                        Visibility = Visibility.Collapsed;
                        cleared?.Invoke();
                    }
                });
            }
        }
    }

    public void Tell(string text)
    {
        _number++;
        Text = text;
        Visibility = Visibility.Visible;
    }
}

/// <summary>A window with fields and buttons, all named, sized and coloured the same way.</summary>
internal class Dialog : Window
{
    private readonly Border _whole = new() { Margin = new Thickness(12) };
    private readonly Size _room;
    private readonly AnswerLine _answer;

    internal Func<string, bool> AgreesToRemove { get; set; }

    protected virtual string RemoveButton => "_Remove";

    internal void AnswerHere(string text) => _answer.Tell(text);

    internal void Hint(Announcer announcer, string message)
    {
        AnswerHere(message);
        announcer.Hint(message);
    }

    internal static Size Limits(Size first, Size current, bool resizable, bool loaded) => !loaded ? first
        : resizable ? new Size(double.PositiveInfinity, double.PositiveInfinity) : current;

    public Dialog(Window? owner, string title, bool canResize = false)
    {
        Title = title;
        AgreesToRemove = question => ChoiceWindow.Agrees(this, question, Title, RemoveButton);

        _answer = new AnswerLine(this) { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 4, 8, 0) };

        // Of a window that says it is a dialog, screen readers read every label at once when it opens.
        // This way they read its title and what has focus.
        AutomationProperties.SetIsDialog(this, false);
        UseLayoutRounding = true;
        ShowInTaskbar = false;
        if (owner is { IsLoaded: true })
        {
            Owner = owner;
        }

        WindowStartupLocation = Owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        ResizeMode = canResize ? ResizeMode.CanResize : ResizeMode.NoResize;
        SizeToContent = canResize ? SizeToContent.Manual : SizeToContent.WidthAndHeight;
        _room = Placement.RoomAt(Owner);
        void FitScreen()
        {
            var room = Limits(_room, Placement.RoomAt(this), canResize, IsLoaded);
            (MaxWidth, MaxHeight) = (room.Width, room.Height);
        }

        FitScreen();
        Loaded += (_, _) => FitScreen();
        if (!canResize)
        {
            LocationChanged += (_, _) => FitScreen();
            DpiChanged += (_, _) => FitScreen();
        }

        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(ForegroundProperty, Theme.Text);
        Content = _whole;
        _whole.KeyDown += (_, e) =>
        {
            if (IsControlTab(e))
            {
                e.Handled = true;
                PagesIn(_whole)?.GoByKey(e);
            }
        };
        Resize();
        WindowFrame.Follow(this);
        Loaded += (_, _) => Theme.Changed += Resize;
        Closing += (_, e) =>
        {
            if (!e.Cancel)
            {
                _keep?.Invoke();
            }
        };
        Closed += (_, _) => Theme.Changed -= Resize;
    }

    /// <summary>
    /// Ctrl+Tab, which is for tabs and conversations. What doesn't take it leaves it to WPF, which
    /// goes through everything in the window with it, also through each row of a list.
    /// </summary>
    internal static bool IsControlTab(KeyEventArgs e) =>
        e.Key == Key.Tab && e.KeyboardDevice.Modifiers is ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift);

    private static Pages? PagesIn(DependencyObject parent) =>
        parent as Pages ?? LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().Select(PagesIn).FirstOrDefault(p => p is not null);

    /// <summary>The zoom can change while it is open.</summary>
    private void Resize() => Theme.Size(_whole);

    /// <summary>A window with a taskbar button can go behind the chat or stay up when it is minimized.</summary>
    protected void OnItsOwn(Window? from)
    {
        ShowInTaskbar = true;
        // Let Windows center it on the window it came from, including on a screen with a different scale.
        Loaded += (_, _) => Owner = null;
        while (from is not null and not ChatWindow)
        {
            from = from.Owner;
        }

        if (from is ChatWindow chat)
        {
            chat.RememberWindow(this);
        }
    }

    /// <summary>Goes to a window that is open, which may be minimized.</summary>
    public static void BringUp(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    /// <summary>A size for normal text, larger with larger text, as far as the screen allows.</summary>
    protected void Size(double width, double height)
    {
        var (wider, higher) = (Theme.Scale * WindowFont.Wider, Theme.Scale);
        double Wide(double w) => Math.Min(w * wider, MaxWidth);
        double High(double h) => Math.Min(h * higher, MaxHeight);
        MinWidth = Wide(width) * 0.8;
        MinHeight = High(height) * 0.5;

        // By its kind and the size it comes in, so that nothing of what it is about is saved.
        var name = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{GetType().Name} {width:0}x{height:0}");
        var own = App is { Preferences.KeepsDialogSizes: true } app ? app.Settings.DialogSizes.GetValueOrDefault(name) : null;
        Width = Math.Max(MinWidth, Wide(own?.Width ?? width));
        Height = Math.Max(MinHeight, High(own?.Height ?? height));
        var opened = new Size(Width, Height);
        _keep = () =>
        {
            if (App is { Preferences.KeepsDialogSizes: true } keeper && WindowState == WindowState.Normal && ResizeMode == ResizeMode.CanResize
                && (Math.Abs(Width - opened.Width) > 1 || Math.Abs(Height - opened.Height) > 1))
            {
                keeper.Settings.DialogSizes[name] = new(Math.Round(Width / wider), Math.Round(Height / higher));
                keeper.SaveSoon();
            }
        };
    }

    /// <summary>Where the sizes of dialogs are kept. Null in tests, and before the program is up.</summary>
    internal static ChatApp? App { get; set; }

    private Action? _keep;

    /// <summary>Puts the buttons at the bottom, then what the dialog is about in the rest.</summary>
    protected void Fill(UIElement body, params Button[] buttons)
    {
        // With large text they may not fit beside each other.
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var button in buttons)
        {
            row.Children.Add(button);
        }

        var fixedSize = ResizeMode == ResizeMode.NoResize;
        if (fixedSize || body is Form)
        {
            // Scroll the fields, leaving the buttons in reach when there is room.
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

        _whole.Child = new Room(body, row, _answer, fixedSize);
    }

    // The size here already takes account of the text size and the screen's scale.
    private sealed class Room : Decorator
    {
        private readonly Grid _grid;
        private readonly UIElement _body;
        private readonly WrapPanel _row;
        private readonly TextBlock _message;
        private readonly bool _fixed;
        private readonly List<(FrameworkElement Field, double Width)> _wide = [];

        public Room(UIElement body, WrapPanel row, TextBlock message, bool fixedSize)
        {
            (_body, _row, _message, _fixed) = (body, row, message, fixedSize);
            _grid = Stack(null, body, message);
            Grid.SetRow(row, 2);
            _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _grid.Children.Add(row);
            FindWidths(body);
            Child = new ScrollViewer
            {
                Content = _grid,
                Focusable = false,
                HorizontalScrollBarVisibility = fixedSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
        }

        private void FindWidths(DependencyObject from)
        {
            if (from is Pages pages)
            {
                pages.WithEach(form =>
                {
                    FindWidths(form);
                    InvalidateMeasure();
                });
                return;
            }

            if (from is Form or RowList or ThemeExample && from is FrameworkElement { MinWidth: > 0 } field)
            {
                _wide.Add((field, field.MinWidth));
            }

            if (from is Panel or ContentControl or Decorator)
            {
                foreach (var part in LogicalTreeHelper.GetChildren(from).OfType<DependencyObject>())
                {
                    FindWidths(part);
                }
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var width = Math.Max(0, availableSize.Width - SystemParameters.VerticalScrollBarWidth);
            foreach (var (field, usual) in _wide)
            {
                // The margin of the form and, when the fields scroll, their own scroll bar.
                field.MinWidth = Math.Min(usual, Math.Max(0, width - 16 - SystemParameters.VerticalScrollBarWidth));
            }

            _row.Measure(new Size(width, double.PositiveInfinity));
            _message.Measure(new Size(width, double.PositiveInfinity));
            var buttons = _row.DesiredSize.Height + _message.DesiredSize.Height;
            var least = _body is Pages ? 240 : Math.Max(112, (_body as FrameworkElement)?.MinHeight ?? 0);
            if (_fixed)
            {
                _grid.MaxWidth = width;
                ((ScrollViewer)_body).MaxHeight = Math.Max(least, availableSize.Height - buttons);
            }
            else
            {
                // With large text there may be several rows of buttons. Scroll them together with the content.
                _grid.Height = double.IsInfinity(availableSize.Height) ? double.NaN : Math.Max(least + buttons, availableSize.Height);
            }

            return base.MeasureOverride(availableSize);
        }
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

    /// <summary>
    /// Fields, a list that takes what is left, and a line about it. With large text there may be
    /// hardly anything left. Then the list keeps some rows, and all of it scrolls.
    /// </summary>
    protected static ScrollViewer WithList(FrameworkElement? top, RowList list, FrameworkElement bottom)
    {
        var least = Math.Max(list.MinHeight, 120);
        var whole = Stack(top, list, bottom);

        // Never without a height, or the list would make a row for everything in it.
        whole.Height = least;
        var scroller = new ScrollViewer { Content = whole, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        void Fit() => whole.Height = Math.Max(scroller.ActualHeight, (top?.DesiredSize.Height ?? 0) + least + bottom.DesiredSize.Height);
        scroller.SizeChanged += (_, _) => Fit();
        bottom.SizeChanged += (_, _) => Fit();
        if (top is not null)
        {
            top.SizeChanged += (_, _) => Fit();
        }

        return scroller;
    }

    internal static Button MakeButton(string title, Action click, bool isDefault = false, bool isCancel = false)
    {
        var button = new FieldButton
        {
            Content = title,
            IsDefault = isDefault,
            IsCancel = isCancel,
            MinWidth = 80,
            Margin = new Thickness(8, 4, 0, 0),
            Padding = new Thickness(12, 4, 12, 4),
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>
    /// Says something once typing in a box pauses, such as how many rows a filter leaves. The list
    /// isn't where focus is, so nothing else would tell. Whoever has gone on to it hears its rows.
    /// </summary>
    protected void WhenTypingPauses(TextBox box, Action say)
    {
        var pause = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        pause.Tick += (_, _) =>
        {
            pause.Stop();
            say();
        };
        box.TextChanged += (_, _) =>
        {
            pause.Stop();
            pause.Start();
        };
        box.LostKeyboardFocus += (_, _) => pause.Stop();
        Closed += (_, _) => pause.Stop();
    }

    /// <summary>Says what is wrong and puts focus where to mend it.</summary>
    protected void Refuse(string text, Control where)
    {
        MessageBox.Show(this, text, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        where.Focus();
    }
}

/// <summary>
/// Asks about a certificate that can't be trusted. It opens by itself, maybe while the user is
/// typing, so focus is on the text and nothing but its button, or Tab and Space, says yes.
/// </summary>
internal sealed class CertificateWindow : Dialog
{
    public CertificateWindow(Window? owner, string network, string problems, string subject, string fingerprint)
        : base(owner, $"Certificate of {network}")
    {
        var form = new Form();
        var note = form.AddNote($"The certificate of {network} can't be trusted: {problems}\n\n"
            + "Someone could be listening in. Trust it only if you know that it is right.\n\n"
            + $"It says it is for {subject}.\n\nSHA-256 fingerprint: {fingerprint}");
        AutomationProperties.SetName(note, "Warning");
        Fill(form, MakeButton("Trust this certificate", () => DialogResult = true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) => note.Focus();
    }
}

/// <summary>Fields under each other, each with its label.</summary>
internal class Form : StackPanel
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

    public TextBox AddText(string label, string value, bool hasLines = false, InputScopeNameValue? purpose = null)
    {
        var box = new FieldText { Text = value };
        if (purpose is { } name)
        {
            box.InputScope = new InputScope { Names = { new InputScopeName(name) } };
        }

        if (hasLines)
        {
            box.AcceptsReturn = true;
            box.MinLines = 3;
            box.MaxLines = 6;
            box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        return Add(label, box);
    }

    /// <summary>What can be in the texts above it, one on a line.</summary>
    public void AddVariables(IEnumerable<Variable> variables, bool hasPlace, string? title = null)
    {
        var box = AddText(title ?? "Va_riables you can use", string.Join(Environment.NewLine, variables.Where(v => hasPlace || !v.NeedsPlace).Select(v => $"${v.Name}: {v.About}")), hasLines: true);
        box.IsReadOnly = true;
        box.MaxLines = 8;
    }

    /// <summary>Something to know before going on. It has a tab stop, or a screen reader could miss it.</summary>
    public TextBox AddNote(string text)
    {
        var note = new FieldText
        {
            Text = text,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent,
            MaxWidth = 420, // The text grows with the zoom, and its window with it.
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 8),
        };
        AutomationProperties.SetName(note, "Note");
        Children.Add(note);
        return note;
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

/// <summary>
/// Pages of fields, with their names in a list at the side. The selected one is shown. A page
/// about several things has a tab for each.
/// </summary>
internal sealed class Pages : DockPanel
{
    private readonly List<(string Title, FrameworkElement Body, Form[] Forms)> _all = [];
    private readonly RowList _names;
    private readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 8, 4) };
    private readonly ContentControl _page = new() { Focusable = false };
    private readonly Dictionary<ScrollViewer, Action> _later = [];

    public Pages(string name)
    {
        _names = new RowList(name) { Width = 170 * WindowFont.Wider, BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 0, 8, 0), Margin = new Thickness(0, 0, 8, 0) };
        SetDock(_names, Dock.Left);
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        SetDock(_title, Dock.Top);
        Children.Add(_names);
        Children.Add(_title);
        Children.Add(_page);
        _names.SelectionChanged += (_, _) => ShowPage();
        _names.Chosen += _ => _page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        PreviewKeyDown += (_, e) => GoByKey(e);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        var above = constraint.Width < 540 * WindowFont.Wider;
        SetDock(_names, above ? Dock.Top : Dock.Left);
        _names.Width = above ? double.NaN : 170 * WindowFont.Wider;
        _names.Height = above ? 74 : double.NaN;
        _names.Margin = above ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 8, 0);
        return base.MeasureOverride(constraint);
    }

    public void Add(string title, Form form) => Add(title, Scrolled(form), form);

    /// <summary>A page with a tab for each form.</summary>
    public void Add(string title, params (string Title, Form Form)[] parts) =>
        Add(title, Tabbing(title, parts.Select(p => (p.Title, Scrolled(p.Form)))), [.. parts.Select(p => p.Form)]);

    /// <summary>
    /// A page of which only the names are there at first, so that a window with many pages is there at
    /// once. Each form is made when its page and tab are shown for the first time, and stays. One part
    /// without a title has no tab.
    /// </summary>
    public void AddLater(string title, params (string Title, Func<Form> Make)[] parts)
    {
        var forms = new Form[parts.Length];
        var places = parts.Select(_ => Scrolled(null)).ToArray();
        for (var i = 0; i < parts.Length; i++)
        {
            var at = i;
            _later[places[at]] = () =>
            {
                forms[at] = parts[at].Make();
                Put(places[at], forms[at]);
                _made?.Invoke(forms[at]);
            };
        }

        if (parts is [("", _)])
        {
            Add(title, places[0], forms);
            return;
        }

        var tabs = Tabbing(title, parts.Select((p, i) => (p.Title, places[i])));
        tabs.SelectionChanged += (_, e) =>
        {
            // A choice on the page tells its changes here too.
            if (e.OriginalSource == tabs)
            {
                Make(tabs);
            }
        };
        Add(title, tabs, forms);
    }

    private Action<Form>? _made;

    /// <summary>Does something with every form that is there, and with the others when they are made.</summary>
    internal void WithEach(Action<Form> act)
    {
        _all.SelectMany(p => p.Forms).Where(f => f is not null).ToList().ForEach(act);
        _made += act;
    }

    /// <summary>How many forms weren't needed yet.</summary>
    internal int Unmade => _later.Count;

    /// <summary>Makes what a page shows now, if it isn't there yet.</summary>
    private void Make(FrameworkElement body)
    {
        if ((body is TabControl tabs ? (tabs.SelectedItem as TabItem)?.Content : body) is ScrollViewer place && _later.Remove(place, out var make))
        {
            make();
        }
    }

    /// <summary>Makes a form that another one needs, without showing it.</summary>
    public void Need(string page, string tab)
    {
        var tabs = (TabControl)_all.First(p => p.Title == page).Body;
        if (_later.Remove((ScrollViewer)tabs.Items.Cast<TabItem>().First(t => AutomationProperties.GetName(t) == tab).Content, out var make))
        {
            make();
        }
    }

    /// <summary>Makes the next one that isn't there yet, for whoever needs all but can wait.</summary>
    /// <returns>Whether there was one.</returns>
    public bool MakeNext()
    {
        foreach (var place in _all.SelectMany(p => p.Body is TabControl tabs ? tabs.Items.Cast<TabItem>().Select(t => t.Content) : [p.Body]).OfType<ScrollViewer>())
        {
            if (_later.Remove(place, out var make))
            {
                // One can need another, which is made with it.
                make();
                return true;
            }
        }

        return false;
    }

    private void Finish()
    {
        while (MakeNext())
        {
        }
    }

    private static Tabs Tabbing(string title, IEnumerable<(string Title, ScrollViewer Place)> parts)
    {
        var tabs = new Tabs { Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(tabs, title);
        foreach (var part in parts)
        {
            // Only the tab tells its name, not the text on it once more.
            var tab = new TabItem { Header = new GroupTitle { Text = part.Title }, Content = part.Place };
            AutomationProperties.SetName(tab, part.Title);
            TextSearch.SetText(tab, part.Title);
            tabs.Items.Add(tab);
        }

        tabs.SelectedIndex = 0;
        return tabs;
    }

    private void Add(string title, FrameworkElement body, params Form[] forms)
    {
        _all.Add((title, body, forms));
        _names.Items.Add(title);
        if (_all.Count == 1)
        {
            _names.SelectedIndex = 0;
        }
    }

    private static ScrollViewer Scrolled(Form? form)
    {
        var place = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        if (form is not null)
        {
            Put(place, form);
        }

        return place;
    }

    private static void Put(ScrollViewer place, Form form)
    {
        // These windows have a width of their own. With large text it can be less than a form has elsewhere, and what doesn't fit goes on in the next line.
        form.MinWidth = 0;
        place.Content = form;
    }

    /// <summary>What all pages and tabs are called. No two may be the same.</summary>
    public IEnumerable<string> Names => _all.SelectMany(p => p.Body is TabControl tabs
        ? tabs.Items.Cast<TabItem>().Select(AutomationProperties.GetName).Prepend(p.Title) : [p.Title]);

    /// <summary>The tabs of the pages that have some.</summary>
    internal IEnumerable<Tabs> Tabbed => All.Select(p => p.Body).OfType<Tabs>();

    /// <summary>How many forms there are, on all pages.</summary>
    public int Count => _all.Sum(p => p.Forms.Length);

    internal IEnumerable<Form> Forms => All.SelectMany(p => p.Forms);

    /// <summary>The pages with everything on them, for whoever goes through all of it.</summary>
    private List<(string Title, FrameworkElement Body, Form[] Forms)> All
    {
        get
        {
            Finish();
            return _all;
        }
    }

    /// <summary>How many tabs the open page has.</summary>
    internal int TabCount => _page.Content is TabControl tabs ? tabs.Items.Count : 0;

    /// <summary>The page that is shown, and the tab on it.</summary>
    public (int Page, int Tab) Place => (_names.SelectedIndex, _page.Content is TabControl tabs ? tabs.SelectedIndex : 0);

    /// <summary>Shows one of all the forms, and gives what its page and tab are called.</summary>
    public string Select(int form)
    {
        var page = _all.First(p => (form -= p.Forms.Length) < 0);
        if (page.Body is not TabControl tabs)
        {
            _names.SelectedIndex = _all.IndexOf(page);
            return page.Title;
        }

        // The tab first, or the first one would be made only to be left.
        tabs.SelectedIndex = form + page.Forms.Length;
        _names.SelectedIndex = _all.IndexOf(page);
        return $"{page.Title}, {AutomationProperties.GetName((TabItem)tabs.SelectedItem)}";
    }

    /// <summary>What the page that is shown is called.</summary>
    public string Title => _all[Math.Max(0, _names.SelectedIndex)].Title;

    /// <summary>Puts focus on the name of the page that is shown.</summary>
    public void FocusName() => _names.FocusRow();

    /// <summary>Brings up the page with this title, if there is one.</summary>
    public void Open(string title)
    {
        if (_all.FindIndex(p => p.Title.Equals(title, StringComparison.OrdinalIgnoreCase)) is >= 0 and var index)
        {
            _names.SelectedIndex = index;
        }
    }

    /// <summary>Every field that can be changed, with the names of its page and tab.</summary>
    public IEnumerable<FoundField> Fields()
    {
        // Not those that something else hides or turns off: they couldn't take focus.
        static IEnumerable<Control> Under(DependencyObject parent) => LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()
            .Where(c => c is not UIElement { Visibility: not Visibility.Visible } and not UIElement { IsEnabled: false })
            .SelectMany(c => c is TextBox or CheckBox or ComboBox or PasswordBox or RowList or Button ? [(Control)c] : Under(c));
        foreach (var (title, body, forms) in All)
        {
            for (var i = 0; i < forms.Length; i++)
            {
                var place = body is TabControl tabs ? $"{title}, {AutomationProperties.GetName((TabItem)tabs.Items[i])}" : title;
                foreach (var field in Under(forms[i]).Where(f => f is not TextBox { IsReadOnly: true }))
                {
                    var name = AutomationProperties.GetName(field);
                    yield return new FoundField(name.Length > 0 ? name : (((ContentControl)field).Content as string ?? "").Replace("_", "", StringComparison.Ordinal).TrimEnd('…'), place, field);
                }
            }
        }
    }

    /// <summary>Brings up the page that a field is on, so that it can take focus.</summary>
    public void GoTo(Control field)
    {
        // The page that isn't shown is not in the window, but still knows what is on it.
        static bool Has(DependencyObject parent, DependencyObject wanted)
        {
            for (var at = wanted; at is not null; at = LogicalTreeHelper.GetParent(at))
            {
                if (at == parent)
                {
                    return true;
                }
            }

            return false;
        }

        // A field that exists is on a form that was made.
        var forms = _all.SelectMany(p => p.Forms).ToList();
        Select(Math.Max(0, forms.FindIndex(f => f is not null && Has(f, field))));
        UpdateLayout();
    }

    private void ShowPage()
    {
        if (_names.SelectedIndex is >= 0 and var at)
        {
            Make(_all[at].Body);
            _title.Text = _all[at].Title;
            _page.Content = _all[at].Body;
        }
    }

    /// <summary>
    /// From anywhere, Ctrl+Tab goes round the tabs of the open page, and Ctrl+Page Down goes to the
    /// next page. On a page without tabs, Ctrl+Tab does nothing.
    /// </summary>
    public void GoByKey(KeyEventArgs e)
    {
        var (step, isPage) = (e.KeyboardDevice.Modifiers, e.Key) switch
        {
            (ModifierKeys.Control, Key.Tab) => (1, false),
            (ModifierKeys.Control | ModifierKeys.Shift, Key.Tab) => (-1, false),
            (ModifierKeys.Control, Key.PageDown) => (1, true),
            (ModifierKeys.Control, Key.PageUp) => (-1, true),
            _ => (0, false),
        };
        if (step == 0)
        {
            return;
        }

        e.Handled = true;
        if (isPage)
        {
            _names.SelectedIndex = (_names.SelectedIndex + step + _all.Count) % _all.Count;
            _names.FocusRow();
        }
        else if (_page.Content is TabControl { Items.Count: > 1 } tabs)
        {
            tabs.SelectedIndex = (tabs.SelectedIndex + step + tabs.Items.Count) % tabs.Items.Count;
            ((TabItem)tabs.SelectedItem).Focus();
        }
    }
}

/// <summary>
/// Tabs that the arrow keys go through in order. By itself WPF only goes to those in the same row,
/// and there are more rows when they don't all fit in one.
/// </summary>
internal sealed class Tabs : TabControl
{
    // It looks like any other. Styles are otherwise only for the very type.
    public Tabs()
    {
        SetResourceReference(StyleProperty, typeof(TabControl));

        // The first letters of a tab go to it, while one of them has focus.
        IsTextSearchEnabled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var step = e.KeyboardDevice.Modifiers != ModifierKeys.None || !Items.Contains(e.OriginalSource) ? 0
            : e.Key is Key.Right or Key.Down ? 1
            : e.Key is Key.Left or Key.Up ? -1
            : 0;
        if (step == 0)
        {
            base.OnKeyDown(e);
            return;
        }

        e.Handled = true;
        var at = SelectedIndex + step;
        if (at >= 0 && at < Items.Count)
        {
            SelectedIndex = at;
            ((TabItem)Items[at]).Focus();
        }
    }
}

/// <summary>
/// Enter still sends the picture, unless the question warns of something. Shift+Tab reaches its optional description.
/// </summary>
internal sealed class PictureQuestionWindow : Dialog
{
    private readonly TextBox _description;

    public PictureQuestionWindow(Window owner, string question, string label)
        : base(owner, "Send picture")
    {
        var form = new Form();
        form.AddNote(question);
        _description = form.AddText(label, "");
        var isWarning = FileQuestion.IsWarning(question);
        var send = MakeButton("_Send", () => DialogResult = true, isDefault: !isWarning);
        var cancel = MakeButton("Cancel", () => { }, isCancel: true);
        cancel.IsDefault = isWarning;
        var first = isWarning ? cancel : send;
        AutomationProperties.SetHelpText(first, question);
        Fill(form, send, cancel);
        FocusManager.SetFocusedElement(this, first);
        Loaded += (_, _) => first.Focus();
    }

    public string Description => _description.Text;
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

/// <summary>The real name and modes of the user, for as long as they are connected.</summary>
internal sealed class RealNameWindow : Dialog
{
    private readonly TextBox _name;
    private readonly TextBox _modes;

    internal RealNameWindow(Window owner, ChatNetwork network, string name)
        : base(owner, $"Real name and modes on {network.Title}")
    {
        var form = new Form();
        form.AddNote($"This is for as long as you are connected. The network's settings have what it starts with. Not every server lets you change your real name.\n\n{network.OwnModeText}.");
        _name = form.AddText("_Real name", name);
        _modes = form.AddText("_Change your modes, such as +i or -w", "");
        Fill(form, MakeButton("OK", () =>
        {
            if (Modes.Length > 0 && Modes[0] is not ('+' or '-'))
            {
                MessageBox.Show(this, "Start with + to turn modes on, or - to turn them off.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                _modes.Focus();
                _modes.SelectAll();
                return;
            }

            DialogResult = true;
        }, isDefault: true), MakeButton("Cancel", () => { }, isCancel: true));
        Loaded += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    internal string RealName => _name.Text.Trim();

    internal string Modes => _modes.Text.Trim();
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
            }, isDefault: true),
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

/// <summary>Shows a text and asks what to do with it, with a button for each answer that says what it does.</summary>
internal sealed class ChoiceWindow : Dialog
{
    private int? _chosen;

    internal static ChoiceWindow Question(Window? owner, string title, string text, string action, string? other, bool accepts) =>
        new(owner, title, "_Question", text, other is null ? [action] : [action, other], accepts);

    public static bool Agrees(Window? owner, string text, string title, string action, bool accepts = false) =>
        Question(owner, title, text, action, null, accepts).ShowDialog() == true;

    public static MessageBoxResult Ask(Window? owner, string text, string title, string action, string other)
    {
        var window = Question(owner, title, text, action, other, accepts: true);
        return window.ShowDialog() != true ? MessageBoxResult.Cancel : window._chosen == 0 ? MessageBoxResult.Yes : MessageBoxResult.No;
    }

    internal ChoiceWindow(Window? owner, string title, string label, string text, params string[] answers)
        : this(owner, title, label, text, answers, null)
    {
    }

    private ChoiceWindow(Window? owner, string title, string label, string text, string[] answers, bool? accepts)
        : base(owner, title)
    {
        var form = new Form();
        var box = form.AddText(label, text, hasLines: true);
        box.IsReadOnly = true;
        box.TextWrapping = TextWrapping.Wrap;
        var buttons = answers.Select((a, i) => MakeButton(a, () => Choose(i))).ToList();
        buttons.Add(MakeButton("Cancel", () => { }, isCancel: true));
        Fill(form, [.. buttons]);
        if (accepts is { } first)
        {
            var usual = first ? buttons[0] : buttons[^1];
            usual.IsDefault = true;
            AutomationProperties.SetHelpText(usual, text);
            Loaded += (_, _) => usual.Focus();
        }
        else
        {
            Loaded += (_, _) => box.Focus();
        }
    }

    private void Choose(int answer)
    {
        _chosen = answer;
        DialogResult = true;
    }

    /// <summary>The number of the answer, or null when it was cancelled.</summary>
    public static int? For(Window owner, string title, string label, string text, params string[] answers)
    {
        var window = new ChoiceWindow(owner, title, label, text, answers);
        return window.ShowDialog() == true ? window._chosen : null;
    }
}

/// <summary>Text to read by word and line, select and copy.</summary>
internal sealed class TextWindow : Dialog
{
    public TextWindow Separate(Window owner)
    {
        OnItsOwn(owner);
        return this;
    }

    /// <summary>The debug report, with a button to copy it.</summary>
    public static TextWindow ForReport(Window owner, ChatApp app)
    {
        var text = AboutWindow.Report(app);
        return new TextWindow(owner, "Debug report", text, false, MakeButton("_Copy", () =>
        {
            Clipboards.Copy(app, text, "Copied");
        }));
    }

    /// <summary>One message, to read by letter, word and line, and to copy a part of.</summary>
    /// <param name="openLink">Opens its link, or asks which one. Null when it has none.</param>
    public static TextWindow ForMessage(Window owner, ChatLine line, Action copy, Action? openLink)
    {
        var (title, _) = Wording.Viewed(line, out var parts);
        List<Button> buttons = [MakeButton("_Copy message", copy)];
        if (openLink is not null)
        {
            buttons.Add(MakeButton("Open _link", openLink));
        }

        var window = new TextWindow(owner, title, Marked([parts]), false, buttons);
        window.Size(640, 360);

        // The title has said who it is from.
        AutomationProperties.SetName(window._text, "Message");
        return window;
    }

    /// <summary>With styles, more lines than this keep the window waiting while they are laid out.</summary>
    internal const int MostMarked = 1000;

    internal static TextWindow ForBuffer(Window owner, Conversation room)
    {
        var wording = room.Network.App.Wording;
        if (room.Lines.Count > MostMarked)
        {
            return new(owner, room.Title, string.Join(Environment.NewLine, room.Lines.Select(l => wording.Line(l, TimePlace.Before))), startsAtEnd: true);
        }

        return new(owner, room.Title, Marked(room.Lines.Select(l => wording.MarkedLine(l, TimePlace.Before))), true, []);
    }

    // With a run per style a screen reader can ask about just the word under the caret.
    private static StyledText Marked(IEnumerable<ImmutableArray<TextSpan>> lines)
    {
        var document = new FlowDocument { PagePadding = new Thickness(0) };
        foreach (var line in lines)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0), FlowDirection = Fields.DirectionOf(string.Concat(line.Select(p => p.Text))) };
            foreach (var span in line)
            {
                var run = new Run(span.Text);
                MessageRow.Dress(run, span.Style, Theme.Preferences);
                paragraph.Inlines.Add(run);
            }

            document.Blocks.Add(paragraph);
        }

        return new StyledText(document)
        {
            IsReadOnly = true,
            IsReadOnlyCaretVisible = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
    }

    private readonly TextBoxBase _text;

    public TextWindow(Window owner, string title, string text, bool startsAtEnd = false, params Button[] buttons)
        : this(owner, title, new FieldText
        {
            Text = text,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FlowDirection = Fields.DirectionOf(text),
        }, startsAtEnd, buttons)
    {
    }

    private TextWindow(Window owner, string title, TextBoxBase box, bool startsAtEnd, IReadOnlyList<Button> buttons)
        : base(owner, title, canResize: true)
    {
        Size(760, 560);
        _text = box;
        AutomationProperties.SetName(box, title);
        Fill(box, [.. buttons, MakeButton("Close", Close, isCancel: true)]);
        Loaded += (_, _) =>
        {
            if (box is TextBox plain)
            {
                plain.CaretIndex = startsAtEnd ? plain.Text.LastIndexOf('\n') + 1 : 0;
            }
            else if (box is RichTextBox rich && startsAtEnd && rich.Document.Blocks.LastBlock is { } last)
            {
                rich.CaretPosition = last.ContentStart;
            }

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
    private readonly RowList _found = new("Buffers") { Empty = "Nothing found", Height = 260 };

    public GoToWindow(Window owner, ChatApp app)
        : base(owner, "Go to buffer")
    {
        var form = new Form();
        var text = form.AddText("_Name", "");
        form.Add("_Buffers", _found);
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
    private readonly CheckBox _onBouncer;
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
        _onBouncer = form.AddCheck("What the _bouncer keeps, too", false);
        Form.Show(_onBouncer, app.Networks.Any(n => n.CanSearch));
        _found.Chosen += Open;
        Fill(WithList(form, _found, _count), MakeButton("Search", () => _ = SearchAsync(), isDefault: true), MakeButton("Close", Close, isCancel: true));

        // What still comes has nobody to go to.
        Closed += (_, _) => _search++;
        Loaded += (_, _) =>
        {
            _text.Focus();
            _text.SelectAll();
            if (text.Length > 0)
            {
                _ = SearchAsync();
            }
        };
    }

    /// <summary>The message to go to.</summary>
    public event Action<FoundLine>? Opened;

    /// <summary>The number of the newest search. What an older one finds is no longer asked for.</summary>
    private int _search;

    internal async Task SearchAsync(Func<bool>? stillHere = null, Task<ImmutableArray<FoundLine>>? pending = null)
    {
        var search = ++_search;
        var from = Keyboard.FocusedElement;
        var (words, name) = (_text.Text, _sender.Text);
        var hasName = _conversation.IsTalk;
        var scope = _where.SelectedIndex + (hasName ? 0 : 1);
        var network = scope < 2 ? _conversation.Network : null;
        var asksBouncer = _onBouncer.IsChecked == true && _text.Text.Trim().Length > 0;
        if (asksBouncer && !_app.Finding.CanAskBouncer(network))
        {
            _app.Announcer.Answer("This bouncer can't search");
        }
        else if (asksBouncer)
        {
            _count.Text = "Asking the bouncer…";
            _app.Announcer.Answer(_count.Text);
        }

        var found = await (pending ?? _app.Finding.SearchAsync(
            words, network, scope == 0 ? _conversation.Name : null, name.Trim() is { Length: > 0 } sender ? sender : null, asksBouncer));
        if (search != _search)
        {
            return;
        }

        // It can take a while, and whoever went on to something else stays there. In the list, the row they were on is gone.
        Words = words.Trim();
        var takesFocus = words == _text.Text && name == _sender.Text
            && (stillHere?.Invoke() ?? (_found.IsKeyboardFocusWithin || (from is not null && Keyboard.FocusedElement == from)));

        // Two networks can both have a #cats.
        var networks = scope == 2 ? _app.Networks.ToDictionary(n => n.Config.Id, n => n.Title) : [];
        _found.Empty = "Nothing found";
        _found.ItemsSource = found.Select(f => new Hit(f, scope > 0, networks.GetValueOrDefault(f.NetworkId, ""))).ToList();
        _count.Text = found.Length switch
        {
            0 => "Nothing found",
            >= 500 => $"The newest {found.Length} messages found",
            _ => Wording.Count(found.Length, "message found", "messages found"),
        };
        _app.Announcer.Answer(_count.Text);
        if (takesFocus && found.Length > 0)
        {
            _found.FocusRow(_found.Items[0]);
        }
        else if (takesFocus && Keyboard.FocusedElement != from)
        {
            _text.Focus();
        }
    }

    private void Open(object item) => Opened?.Invoke(((Hit)item).Found);

    /// <summary>What was looked for, to go on with once the window is closed.</summary>
    public string Words { get; private set; } = "";
}

/// <summary>A message that was found, as a row: where it is when that isn't clear, who said it, and when.</summary>
internal sealed record Hit(FoundLine Found, bool HasPlace, string Network)
{
    public string Place => Found.Conversation + (Network.Length > 0 ? $" on {Network}" : "");

    public override string ToString()
    {
        var line = Found.Line;
        var text = Irc.Text.FormattedText.Strip(line.Text);
        return $"{(HasPlace ? Place + ", " : "")}{line.Sender}{(line.Kind == LineKind.Action ? " " : ": ")}{text}, {Wording.Moment(line.Time)}";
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
        _filter.TextChanged += (_, _) => Filter();
        WhenTypingPauses(_filter, () =>
        {
            if (!_isWaiting)
            {
                app.Announcer.Answer(_count.Text);
            }
        });
        _order.SelectionChanged += (_, _) => Filter();
        _channels.Chosen += _ => Join();
        Fill(WithList(form, _channels, _count), MakeButton("_Join", Join, isDefault: true), MakeButton("_Refresh", Ask), MakeButton("Close", Close, isCancel: true));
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
        _channels.ItemsSource = null;
        Say("Loading channels");
        if (!await _network.ListChannelsAsync())
        {
            _isWaiting = false;
            Say("Not connected");
        }
    }

    private void Say(string text)
    {
        _count.Text = _channels.Empty = text;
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

        var all = _network.FindChannels(_filter.Text, isByName: _order.SelectedIndex != 0).ConvertAll(c => new Listed(c.Channel, c.Users, c.Topic));
        _channels.Empty = "Nothing found";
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
    public RawWindow(Window owner, ChatApp app)
        : base(owner, "Raw log", canResize: true)
    {
        Size(860, 560);
        OnItsOwn(owner);
        var list = new RecentLines("Raw log", 5000) { Empty = "The raw log is empty" };
        Fill(list,
            MakeButton("_Copy all", () => Clipboards.Copy(app, list.All, "Copied")),
            MakeButton("C_lear", list.Clear),
            MakeButton("Close", Close, isCancel: true));
        void Add(ChatNetwork network, Irc.Net.RawLineEvent line) =>
            list.Append($"{network.Title} {(line.IsFromServer ? "in" : "out")}: {line.Line}");

        app.RawLine += Add;
        app.ShowRawLines(true);
        Closed += (_, _) =>
        {
            app.RawLine -= Add;
            app.ShowRawLines(false);
        };
        Loaded += (_, _) => list.FocusRow();
    }
}

/// <summary>The server can send thousands of lines together. Lay them out and scroll just once.</summary>
internal sealed class RecentLines(string name, int most, bool selectsLast = false) : RowList(name)
{
    private readonly Queue<RowText> _waiting = [];

    public string All => string.Join(Environment.NewLine, Items.Cast<RowText>().Concat(_waiting));

    public void Clear()
    {
        _waiting.Clear();
        Items.Clear();
    }

    public void Append(string text)
    {
        _waiting.Enqueue(new RowText(text));
        if (_waiting.Count == 1)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, Flush);
        }
        else if (_waiting.Count > 2 * most)
        {
            _waiting.Dequeue();
        }
    }

    private void Flush()
    {
        if (_waiting.Count == 0)
        {
            return;
        }

        // Trim in blocks. Leave the oldest lines for someone reading them, up to twice the limit.
        var count = Items.Count + _waiting.Count;
        var remove = Math.Max(count - most, most / 10);
        if (count > most && (SelectedIndex < 0 || SelectedIndex >= remove || count > 2 * most))
        {
            for (var i = 0; i < remove; i++)
            {
                if (Items.Count > 0)
                {
                    Items.RemoveAt(0);
                }
                else
                {
                    _waiting.Dequeue();
                }
            }
        }

        while (_waiting.TryDequeue(out var line))
        {
            Items.Add(line);
        }

        if (!IsKeyboardFocusWithin)
        {
            if (selectsLast)
            {
                SelectedIndex = Items.Count - 1;
            }

            if (ChildOf<ScrollViewer>(this) is { } scroll)
            {
                scroll.ScrollToEnd();
            }
            else
            {
                ScrollIntoView(Items[^1]);
            }
        }
    }
}

/// <summary>Not a plain string: two lines that say the same are still two rows.</summary>
internal sealed class RowText(string text)
{
    public override string ToString() => text;
}

/// <summary>Puts text on the clipboard, which another program can be holding on to.</summary>
internal static class Clipboards
{
    public static void Copy(ChatApp app, string text, string answer)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true);
            app.OwnSound(SoundEvent.Copied);
            app.Announcer.Answer(answer + app.CopyNotice(text));
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            app.Announcer.Answer("The clipboard is in use. Try again");
        }
    }
}
