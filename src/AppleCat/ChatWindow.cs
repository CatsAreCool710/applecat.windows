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

using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Net;
using AppleCat.Irc.Protocol;
using Microsoft.Win32;

namespace AppleCat;

/// <summary>
/// The window: conversations on the left, messages with the box to write in below them, and people
/// on the right. Focus moves only when the user moves it.
/// </summary>
internal sealed partial class ChatWindow : Window, IDisposable
{
    private readonly ChatApp _app;
    private readonly string _folder;
    private readonly Outside? _outside;
    private readonly Updater? _updater;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Queue<CertificateQuestion> _questions = [];

    private readonly DockPanel _whole = new();
    private readonly Border _flash = new() { BorderThickness = new Thickness(10), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private readonly Menu _menu = new();
    private readonly ConversationTree? _tree;
    private readonly ConversationTabs? _tabs;
    private readonly RowList _people;
    private readonly ColumnDefinition _treeColumn = new() { MinWidth = 80 };
    private readonly ColumnDefinition _peopleColumn = new();
    private readonly TextBlock _status = new();

    /// <summary>What plugins and scripts have in the status bar. All of it is in the tooltip when it is too long.</summary>
    private readonly TextBlock _added = new() { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 500 };
    private readonly AnswerLine _answer;
    private readonly TextBlock _caption = new();
    private readonly StatusBar _bar = new();
    private long _captionAt;

    private string? _arriving;
    private readonly Queue<string> _toOpen = new();
    private bool _isAsking;
    private bool _isExiting;
    private RawWindow? _raw;
    private readonly RecentMessages _recent = new(TimeProvider.System);
    private readonly DispatcherTimer _check = new() { Interval = TimeSpan.FromSeconds(3) };

    public ChatWindow(ChatApp app, string folder)
        : this(app, folder, null, app.Current, app.Settings.Window)
    {
    }

    /// <summary>One that is never shown, and takes no part in anything outside itself. For the list of keys in the guides.</summary>
    internal static ChatWindow Unseen(ChatApp app, Action<ChatWindow>? showOwn = null) =>
        new(app, "", null, null, new WindowPlace(), isUnseen: true) { _openUnseen = showOwn ?? (_ => { }), _isRestored = showOwn is not null };

    private ChatWindow(ChatApp app, string folder, ChatWindow? main, Conversation? conversation, WindowPlace place, bool isUnseen = false)
    {
        _app = app;
        _folder = folder;
        _main = main;
        _place = place;
        _tree = main is null ? new ConversationTree(app) : null;
        _tabs = main is null ? new ConversationTabs(app) : null;
        _people = new RowList("Nick list", () => new PersonRow(() => app.Preferences, () => _shown)) { SelectionMode = SelectionMode.Extended };
        _panes = [_active = new ChatPane(app)];
        _area = new SplitArea(() => _app.Splits);
        _answer = new AnswerLine(this, ShowBar) { TextTrimming = TextTrimming.CharacterEllipsis };
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/AppleCat;component/AppleCat.ico"));
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, Theme.Back);
        SetResourceReference(ForegroundProperty, Theme.Text);
        MakeWritingBars();
        BuildLayout();
        MakeActions();
        _keys = new KeyMap(_actions, app.Preferences.Keys, CommandKeys);
        BuildMenus();
        (Width, Height, WindowStartupLocation) = (Math.Max(400, place.Width), Math.Max(300, place.Height), WindowStartupLocation.CenterScreen);
        Loaded += (_, _) => Restore();
        Listen();
        if (isUnseen)
        {
            NameFormatBar();
            if (main is not null)
            {
                Closed += (_, _) => OnOwnClosed();
                ShowConversation(conversation, isQuiet: true);
            }

            return;
        }

        if (main is null)
        {
            _updater = new Updater(app, ChatApp.Version);
            _updater.Arrived += () =>
            {
                // Not over another window that waits for an answer, nor when the user is elsewhere.
                if (IsActive && !_isExiting)
                {
                    ShowUpdate(_updater.Found!);
                }
            };
            _outside = new Outside(app, this, () => Front.ComeBack(), () =>
            {
                Front.ComeBack();
                if (!_app.HasDialog && Blocking is null && !_isAskingToExit && !_isExiting)
                {
                    Front.ChangeSettings();
                }
            }, () => _ = AskToExitAsync());
            ListenToApp();
        }
        else
        {
            Closed += (_, _) => OnOwnClosed();
        }

        _app.Sounded += OnSounded;
        _app.SoundTried += OnSoundTried;
        _app.FileSounded += OnFileSounded;
        Theme.Changed += OnThemeChanged;
        WindowFrame.Follow(this, mayShowThrough: true);
        _clock.Tick += (_, _) =>
        {
            if (_main is null)
            {
                _app.Tick();
                StayAwake(_app.Preferences.KeepsAwake && _app.Networks.Any(n => n.IsConnected));
                _updater!.Tick();
                OpenWaiting();
                _outside!.Clean();
                ShowWaiting();
            }

            CheckCaption(Environment.TickCount64);
        };

        ListenToWindow(conversation);
    }

    /// <summary>The buffer list, tabs, splits and drafts work the same in a window that is never shown.</summary>
    private void Listen()
    {
        if (_main is null)
        {
            _app.MayOpen = () => Front._box.Text.Trim().Length == 0;
            _app.Written = () => Front._box.Text;
        }

        PreviewKeyDown += (_, e) =>
        {
            if (!e.Handled && !IsDraggingBuffer && e.Key == Key.Escape && _panes.Any(p => p.Marks.CloseTip()))
            {
                e.Handled = true;
            }
        };
        _app.PreferencesChanged += UsePreferences;
        _app.Extensions.Changed += UseExtensions;
        _app.Extensions.StatusChanged += ShowState;
        _app.Avatars.Came += OnPictureCame;
        _app.ColorsChanged += OnPictureCame;

        if (_tree is not null)
        {
            _tree.Chosen += conversation => Go(conversation, focusesBox: true);
            _tree.Changed += OnConversationsChanged;
            _tree.MiddleClicked += OnMiddleClick;
            _tree.Changed += _tabs!.Refresh;
            _app.Layouts.Used += _tabs.Refresh;
            _tabs.Chosen += conversation => Go(conversation, focusesBox: true);
            _tabs.MiddleClicked += OnMiddleClick;
            _ = new ConversationDrag<ConversationTree>(_tree, _app, isAcross: false);
            _ = new ConversationDrag<ConversationTabs>(_tabs, _app, isAcross: true);
            _app.Layouts.Starting += OnLayoutStarting;
            _app.Layouts.Used += OnConversationsChanged;
        }

        if (_main is not null)
        {
            return;
        }

        _app.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ChatApp.Current))
            {
                FollowCurrent();
            }
        };
        _app.Splits.Changed += ShowSplits;
        _app.TextWaiting += where =>
        {
            var pane = All.Select(w => w.PaneOf(where)).FirstOrDefault(p => p?.Shown == where);
            pane?.Box.TakeWaiting();
        };
        _app.Uploads.Finished += (where, link) =>
        {
            where.Give(link + " ");
            Announce($"The link is in the message box{(where == _app.Current ? "" : " of " + where.TalkName)}");
        };
    }

    /// <summary>What a pane tells of, while it is the one that is being made.</summary>
    private void ListenToPane()
    {
        var pane = _pane;
        _messages.LinkOpened += OpenTarget;
        _messages.OlderWanted += isByKeyboard => In(pane, () => _ = LoadOlderAsync(isByKeyboard));
        _messages.Chosen += _ => ChooseMessage();
        _messages.Typed += _box.GoOnWith;
        _messages.AllSelected += () => Announce($"{Wording.Count(_messages.Several.Count, "message", "messages")} selected");
        _messages.PictureOpened += p => ((IClientActions)this).ShowPicture(new(p.Title.Length > 0 ? p.Title : "Picture", p.PictureText, p.Image, p.Target));
        _box.Sending += _messages.Answering;
        _box.Sent += _messages.Answered;
        _box.PageWanted += _messages.Page;
        _messages.SizeChanged += (_, _) => Measure();
        WatchPane();
    }

    private void ListenToWindow(Conversation? conversation)
    {
        _people.Chosen += person => OnNickChosen(((Person)person).Nick);

        Activated += (_, _) =>
        {
            OnFront();
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                // What had focus can be gone by now, and then nothing would answer the keyboard.
                if (IsActive && Keyboard.FocusedElement is null or Window)
                {
                    _box.Focus();
                }
            });
        };

        // Before the control with focus sees them. Those with Alt come after it instead: when they
        // are taken before, WPF thinks Alt was pressed alone, and goes to the menu bar.
        PreviewKeyDown += (_, e) => OnKeys(e, hasAlt: false);
        Deactivated += (_, _) => _begun = "";
        UseMouse();
        KeyDown += (_, e) =>
        {
            OnKeys(e, hasAlt: true);

            // Also when the user gave it another use, or no conversation is open.
            e.Handled |= Dialog.IsControlTab(e);
        };
        UsePreferences();
        ShowConversation(conversation);
        ShowSplits();
        if (_main is not null)
        {
            OnThemeChanged();
            _clock.Start();
        }
    }

    /// <summary>What there is once for the whole program goes through the main window.</summary>
    private void ListenToApp()
    {
        _app.IsBeingReadAbove = c => All.Any(w => w.PaneOf(c)?.Messages.IsReadingAbove == true);
        _app.WhoisArrived += (network, whois) => Front.ShowText(whois.User.Nick, string.Join(Environment.NewLine, network.DescribeWhois(whois)));
        _app.WindowAsked += (request, conversation, text) => Front.OnWindowAsked(request, conversation, text);
        _app.Client = this;
        _app.Alerted += alert =>
        {
            if (_app.Preferences.FlashesWindow && alert.Kind is AlertKind.Mention or AlertKind.PrivateMessage && Front.IsVisible)
            {
                Front.Flash();
            }
        };
        _app.LineAsked += (_, line) => Front.GoToLine(line);
        // What is said in a dialog answers no command, so it isn't a line in the messages.
        System.Windows.Interop.ComponentDispatcher.EnterThreadModal += (_, _) => _app.HasDialog = true;
        System.Windows.Interop.ComponentDispatcher.LeaveThreadModal += (_, _) => AfterDialog();
        _app.Announcer.Answered += text =>
        {
            void Display() => Front.ShowAnswer(text, Application.Current.Windows.OfType<Dialog>().FirstOrDefault(window => window.IsActive));
            if (Dispatcher.CheckAccess())
            {
                Display();
            }
            else
            {
                _ = Dispatcher.BeginInvoke(Display);
            }
        };
        _app.CertificateAsked += question =>
        {
            _questions.Enqueue(question);
            _ = Dispatcher.BeginInvoke(AskAboutCertificates);
        };
        _check.Tick += (_, _) =>
        {
            _check.Stop();
            foreach (var network in _app.Networks)
            {
                network.CheckNow();
            }
        };

        // Another program came to the front, and not only another window of this one. Going the
        // other way, the window with focus says first which conversation the user is at.
        Application.Current.Deactivated += (_, _) => _app.IsActive = false;
        Application.Current.Activated += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            _app.IsActive |= Application.Current.Windows.OfType<Window>().Any(w => w.IsActive));
        SystemEvents.PowerModeChanged += OnPowerChanged;
        SystemEvents.SessionSwitch += OnSessionSwitched;
        NetworkChange.NetworkAddressChanged += OnAddressChanged;
    }

    /// <summary>One frame that goes away again. Nothing blinks, which some people can't have.</summary>
    private void Flash()
    {
        _flash.Visibility = Visibility.Visible;
        _flashEnds?.Stop();
        _flashEnds = new DispatcherTimer(TimeSpan.FromSeconds(1.5), DispatcherPriority.Normal, (_, _) =>
        {
            _flashEnds?.Stop();
            _flash.Visibility = Visibility.Collapsed;
        }, Dispatcher);
    }

    private DispatcherTimer? _flashEnds;
    private int _waiting;

    /// <summary>How many mentions and private messages wait, on the taskbar button.</summary>
    private void ShowWaiting()
    {
        var count = _app.Preferences.ShowsWaitingOnTaskbar
            ? _app.AllConversations.Where(c => c.Parts.Count == 0 && !c.IsMuted).Sum(c => c.IsPrivate ? c.Unread : c.Mentions) : 0;
        if (count == _waiting)
        {
            return;
        }

        _waiting = count;
        TaskbarItemInfo ??= new();
        TaskbarItemInfo.Description = count == 0 ? "" : $"{count} waiting";
        TaskbarItemInfo.Overlay = count == 0 ? null : Icons.Count(count);
    }

    private void OnMiddleClick(Conversation conversation)
    {
        switch (_app.Preferences.MiddleClick)
        {
            case MiddleClick.Close:
                _ = conversation.Network.CloseByHandAsync(conversation);
                break;
            case MiddleClick.OwnWindow:
                Main.ToggleOwnWindow(conversation);
                break;
        }
    }

    /// <summary>A double click or Enter on a nick.</summary>
    private void OnNickChosen(string nick)
    {
        switch (_app.Preferences.NickClick)
        {
            case NickAction.Whois:
                _ = _shown!.Network.WhoisAsync(nick);
                break;
            case NickAction.Mention:
                _box.Mention(nick);
                _box.Focus();
                break;
            default:
                Go(_shown!.Network.OpenChat(nick), focusesBox: true);
                break;
        }
    }

    /// <summary>What the mouse does wherever it is in the window.</summary>
    private void UseMouse()
    {
        PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && _app.Preferences.ZoomsWithWheel)
            {
                e.Handled = true;
                Scale(_app.Preferences.TextScale + (e.Delta > 0 ? 0.1 : -0.1));
            }
        };
        MouseDown += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1 && _main is null && _app.GoingBack() is { } previous)
            {
                e.Handled = true;
                Go(previous);
            }
        };

        // The message box takes those that are dropped on it.
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                e.Handled = true;
                _box.Offer(files);
            }
        };
    }

    private void OnSounded(SoundEvent sound)
    {
        if (_app.Preferences.ShowsSounds)
        {
            (_caption.Text, _captionAt) = ("♪ " + Sounds.Of(sound).Name, Environment.TickCount64);
            ShowBar();
        }
    }

    private void OnSoundTried(SoundEvent sound, IReadOnlyDictionary<SoundEvent, string> files) => OnSounded(sound);

    private void OnFileSounded(string path, string about)
    {
        if (_app.Preferences.ShowsSounds)
        {
            (_caption.Text, _captionAt) = ("♪ " + Wording.Shorten(about, 100), Environment.TickCount64);
            ShowBar();
        }
    }

    internal (TextBlock Answer, TextBlock Caption) Feedback => (_answer, _caption);

    /// <summary>
    /// What a screen reader is told is seen too, or a command that can't be done would seem to do
    /// nothing. Without a status bar, only an answer to a command brings it out.
    /// </summary>
    internal void ShowAnswer(string text, Dialog? active)
    {
        if (active is not null)
        {
            active.AnswerHere(text);
        }
        else if (_app.Preferences.ShowsStatusBar || _box.WasCommanded)
        {
            _answer.ToolTip = text;
            _answer.Tell(Wording.Shorten(text.ReplaceLineEndings(" "), 300));
            ShowBar();
        }
    }

    internal void CheckCaption(long now)
    {
        if (_caption.Text.Length > 0 && now - _captionAt > 5000)
        {
            _caption.Text = "";
            ShowBar();
        }
    }

    private void ShowBar()
    {
        var isWanted = _app.Preferences.ShowsStatusBar;
        Show(_status, isWanted);
        Show(_added, isWanted && _added.Text.Length > 0);
        Show(_bar, isWanted || _caption.Text.Length > 0 || _answer.Text.Length > 0);
    }

    internal static FieldButton JumpButton(string text) => new()
    {
        Content = text,
        Margin = new Thickness(8, 0, 0, 0),
        Padding = new Thickness(10, 3, 10, 3),
        Visibility = Visibility.Collapsed,
    };

    /// <summary>The buttons over the messages are only there while they lead somewhere.</summary>
    private void ShowJumps()
    {
        if (_messages.IsUnreadAway && _shown?.Buffer.FirstUnread is { } first)
        {
            _toUnread.Content = first.ShownTime is { Length: > 0 } time ? $"Jump to first unread, from {time}" : "Jump to first unread";
        }

        foreach (var (button, isWanted) in new[] { (_toUnread, _messages.IsUnreadAway), (_toLatest, _messages.IsFarBack) })
        {
            if (!isWanted && button.IsKeyboardFocusWithin)
            {
                // The keyboard would be nowhere.
                _messages.FocusRow();
            }

            button.Visibility = isWanted ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    /// <summary>To the newest message: to read it with the keyboard, or on to writing with the mouse.</summary>
    private void GoToLatest()
    {
        var isByKeyboard = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        _messages.GoToEnd();
        if (isByKeyboard && _shown?.Buffer.Lines.LastOrDefault() is { } newest)
        {
            _messages.FocusRow(newest);
        }
        else
        {
            _box.Focus();
        }
    }

    private void GoToLine(ChatLine line)
    {
        _messages.GoTo(line);
        _messages.FocusRow(line);
    }

    /// <summary>AppleCat is about to end, and mustn't be handed anything more.</summary>
    public event Action? Exiting;

    /// <summary>Called once the window is up.</summary>
    public async void Begin(string? problem, string? unfinished, string? link, StartOptions options)
    {
        _box.Focus();
        _clock.Start();
        if (problem is not null)
        {
            MessageBox.Show(this, problem, "AppleCat", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (unfinished is not null)
        {
            MessageBox.Show(this, unfinished, "AppleCat", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        if (ScriptEditor.KeptAtSignOut(_app) is { } scripts)
        {
            MessageBox.Show(this, scripts, "Unsaved scripts", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        OnConversationsChanged();
        await _app.StartAsync();
        if (_app.Settings.LastVersion != ChatApp.Version)
        {
            if (_app.Settings.LastVersion.Length > 0)
            {
                _app.Inform($"This is AppleCat {ChatApp.Version}. You had {_app.Settings.LastVersion} before");
                if (_app.Preferences.ShowsWhatIsNew && WhatIsNew.Since(_app.Settings.LastVersion) is { Length: > 0 } news)
                {
                    HelpWindow.Show(this, WhatIsNew.Title, HelpPage.OfMarkdown(news), OpenFromPage);
                }
            }

            _app.Settings.LastVersion = ChatApp.Version;
            _app.SaveSoon();
        }

        if (_app.History.Problem is { } trouble)
        {
            Announce("The history can't be used: " + trouble);
        }

        var isNew = !_app.Settings.IsSetUp && _app.Networks.All(n => n.Config.Nick.Length == 0);
        if (isNew)
        {
            // Before anything is connected to, because that needs the nick.
            SetUp();
        }

        if (link is not null)
        {
            OpenLink(link);
        }
        else if (options.HasWishes)
        {
            await _app.FollowAsync(options);
        }
        else if (_app.Current is null && (isNew || _isRestored))
        {
            ShowNetworks();
        }
    }

    /// <summary>Asks what matters most at the start. Leaving it out is fine: it is all in the settings too.</summary>
    private void SetUp()
    {
        var window = new SetupWindow(this, _app);
        _app.Settings.IsSetUp = true;
        if (window.ShowDialog() == true)
        {
            _app.ApplyPreferences();
            AskWindowsForLinks(window.WantsLinks);
        }

        _app.SaveSoon();
    }

    /// <summary>A link to a chat server that was opened in another window.</summary>
    internal void OpenFromElsewhere(string link) => Main.Called(link);

    /// <summary>AppleCat was started again while it was running.</summary>
    public void Called(string text)
    {
        if (_isExiting)
        {
            return;
        }

        if (text == SingleInstance.QuitText)
        {
            _ = ExitAsync();
            return;
        }

        // It isn't about the window, and the user is in another program.
        if (text == IconMenu.Quiet)
        {
            ToggleQuiet();
            return;
        }

        Front.ComeBack();
        if (IconMenu.IsCall(text) || Program.IsPackage(text) || IrcLink.Parse(text) is not null || StartOptions.FromText(text) is not null)
        {
            // Several can come while a dialog is open.
            if (!_toOpen.Contains(text) && _toOpen.Count < 20)
            {
                _toOpen.Enqueue(text);
            }

            _ = Dispatcher.BeginInvoke(OpenWaiting);
        }
    }

    /// <summary>Opens links and packages one after the other, whenever no dialog is in the way.</summary>
    private void OpenWaiting()
    {
        if (Blocking is null && _toOpen.TryDequeue(out var text))
        {
            if (StartOptions.FromText(text) is { } wishes)
            {
                _ = _app.FollowAsync(wishes, isRunning: true);
            }
            else
            {
                Front.OpenLink(text);
            }

            _ = Dispatcher.BeginInvoke(OpenWaiting);
        }
    }

    public void Announce(string text) => _app.Announcer.Answer(text);

    private void ToggleQuiet()
    {
        _app.Quiet.Toggle();
        Announce(_app.Quiet.Text);
    }

    // ---- Layout.

    private void BuildLayout()
    {
        // The frame is only seen, and only for a moment.
        Content = new Grid { Children = { _whole, _flash } };
        _flash.SetResourceReference(Border.BorderBrushProperty, Theme.Accent);
        // Alt and F10 go to the menu bar, as in other programs. Tab passes it by.
        KeyboardNavigation.SetTabNavigation(_menu, KeyboardNavigationMode.None);
        DockPanel.SetDock(_menu, Dock.Top);
        _whole.Children.Add(_menu);
        _bar.SetResourceReference(FontFamilyProperty, SystemFonts.StatusFontFamilyKey);
        _menu.IsKeyboardFocusWithinChanged += (_, _) => ShowMenuBar();
        var sound = new StatusBarItem { Content = _caption };
        DockPanel.SetDock(sound, Dock.Right);
        _bar.Items.Add(sound);
        _bar.Items.Add(new StatusBarItem { Content = _status });
        _bar.Items.Add(new StatusBarItem { Content = _added });
        _bar.Items.Add(new StatusBarItem { Content = _answer });
        AutomationProperties.SetName(_bar, "Status");
        BuildPane();
        BuildAround();
    }

    /// <summary>Puts the parts of a pane under each other, while it is the one that is being made.</summary>
    private void BuildPane()
    {
        var pane = _pane;
        _topic.IsReadOnly = true;
        _topic.TextWrapping = TextWrapping.Wrap;
        pane.Topic.GotKeyboardFocus += (_, _) => FitTopic(pane);
        pane.Topic.LostKeyboardFocus += (_, _) => FitTopic(pane);
        _topic.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _topic.Margin = new Thickness(4);

        var cancel = new FieldButton { Content = "Cancel reply", Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => CancelReply();
        DockPanel.SetDock(cancel, Dock.Right);
        _replyBar.Children.Add(cancel);
        _replyBar.Children.Add(_replyText);
        _typing.SetResourceReference(TextBlock.ForegroundProperty, Theme.Dim);

        void Row(UIElement element, bool fills = false) => pane.Add(element, fills);

        Row(_topic);
        _toUnread.Click += (_, _) =>
        {
            if (_shown?.Buffer is { FirstUnread: { } first })
            {
                GoToLine(first);
            }
        };
        _toLatest.Click += (_, _) => GoToLatest();
        _messages.PlaceChanged += () => In(pane, ShowJumps);
        pane.Marks.Wanted += GoToLine;
        var messages = new Grid
        {
            Children =
            {
                _marks.Beside(),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 24, 8),
                    Children = { _toUnread, _toLatest },
                },
            },
        };
        AddMessageButtons(messages);
        Row(messages, fills: true);
        var above = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { _typing, _formatBar } };
        _typing.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(_formatBar, 1);
        Row(above);
        Row(_replyBar);
        Row(_lookBar);
        Row(BoxRow(pane));
        ListenToPane();
    }

    private void UsePreferences()
    {
        var p = _app.Preferences;
        NumberKeyUses.CheckMore(p);
        KeyChord.ForMoreWindows = p.MoreConversationKeys;
        (KeyChord.ForWindows, KeyChord.ForMessages, KeyChord.ForOther) = (p.ConversationKeys, p.MessageKeys, p.OtherMessageKeys);
        var previous = _keys;
        _keys = new KeyMap(_actions, p.Keys, CommandKeys);
        if (!_keys.All.SequenceEqual(previous.All) || _keys.All.Any(k => _keys.Find(k) != previous.Find(k)))
        {
            BuildMenus();
        }

        if (_main is null)
        {
            Theme.Use(p);
        }

        if (_tabs is not null)
        {
            Show(_tabs, p.ConversationTabs != TabPlace.None);
            DockPanel.SetDock(_tabs, p.ConversationTabs == TabPlace.Bottom ? Dock.Bottom : Dock.Top);
        }

        InEach(UsePanePreferences);

        Topmost = p.StaysOnTop;

        ShowMenuBar();
        LaySides();
        ShowSides();
        _tree?.Redraw();
        _people.Redraw();
        Measure();
        ShowState();
        ShowBar();
        _status.Margin = new Thickness(8, p.IsCompact ? 0 : 2, 8, p.IsCompact ? 0 : 2);
        Theme.SizePart(_people, p.NickListSize);
        if (_tree is not null)
        {
            Theme.SizePart(_tree, p.TreeSize);
        }
    }

    private void UsePanePreferences()
    {
        var p = _app.Preferences;
        _messages.Preferences = p;
        _marks.Use(p);
        foreach (var person in _shown?.People ?? [])
        {
            person.Reword();
        }

        _box.CheckSpelling(p, System.IO.Path.Combine(_folder, "words.lex"));
        NameFormatBar();
        ShowLook();
        ShowTopic();
        FitTopic(_pane);
        _box.UseLines(p.BoxLinesAtLeast, p.BoxLines);
        ShowNick();
        _topic.Margin = new Thickness(p.IsCompact ? 1 : 4);
        Theme.SizePart(_box, p.BoxSize);
    }

    /// <summary>Says how many letters fit across the messages, for what is shown in columns.</summary>
    private void Measure()
    {
        if (_messages.ActualWidth > 0 && Front == this)
        {
            _app.ListWidth = _messages.LettersAcross(_app.Wording.Time(DateTimeOffset.Now));
        }
    }

    private readonly HashSet<ChatNetwork> _pictures = [];

    /// <summary>A picture or color changed. A channel can bring hundreds at once.</summary>
    internal void OnPictureCame(ChatNetwork network)
    {
        lock (_pictures)
        {
            if (_pictures.Add(network) && _pictures.Count == 1)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, DrawPictures);
            }
        }
    }

    private void DrawPictures()
    {
        ChatNetwork[] networks;
        lock (_pictures)
        {
            networks = [.. _pictures];
            _pictures.Clear();
        }

        _tree?.Redraw();
        _tabs?.Redraw();
        if (_shown is { } shown && networks.Contains(shown.Network))
        {
            _people.Redraw();
        }

        _panes.FindAll(p => p.Shown is { } at && networks.Contains(at.Network)).ForEach(p => p.Messages.Redraw());
    }

    private void OnThemeChanged()
    {
        _app.IsSystemDark = Theme.IsWindowsDark();
        Theme.Size(_whole);
        _tree?.Redraw();
        _tabs?.Redraw();
        _people.Redraw();
        _panes.ForEach(p =>
        {
            p.Messages.Redraw();
            p.Marks.InvalidateVisual();
        });
    }

    // ---- What is shown.

    private void ShowConversation(Conversation? next, bool isQuiet = false)
    {
        if (_shown is { } old)
        {
            old.PropertyChanged -= OnConversationChanged;
            _shownNetwork!.PropertyChanged -= OnNetworkChanged;
        }

        _shown = next;
        if (_main is null && _pane == _active)
        {
            _app.Splits.Put(next);
        }

        if (next is not null)
        {
            next.PropertyChanged += OnConversationChanged;
            _shownNetwork = next.Network;
            _shownNetwork.PropertyChanged += OnNetworkChanged;
        }

        _box.Show(next);
        if (next?.Buffer is not { } buffer || _messages.Conversation != buffer)
        {
            _pane.OnMessage?.Hide();
            _messages.Show(next?.Buffer);
            _marks.Show(next?.Buffer);
        }

        ShowTopic();
        ShowTyping();
        ShowReply();
        ShowNick();
        if (_pane == _active)
        {
            ShowOpen(isQuiet);
        }
    }

    private void OnConversationChanged(object? sender, PropertyChangedEventArgs e) =>
        _panes.FindAll(p => p.Shown == sender).ForEach(p => In(p, () => OnShownChanged(e)));

    private void OnShownChanged(PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(Conversation.Topic):
                ShowTopic();
                break;
            case nameof(Conversation.TypingText):
                ShowTyping();
                break;
            case nameof(Conversation.TalkName):
                _pane.NameBox();
                break;
            case nameof(Conversation.ReplyingTo):
                ShowReply();
                break;
            case nameof(Conversation.Network):
                // A window of the user's now works with another network.
                _shownNetwork!.PropertyChanged -= OnNetworkChanged;
                _shownNetwork = _shown!.Network;
                _shownNetwork.PropertyChanged += OnNetworkChanged;
                ShowState();
                break;
            case nameof(Conversation.Name) or nameof(Conversation.IsIn):
                _messages.ShowName();
                NamePanes();
                ShowState();
                if (_main is not null && e.PropertyName == nameof(Conversation.Name))
                {
                    _app.Rename(_place, _shown!);
                }

                break;
        }
    }

    private void OnNetworkChanged(object? sender, PropertyChangedEventArgs e)
    {
        ShowState();
        _panes.FindAll(p => p.Shown?.Network == sender).ForEach(p => In(p, ShowNick));
    }

    /// <summary>Shows or hides a part. Focus in one that goes away moves to the message box, or it would be nowhere.</summary>
    private void Show(FrameworkElement part, bool isShown)
    {
        var hadFocus = !isShown && part.IsKeyboardFocusWithin;
        part.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;
        if (hadFocus)
        {
            _box.Focus();
        }
    }

    private void ShowTopic()
    {
        _topic.Text = Irc.Text.FormattedText.Strip(_shown?.Topic ?? "");
        _topic.FlowDirection = Fields.DirectionOf(_topic.Text);
        Show(_topic, _app.Preferences.ShowsTopic && _topic.Text.Length > 0);
    }

    private void ShowTyping()
    {
        // Its line stays when it is empty, so that the messages don't jump. Hidden, it isn't read as a blank.
        var text = _shown?.TypingText is { Length: > 0 } known ? known : null;
        _typing.Text = text ?? " ";
        _typing.Visibility = text is null ? Visibility.Hidden : Visibility.Visible;
    }

    private void ShowReply()
    {
        var line = _shown?.ReplyingTo;
        Show(_replyBar, line is not null);
        _replyText.Text = line is null ? "" : $"Replying to {line.Sender}: {Wording.Shorten(line.ShownPlainText)}";
        _pane.NameBox();
    }

    private void ShowState()
    {
        if (_pane != _active)
        {
            return;
        }

        Title = _shown is null ? "AppleCat"
            : _shown.IsTalk ? $"{_shown.Title}{(_shown.IsPart ? $" in {_shown.Buffer.Title}" : "")}, {_shown.Network.Title} - AppleCat" : $"{_shown.Title}{(_shown.Kind == ConversationKind.Server ? " status" : "")} - AppleCat";
        _status.Text = string.Join(". ", [_shown is null ? "Not connected" : Wording.StateOf(_shown.Network), .. _app.Quiet.IsOn ? (string[])[_app.Quiet.Text] : []]);
        _added.Text = string.Join(". ", _app.Extensions.StatusTexts);
        _added.ToolTip = _added.Text.Length > 0 ? _added.Text : null;
        ShowBar();
    }

    // ---- Moving around.

    /// <summary>Goes to the next network, at what was open there last, and says which one it is.</summary>
    private void GoToNetwork(int step)
    {
        if (_app.NeighborNetwork(step) is { } there)
        {
            Go(there, said: there.Kind == ConversationKind.Server ? null : $"{there.Network.SpokenName}, {there.Spoken}");
        }
        else
        {
            Announce("No other server is open");
        }
    }

    private void Go(Conversation? conversation, bool focusesBox = false, string? said = null)
    {
        if (conversation is null)
        {
            return;
        }

        conversation = conversation.Talk;
        if (focusesBox)
        {
            // In the pane that has it, or a screen reader would read where the user was too.
            (PaneOf(conversation) ?? _active).Box.Focus();
        }

        if (conversation != _app.Current)
        {
            // Taken before it is opened, which marks it as read.
            Main._arriving = said ?? SpokenOf(conversation);
            Main._unread = UnreadOf(conversation.Buffer);
            _app.Current = conversation;

            // A window that shows it already didn't take it, and it isn't for the next one.
            Main._arriving = null;
            if (focusesBox && Front == this)
            {
                // There can have been no room to see it before.
                _box.Focus();
            }

            if (Front is var front && front != this && !front.IsActive)
            {
                front.ComeBack();
                front._box.Focus();
            }
        }
    }

    private void MoveArea(int step)
    {
        var areas = new List<(FrameworkElement Area, Action Focus)>();
        if (_tree is not null && WantsTree)
        {
            areas.Add((_tree, () => BringOut(_tree, _tree.FocusSelected)));
        }

        if (_tabs is { IsVisible: true })
        {
            areas.Add((_tabs, _tabs.FocusRow));
        }

        foreach (var pane in _panes.Where(p => p == _active || p.IsVisible))
        {
            if (pane.Topic.IsVisible)
            {
                areas.Add((pane.Topic, () => pane.Topic.Focus()));
            }

            areas.Add((pane.Messages, pane.Messages.FocusRow));
            areas.Add((pane.Box, () => pane.Box.Focus()));
        }

        if (WantsPeople)
        {
            areas.Add((_people, () => BringOut(_people, _people.FocusRow)));
        }

        var at = areas.FindIndex(a => a.Area.IsKeyboardFocusWithin);
        areas[at < 0 ? areas.FindIndex(a => a.Area == _box) : (at + step + areas.Count) % areas.Count].Focus();
    }

    internal bool IsDraggingBuffer { get; set; }

    internal void OnKeys(KeyEventArgs e, bool hasAlt)
    {
        if (e.Handled || (IsDraggingBuffer && e.Key == Key.Escape) || KeyChord.From(e) is not { } keys || keys.Modifiers.HasFlag(ModifierKeys.Alt) != hasAlt || _menu.IsKeyboardFocusWithin)
        {
            return;
        }

        if (_begun.Length > 0)
        {
            // The next key of a shortcut of several, whatever it does by itself.
            e.Handled = true;
            GoOn(keys);
        }
        else if (keys.ByNumber is not null && (IsStart(keys.ToString()) || Press(keys.ToString())))
        {
            // What the user put on these keys goes before the numbers.
            e.Handled = true;
            if (IsStart(keys.ToString()))
            {
                Begin(keys.ToString());
            }
        }
        else if (keys.WindowNumber is > 0 and var number)
        {
            e.Handled = true;
            if (_app.Numbered.ElementAtOrDefault(number - 1) is { } wanted)
            {
                if (wanted == _shown?.Buffer)
                {
                    _app.Announcer.Arrived(wanted.Spoken);
                }

                Go(wanted);
            }
            else
            {
                Announce("There is no buffer " + number);
            }
        }
        else if (keys.MessageNumber is > 0 and var back)
        {
            e.Handled = true;
            if (_shown is null || e.IsRepeat)
            {
                // A key held down isn't one that is pressed again.
                return;
            }

            // Windows' own time for a double click, which people who need longer have set.
            var quickly = TimeSpan.FromMilliseconds(Math.Max(500, Outside.DoubleClickTime()));
            var (line, presses) = _recent.Ask(_shown, back, keys.IsOther, quickly);
            if (line is null)
            {
                Announce("No message");
            }
            else
            {
                Do(_app.Preferences.ActionFor(keys.IsOther, presses), line);
            }
        }
        else if (keys is { Key: Key.C, Modifiers: ModifierKeys.Control } && _messages.IsKeyboardFocusWithin && _messages.Selected is { } selected)
        {
            e.Handled = true;
            CopySelected(selected);
        }
        else if (keys is { Key: Key.Escape, Modifiers: ModifierKeys.None })
        {
            e.Handled = true;
            if (_box.IsKeyboardFocusWithin && _box.HideSuggestions())
            {
                // One thing at a time: a reply is still there.
            }
            else if (_box.IsKeyboardFocusWithin && _shown?.ReplyingTo is not null)
            {
                CancelReply();
            }
            else
            {
                _box.Focus();
                if (_shown is not null)
                {
                    Finding.Unmark(_shown);
                }
            }
        }
        else if (IsStart(keys.ToString()))
        {
            e.Handled = true;
            Begin(keys.ToString());
        }
        else
        {
            e.Handled = Press(keys.ToString());
        }
    }

    /// <summary>The first keys of a shortcut of several, such as Ctrl+K of Ctrl+K, C, or empty.</summary>
    private string _begun = "";

    private bool IsStart(string keys) => _keys.All.Concat(CommandKeys).Any(k => Shortcuts.IsStart(keys, k));

    private void Begin(string keys)
    {
        _begun = keys;
        Announce(KeyText.Shown(keys) + ", next key");
    }

    private void GoOn(KeyChord keys)
    {
        var all = $"{_begun}, {keys}";
        if (keys is { Key: Key.Escape, Modifiers: ModifierKeys.None })
        {
            _begun = "";
            Announce("Canceled");
        }
        else if (IsStart(all))
        {
            Begin(all);
        }
        else
        {
            _begun = "";
            if (!Press(all))
            {
                Announce(KeyText.Shown(all) + " isn't a shortcut");
            }
        }
    }

    /// <summary>Does what is on these keys. False when nothing is.</summary>
    private bool Press(string keys)
    {
        if ((_keys.Find(keys) ?? _keys.PadZoom(keys)) is { } action)
        {
            if (action.CanRun())
            {
                action.Run();
            }
            else
            {
                Announce($"{action.Name}: not available");
            }

            return true;
        }

        if (_shown is null || !_app.Preferences.CommandKeys.TryGetValue(keys, out var command))
        {
            return false;
        }

        _ = Commands.KeyedAsync(_app, _shown, command);
        return true;
    }

    // ---- Other windows.

    private void ShowText(string title, string text, bool startsAtEnd = false) =>
        new TextWindow(this, title, text, startsAtEnd) { ShowActivated = IsActive }.Separate(this).Show();

    private void OnWindowAsked(WindowRequest request, Conversation conversation, string text)
    {
        switch (request)
        {
            case WindowRequest.Help:
                ShowCommands();
                break;
            case WindowRequest.Search:
                ShowSearch(conversation, text);
                break;
            case WindowRequest.ChannelList:
                new ChannelListWindow(this, _app, conversation.Network, text).Show();
                break;
            case WindowRequest.Browse:
                Outside.Browse(_app, text, OpenLink);
                break;
            case WindowRequest.Copy:
                Clipboards.Copy(_app, text, text.Split('\n') is { Length: > 1 } lines ? $"Copied {lines.Length} lines" : "Copied " + text);
                break;
            case WindowRequest.View:
                if (RecentMessages.At(conversation, int.Parse(text, System.Globalization.CultureInfo.InvariantCulture)) is { } viewed)
                {
                    View(viewed);
                }

                break;
            case WindowRequest.DebugReport:
                TextWindow.ForReport(this, _app).Separate(this).Show();
                break;
            case WindowRequest.Settings:
                // Not while the command that asked for it is still running.
                Dispatcher.BeginInvoke(() => ChangeSettings(text));
                break;
        }
    }

    private void ShowSearch(Conversation conversation, string text)
    {
        var window = new SearchWindow(this, _app, conversation, text);
        window.Opened += async found =>
        {
            var words = window.Words;
            if (await GoToFoundAsync(found, window) is { } hit)
            {
                // F3 goes on from there.
                Finding.Start(hit.Where, words, hit.Line);
            }
        };
        window.Show();
    }

    /// <summary>Closes the window that it was found in, and goes to it.</summary>
    private Task<(Conversation Where, ChatLine Line)?> GoToFoundAsync(FoundLine found, Window window) => GoToFoundAsync(found, line =>
    {
        window.Close();
        Front.ComeBack();
        Front.GoToLine(line);
    });

    internal async Task<(Conversation Where, ChatLine Line)?> GoToFoundAsync(FoundLine found, Action<ChatLine> show)
    {
        if (await _app.OpenAsync(found, _app.Ask()) is not { } hit)
        {
            Announce("That message isn't in the history any more");
            return null;
        }

        if (!hit.Went)
        {
            return null;
        }

        show(hit.Line);
        return (hit.Where, hit.Line);
    }

    /// <summary>Shows every mention or link, and says so when there is none.</summary>
    private async Task ShowFoundAsync(bool isLinks)
    {
        var window = await FoundWindow.MakeAsync(this, _app, _shown, isLinks);
        if (window.IsEmpty && (!isLinks || _shown?.IsTalk != true))
        {
            Announce(isLinks ? "No links" : "No mentions");
            window.Close();
            return;
        }

        window.Opened += found => _ = GoToFoundAsync(found, window);
        window.LinkOpened += link => OpenTarget(link.Target, null);
        window.Show();
    }

    private async Task ShowBookmarksAsync()
    {
        var window = new BookmarksWindow(this, _app);
        await window.LoadAsync();
        if (window.IsEmpty)
        {
            Announce("No bookmarks. The menu of a message can add one");
            window.Close();
            return;
        }

        window.Opened += found => _ = GoToFoundAsync(found, window);
        window.Show();
    }

    private void AddBookmark(ChatLine line) => Announce(_app.Bookmarks.Add(_shown!, line) ?? "Bookmarked");

    private async Task FindTheirsAsync(ChatLine line)
    {
        if (await _app.Finding.SamePersonAsync(_shown!, line, isNewer: false) is { } problem)
        {
            Announce(problem);
        }
    }

    /// <summary>Goes on to the next older or newer message with the same words, or asks for words first.</summary>
    private async Task FindAgainAsync(bool isNewer)
    {
        var shown = _shown!;
        if (!Finding.HasStarted(shown))
        {
            if (AskWindow.For(this, $"Find in {shown.Title}", "_Words") is not { } words || words.Trim().Length == 0)
            {
                return;
            }

            Finding.Start(shown, words.Trim());
            isNewer = false;
        }

        if (await _app.Finding.AgainAsync(shown, isNewer) is { } problem)
        {
            Announce(problem);
        }
    }

    private async void AskAboutCertificates()
    {
        // Only while the user is here: a question that takes focus must not come out of nowhere.
        if (_isAsking || !Front.IsActive)
        {
            return;
        }

        _isAsking = true;
        try
        {
            while (_questions.TryDequeue(out var question))
            {
                var (network, certificate) = question;
                if (!_app.Networks.Contains(network) || network.IsConnected)
                {
                    continue;
                }

                if (network.Config.AcceptedCertificates.Contains(certificate.Fingerprint))
                {
                    // Trusted meanwhile, with another network at the same place.
                    if (network.State == ConnectionState.Disconnected)
                    {
                        await network.ConnectAsync();
                    }

                    continue;
                }

                if (new CertificateWindow(Front, network.Title, certificate.Problems, certificate.Subject, certificate.Fingerprint).ShowDialog() == true)
                {
                    await network.AcceptCertificateAsync(certificate.Fingerprint);
                }
            }
        }
        finally
        {
            _isAsking = false;
        }
    }

    // ---- Coming and going.

    /// <summary>Takes the icon out of the notification area.</summary>
    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitched;
        NetworkChange.NetworkAddressChanged -= OnAddressChanged;
        _updater?.Dispose();
        if (_main is null)
        {
            HelpFile.Close();
        }

        _outside?.Dispose();
    }

    // After sleep, or on another network, connections can be dead without anything saying so.

    private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            CheckSoon();
        }
    }

    private void OnSessionSwitched(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
        {
            Dispatcher.BeginInvoke(() => _app.ComputerLocked(e.Reason == SessionSwitchReason.SessionLock));
        }
    }

    private void OnAddressChanged(object? sender, EventArgs e) => CheckSoon();

    /// <summary>Windows tells of several changes in a row, and the network needs a moment, so it is once for all of them.</summary>
    private void CheckSoon() => Dispatcher.BeginInvoke(() =>
    {
        _check.Stop();
        _check.Start();
    });

    internal void AfterDialog()
    {
        _app.HasDialog = false;
        _app.LookedAgain();
    }

    private Task? _exit;

    internal static bool MayLeave(ChatApp app, Func<string, bool> ask)
    {
        foreach (var upload in app.Uploads.UnsavedTexts)
        {
            if (app.Uploads.UnsavedTexts.Contains(upload) && !ask($"A long text for {upload.Where.TalkName} is still on its way. It is lost if AppleCat closes now. Close anyway?"))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool MayLeave(Window owner, ChatApp app) => MayLeave(app,
        text => ChoiceWindow.Agrees(owner, text, "AppleCat", "_Exit anyway"))
        && ScriptEditor.MayClose();

    /// <summary>Exits unless the user stays for an upload or changes to a script.</summary>
    private Task ExitAsync() => _exit is not null || MayLeave(this, _app) ? LeaveOnceAsync() : Task.CompletedTask;

    private Task LeaveOnceAsync() => _exit ??= LeaveAsync();

    internal static bool TrySignOut(string? temporary, Action<string> tellWindows, Action leave)
    {
        var failed = ScriptEditor.KeepAll(signingOut: true, temporary);
        if (failed.Count > 0)
        {
            tellWindows($"Save your changes to {string.Join(", ", failed)} before signing out. AppleCat couldn't keep them.");
            return false;
        }

        tellWindows("Saving your messages and settings");
        leave();
        return true;
    }

    private bool _stayed;

    /// <summary>Windows can't take the time to ask about each script before it signs out.</summary>
    public bool EndWithWindows()
    {
        var window = new WindowInteropHelper(this).Handle;
        if (_stayed)
        {
            Native.ShutdownBlockReasonDestroy(window);
        }

        _stayed = !TrySignOut(null, text => Native.ShutdownBlockReasonCreate(window, text), LeaveWithWindows);
        if (!_stayed)
        {
            Native.ShutdownBlockReasonDestroy(window);
        }

        return !_stayed;
    }

    private void LeaveWithWindows()
    {
        _app.LeavingLimit = TimeSpan.FromSeconds(2);
        var frame = new DispatcherFrame();

        LeaveOnceAsync().ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        var limit = new DispatcherTimer(TimeSpan.FromSeconds(4), DispatcherPriority.Send, (_, _) => frame.Continue = false, Dispatcher);
        Dispatcher.PushFrame(frame);
        limit.Stop();
    }

    private bool _isKeptAwake;

    /// <summary>Asks Windows not to go to sleep by itself, or that it may again. The screen can go off all the same.</summary>
    private void StayAwake(bool isWanted)
    {
        // It gives 0 when it couldn't, and then it is tried again.
        if (_isKeptAwake != isWanted && Native.SetThreadExecutionState(isWanted ? Native.Continuous | Native.NeedsSystem : Native.Continuous) != 0)
        {
            _isKeptAwake = isWanted;
        }
    }

    private static partial class Native
    {
        public const uint Continuous = 0x80000000;
        public const uint NeedsSystem = 1;

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial uint SetThreadExecutionState(uint state);

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool ShutdownBlockReasonCreate(nint window, string reason);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool ShutdownBlockReasonDestroy(nint window);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool IsWindowEnabled(nint window);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial bool SetForegroundWindow(nint window);

        [LibraryImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        public static partial nint GetLastActivePopup(nint owner);
    }

    private async Task LeaveAsync()
    {
        _isExiting = true;
        try
        {
            Exiting?.Invoke();
            KeepPlaces();
            ScriptEditor.KeepAll();
            CloseSeparate();
            _clock.Stop();
            foreach (var window in All.ToList())
            {
                window.Hide();
            }

            // Let a portable copy finish replacing the old files or putting them back.
            await CopyFinished;

            // Saying goodbye takes a moment, but a server that doesn't answer isn't waited for.
            await _app.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        }
#pragma warning disable CA1031 // Whatever goes wrong, a program without a window must not stay behind.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
        }

        try
        {
            // Last, as a sound device that hangs holds this up. The icon beside the clock goes too.
            Dispose();
        }
#pragma warning disable CA1031 // As above.
        catch (Exception e)
#pragma warning restore CA1031
        {
            ErrorLog.Write(e);
        }

        Application.Current.Shutdown();
    }
}
