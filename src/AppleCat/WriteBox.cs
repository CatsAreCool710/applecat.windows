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
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Irc.Session;

namespace AppleCat;

/// <summary>
/// Where messages are written. Enter sends and Shift+Enter starts a new line. Up and Down go
/// through what was sent before, from the first and last line. Each conversation keeps its own text.
/// </summary>
internal sealed class WriteBox : FieldText
{
    private readonly ChatApp _app;
    private readonly DispatcherTimer _pause = new() { Interval = TimeSpan.FromSeconds(5) };
    private Conversation? _conversation;
    private Completion? _completion;
    private bool _isSettingText;
    private int _back;
    private readonly Dictionary<int, string> _changed = [];
    private TypingState _told = TypingState.Done;
    private readonly Suggestions _suggestions;

    internal Suggestions Choices => _suggestions;

    public WriteBox(ChatApp app)
    {
        _app = app;
        _suggestions = new Suggestions(app, this);
        _suggestions.Clicked += index => Use(index);
        LostKeyboardFocus += (_, _) => _suggestions.Hide();
        AutomationProperties.SetName(this, "Message");
        AcceptsReturn = true;
        AcceptsTab = false;
        TextWrapping = TextWrapping.Wrap;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        DataObject.AddPastingHandler(this, OnPaste);
        AllowDrop = true;
        _pause.Tick += (_, _) => Tell(TypingState.Paused);
    }

    /// <summary>A command was sent a moment ago, so what is answered now is most likely about it.</summary>
    public bool WasCommanded => _commandedAt is { } at && Environment.TickCount64 - at < 15_000;

    private long? _commandedAt;

    /// <summary>How many lines it has while it is empty, and how many it grows to.</summary>
    public void UseLines(int least, int most)
    {
        // In this order, as it may never be more than the most.
        MinLines = 1;
        MaxLines = Math.Max(least, most);
        MinLines = least;
    }

    /// <summary>Hands over what is written here, to be saved.</summary>
    public void KeepDraft()
    {
        if (_conversation is { } here)
        {
            (here.Draft, here.IsDraftTyped) = (Text, !IsPasted);
        }
    }

    /// <summary>Something is about to be sent.</summary>
    public event Action? Sending;

    /// <summary>Something was sent.</summary>
    public event Action? Sent;

    public void Show(Conversation? conversation)
    {
        var isSameBuffer = conversation is not null && conversation != _conversation && conversation.Buffer == _conversation?.Buffer;
        if (!isSameBuffer)
        {
            KeepDraft();
        }

        if (_conversation is not null)
        {
            Tell(TypingState.Done);
        }

        if (isSameBuffer)
        {
            // Another channel to type to, with the same messages above. What is written goes there then.
            (_conversation!.Draft, _conversation) = ("", conversation);
            if (conversation!.Draft.Length > 0)
            {
                Append(conversation.Draft);
                conversation.Draft = "";
            }

            TakeWaiting();
            return;
        }

        _conversation = conversation;
        _back = 0;
        _changed.Clear();
        SetText(conversation?.Draft ?? "");
        _pasted = conversation is { IsDraftTyped: false } && IsCommand(Text) ? (NameIn(Text), 0) : null;
        _emptied = null;
        TakeWaiting();

        // Undo must not bring back what was written to someone else.
        IsUndoEnabled = false;
        IsUndoEnabled = true;
    }

    internal void TakeWaiting()
    {
        if (_conversation?.TakeWaiting() is { Length: > 0 } text)
        {
            Append(text);
        }
    }

    private void Append(string text)
    {
        var (start, length) = (SelectionStart, SelectionLength);
        var moves = start == Text.Length;
        var before = Text;
        SetText(before + (before.Length == 0 || char.IsWhiteSpace(before[^1]) ? "" : " ") + text);
        if (!moves)
        {
            Select(start, length);
        }

        if (before.Trim().Length == 0 && IsCommand(Text))
        {
            _pasted = (NameIn(Text), _back);
        }
    }

    // Remove just the space added by Append. The next text can have spaces of its own.
    internal static string After(string text, string original)
    {
        var start = original.Length;
        if (!char.IsWhiteSpace(original[^1]) && start < text.Length && text[start] == ' ')
        {
            start++;
        }

        return text[start..];
    }

    internal void TakeOut(string original)
    {
        if (Text.StartsWith(original, StringComparison.Ordinal))
        {
            SetText(After(Text, original));
            _pasted = IsCommand(Text) ? (NameIn(Text), _back) : null;
        }
    }

    /// <summary>Puts text at the caret, or in place of what is selected, just as it is.</summary>
    public void Insert(string text)
    {
        SelectedText = text;
        CaretIndex = SelectionStart + SelectionLength;
    }

    /// <summary>Puts nicks at the caret, with spaces around them where they are needed, and a colon after them at the start.</summary>
    public void Mention(string text)
    {
        var start = SelectionStart;
        var before = Text[..start];
        var after = Text[(start + SelectionLength)..];
        if (before.Length == 0)
        {
            text += _app.Preferences.NickSuffix;
        }
        else if (before.Length > 0 && !char.IsWhiteSpace(before[^1]))
        {
            text = " " + text;
        }

        if (!after.StartsWith(' '))
        {
            text += " ";
        }

        Text = before + text + after;
        CaretIndex = start + text.Length;
    }

    /// <summary>Takes focus and goes on with what was typed elsewhere, as if it had been typed here.</summary>
    public void GoOnWith(string text)
    {
        Focus();
        Insert(text);
    }

    /// <summary>How the next letter would appear, even just after an opening or closing code.</summary>
    internal void SayFormatting()
    {
        const char Letter = '\ufffc';
        var said = Wording.DescribeFormatting(Text[..CaretIndex] + Letter);
        var style = said[(said.LastIndexOf(Letter) + 1)..].Trim();
        _app.Announcer.Answer(style.Length == 0 ? "Plain text" : style);
    }

    /// <summary>Puts a formatting code at the caret, or around what is selected.</summary>
    public void Format(char code, string name, string value = "")
    {
        var (start, selected) = (SelectionStart, SelectedText);

        // Two bold codes leave the style alone and keep a number or comma out of the color code.
        string Apart(ReadOnlySpan<char> next) => value.Length > 0 && !next.IsEmpty && (char.IsAsciiHexDigit(next[0]) || next[0] == ',') ? "\u0002\u0002" : "";

        // The same code again ends it, unless the one for plain text did that before. A color is chosen anew each time.
        var before = Text[..start];
        var isEnd = value.Length == 0 && Toggles.Contains(code, StringComparison.Ordinal);
        var isOff = isEnd && selected.Length == 0 && before[(before.LastIndexOf('\u000f') + 1)..].Count(l => l == code) % 2 == 1;
        if (isEnd && selected.Length > 2 && selected[0] == code && selected[^1] == code)
        {
            isOff = true;
            SelectedText = selected[1..^1];
            CaretIndex = start + selected.Length - 2;
        }
        else if (selected.Length > 0)
        {
            // A color ends with its code alone, and the others with the same code again.
            var wrapped = code + value + Apart(selected) + selected + code + Apart(Text.AsSpan(start + selected.Length));
            SelectedText = wrapped;
            CaretIndex = start + wrapped.Length;
        }
        else
        {
            var opening = code + value + Apart(Text.AsSpan(start));
            SelectedText = opening;
            CaretIndex = start + opening.Length;
        }

        Focus();
        _app.Announcer.Answer(isOff ? name + " off" : name);
    }

    /// <summary>Bold, fixed width, reversed, italic, struck through and underlined.</summary>
    private const string Toggles = "\u0002\u0011\u0016\u001d\u001e\u001f";

    public void CheckSpelling(Preferences preferences, string file)
    {
        SpellCheck.IsEnabled = preferences.ChecksSpelling;
        try
        {
            Language = System.Windows.Markup.XmlLanguage.GetLanguage(preferences.SpellingLanguage.Length > 0
                ? preferences.SpellingLanguage : System.Globalization.CultureInfo.CurrentUICulture.IetfLanguageTag);
        }
        catch (ArgumentException)
        {
            _app.Announcer.Answer($"There is no spelling language {preferences.SpellingLanguage}");
        }

        var words = string.Join("\r\n", preferences.SpellingWords);
        if (words == _words)
        {
            return;
        }

        _words = words;
        try
        {
            SpellCheck.CustomDictionaries.Clear();
            System.IO.File.WriteAllText(file, words, System.Text.Encoding.Unicode);
            SpellCheck.CustomDictionaries.Add(new Uri(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            ErrorLog.Write(e);
        }
    }

    internal void AddWord(string word)
    {
        var words = _app.Preferences.SpellingWords;
        if (!words.Contains(word, StringComparer.OrdinalIgnoreCase))
        {
            words.Add(word);
            _app.ApplyPreferences();
        }

        _app.Announcer.Answer($"Added {word} to the dictionary");
    }

    private string _words = "";

    // Files and pictures can be pasted and dropped here. As that is easily done by mistake, and
    // anyone with the link can see them, it asks first.

    private void OnPaste(object sender, DataObjectPastingEventArgs e)
    {
        var data = e.SourceDataObject;
        if (data.GetData(DataFormats.UnicodeText) is string text)
        {
            NotePaste(text);
        }

        if (data.GetDataPresent(DataFormats.FileDrop) && data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.CancelCommand();
            Offer(files);
        }
        else if (!data.GetDataPresent(DataFormats.UnicodeText) && data.GetDataPresent(DataFormats.Bitmap)
            && data.GetData(DataFormats.Bitmap) is System.Windows.Media.Imaging.BitmapSource picture)
        {
            e.CancelCommand();
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(picture) } };
            var content = new System.IO.MemoryStream();
            encoder.Save(content);
            content.Position = 0;
            if (_conversation is { } where)
            {
                Dispatcher.BeginInvoke(() => OfferPictureAsync(where, content, Ask));
            }
            else
            {
                content.Dispose();
            }
        }
    }

    // A text box otherwise only lets text in. Pasting asks this first too.
    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }

        base.OnPreviewDragOver(e);
    }

    protected override void OnPreviewDrop(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            e.Handled = true;
            Offer(files);
        }

        base.OnPreviewDrop(e);
    }

    /// <summary>Asks whether to send files that were pasted, or dropped on the window.</summary>
    public void Offer(string[] files)
    {
        if (_conversation is { } where)
        {
            Dispatcher.BeginInvoke(() => OfferAsync(where, files, true, Ask));
        }
    }

    internal Task OfferAsync(Conversation where, string[] files, bool dropped, Func<string, string?, string?> ask)
    {
        var uploads = new List<Task>();
        var plain = new List<string>();
        foreach (var file in files.Where(System.IO.File.Exists))
        {
            if (MimeMapping.MimeUtility.GetMimeMapping(file).StartsWith("image/", StringComparison.Ordinal))
            {
                if (MaySend(where, System.IO.Path.GetFileName(file), true, ask) is { } description)
                {
                    uploads.Add(_app.Uploads.SendFileAsync(where, file, description));
                }
            }
            else
            {
                plain.Add(file);
            }
        }

        // Choosing it says that it should go, but not that others can see it all the same.
        if (plain.Count > 0 && ((!dropped && !Uploads.IsEncryptedChat(where)) || MaySend(where, FileQuestion.NameOf(plain), false, ask) is not null))
        {
            uploads.AddRange(plain.Select(file => _app.Uploads.SendFileAsync(where, file)));
        }

        return Task.WhenAll(uploads);
    }

    internal async Task OfferPictureAsync(Conversation where, System.IO.Stream content, Func<string, string?, string?> ask)
    {
        if (MaySend(where, $"the picture, {Uploads.Size(content.Length)},", true, ask) is { } description)
        {
            await _app.Uploads.SendAsync(where, content, "picture.png", description);
        }
        else
        {
            await content.DisposeAsync();
        }
    }

    internal static PictureQuestionWindow PictureQuestion(Window owner, string question, string label) => new(owner, question, label);

    internal string? Ask(string question, string? label)
    {
        var owner = Window.GetWindow(this)!;
        if (label is not null)
        {
            var window = PictureQuestion(owner, question, label);
            return window.ShowDialog() == true ? window.Description : null;
        }

        return FileQuestion.Ask(owner, question) ? "" : null;
    }

    private string? MaySend(Conversation conversation, string what, bool picture, Func<string, string?, string?> ask)
    {
        if (!conversation.Network.CanSendFiles)
        {
            _app.Announcer.Answer(conversation.Network.IsConnected ? "This server doesn't support file uploads" : "Not connected");
            return null;
        }

        var answer = ask(FileQuestion.TextFor(conversation, what), picture ? "_Description, for people who can't see it (optional)" : null);
        if (answer is not null && conversation.IsClosed)
        {
            _app.Announcer.Answer($"Not sent. {conversation.Title} was closed");
            return null;
        }

        return answer;
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        FlowDirection = Fields.DirectionOf(Text);
        if (_isSettingText)
        {
            return;
        }

        // A command that is written from its first letter on is a new one, but Undo brings back what was there.
        if (Text.Length <= 1)
        {
            (_pasted, _emptied) = (null, _pasted ?? _emptied);
        }
        else if (e.UndoAction is UndoAction.Undo or UndoAction.Redo)
        {
            _pasted ??= _emptied;
        }

        _completion = null;
        var isTyped = e.Changes.Count == 1 && e.Changes.First() is { AddedLength: 1, RemovedLength: 0 };
        if (isTyped && _app.Preferences.WritesEmoji && _conversation is { } here && !Commands.HasSecret(_app, here, Text)
            && Emoji.Finish(Text, CaretIndex, _app.Preferences.SkinTone) is { } finished)
        {
            SetText(finished.Text);
            CaretIndex = finished.Caret;
            _app.Announcer.Answer(finished.Emoji.Name);
        }

        _suggestions.Show(_app.Preferences.ShowsSuggestions && _conversation is not null && IsKeyboardFocused && e.Changes.Count == 1
            ? Completion.Suggest(_conversation, Text, CaretIndex) : null);
        var isCommand = Commands.IsCommand(Text, _app.Preferences);
        Tell(Text.Length == 0 || isCommand ? TypingState.Done : TypingState.Active);
    }

    /// <summary>Puts the suggestions away. False when there were none.</summary>
    public bool HideSuggestions() => _suggestions.Hide();

    /// <summary>Page up or Page down was pressed here, to scroll the messages.</summary>
    public event Action<int>? PageWanted;

    private static bool Did(Action what)
    {
        what();
        return true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled)
        {
            return;
        }

        var keys = e.KeyboardDevice.Modifiers;
        e.Handled = (e.Key, keys) switch
        {
            (Key.Enter, ModifierKeys.None) when _suggestions is { IsOpen: true, Chosen: >= 0 and var chosen } => Use(chosen),
            (Key.Enter, ModifierKeys.None) when _suggestions.IsOpen && _app.Preferences.EnterTakesSuggestion && IsUnfinished() => Use(0),
            (Key.Enter, ModifierKeys.None) when _app.Preferences.SendsOnEnter => Send(),
            (Key.Enter, ModifierKeys.Control) when !_app.Preferences.SendsOnEnter => Send(),
            (Key.PageUp or Key.PageDown, ModifierKeys.None) when _app.Preferences.PagesFromBox && PageWanted is { } page => Did(() => page(e.Key == Key.PageUp ? -1 : 1)),
            (Key.Tab, ModifierKeys.None) when _suggestions.IsOpen => Use(Math.Max(0, _suggestions.Chosen)),
            (Key.Up, ModifierKeys.None) when _suggestions.IsOpen => _suggestions.Move(-1),
            (Key.Down, ModifierKeys.None) when _suggestions.IsOpen => _suggestions.Move(1),
            (Key.Tab, ModifierKeys.None) => Complete(1),
            (Key.Tab, ModifierKeys.Shift) => _completion is not null && Complete(-1),
            (Key.Up, ModifierKeys.None) => CaretLine() <= 0 && GoBack(1),
            (Key.Down, ModifierKeys.None) => CaretLine() >= LineCount - 1 && GoBack(-1),
            _ => false,
        };
        if (e is { Handled: true, Key: Key.Tab })
        {
            TypedKeys.Tell(this, '\t');
        }
    }

    private int CaretLine() => GetLineIndexFromCharacterIndex(CaretIndex);

    private void SetText(string text)
    {
        _isSettingText = true;
        Text = text;
        CaretIndex = text.Length;
        _isSettingText = false;
        _completion = null;
        _suggestions.Hide();
    }

    internal Func<string, int?>? AskBeforeSending { get; set; }

    protected override void FillMenu(ContextMenu menu)
    {
        base.FillMenu(menu);
        menu.Items.Add(new Separator());
        menu.Items.Add(ChatWindow.Item("Send _message", () => Send()));
    }

    internal bool Send()
    {
        if (_conversation is not { } conversation)
        {
            _app.Announcer.Answer("Connect to a network first");
            if (IsCommand(Text))
            {
                // As anywhere else, it leaves the box, and Up brings it back.
                _nowhere = Commands.HasSecret(Text) ? null : Text;
                SetText("");
            }

            return true;
        }

        var text = Text;
        if (text.Trim().Length == 0)
        {
            return true;
        }

        if (IsPasted && _app.Preferences.AsksAboutPastedCommands)
        {
            switch (AskBeforeSending is { } ask ? ask("Pasted command") : ChoiceWindow.For(Window.GetWindow(this)!, "Pasted command", "You pasted this _command", Wording.Shorten(text, 300), "_Run it", "_Send it as a message"))
            {
                case 0:
                    break;
                case 1:
                    text = text[0] == '/' ? "/" + text : "/say " + text;
                    break;
                default:
                    return true;
            }
        }

        if (PasteGuard.Asks(conversation, text) is { } count)
        {
            if (PasteGuard.Usual(conversation, text) is not { } choice)
            {
                var choices = PasteGuard.Choices(conversation, text);
                var question = PasteGuard.Question(conversation, text, count);
                var answer = AskBeforeSending is { } ask ? ask(question) : PickWindow.For(Window.GetWindow(this)!, question, "_How", [.. choices.Select(c => c.Text)]);
                if (answer is not { } picked)
                {
                    return true;
                }

                choice = choices[picked].Choice;
            }

            if (choice is PasteChoice.Upload or PasteChoice.Site)
            {
                (_pasted, _emptied) = (null, null);
                _ = UploadAsync(conversation, text, choice);
                return true;
            }

            text = choice == PasteChoice.InOneLine ? Uploads.JoinLines(text) : text;
        }

        (_pasted, _emptied) = (null, null);
        _ = SendAsync(conversation, text);
        return true;
    }

    /// <summary>
    /// The name of a command that was pasted, which nobody typed, and in which line of what can be gone
    /// back to. What is pasted or written after that name doesn't change it.
    /// </summary>
    private (string Command, int Line)? _pasted;

    /// <summary>The same for one that was deleted.</summary>
    private (string Command, int Line)? _emptied;

    /// <summary>Whether the command that is here now is one that was pasted.</summary>
    internal bool IsPasted => _pasted is { } its && its.Line == _back && IsCommand(Text) && NameIn(Text).Equals(its.Command, StringComparison.OrdinalIgnoreCase);

    /// <summary>The command that was typed while there was no network at all, for Up.</summary>
    private string? _nowhere;

    private static string NameIn(string text) => text.TrimStart().Split((char[]?)null, 2)[0];

    /// <summary>Text is about to be pasted in place of what is selected.</summary>
    internal void NotePaste(string text)
    {
        var before = Text[..SelectionStart];
        var after = Text[(SelectionStart + SelectionLength)..];
        var whole = before + text + after;
        if (IsCommand(whole) && (IsPasted || before.Trim().Length == 0))
        {
            _pasted = (NameIn(whole), _back);
        }
        else if (before.Length + after.Length == 0)
        {
            _pasted = null;
        }
    }

    /// <summary>Uploads keeps the text until it arrives. Put it back on failure.</summary>
    internal Task UploadAsync(Conversation conversation, string text, PasteChoice where) => UploadAsync(conversation, text,
        () => where == PasteChoice.Site ? _app.Uploads.PasteAsync(conversation, text) : _app.Uploads.SendTextAsync(conversation, text));

    internal async Task UploadAsync(Conversation conversation, string text, Func<Task<bool>> send)
    {
        if (_conversation == conversation)
        {
            SetText("");
        }

        var sent = false;
        try
        {
            sent = await send();
        }
        finally
        {
            if (!sent)
            {
                PutBack(conversation, text);
            }
        }
    }

    private void PutBack(Conversation conversation, string text)
    {
        if (_conversation == conversation && Text.Length == 0)
        {
            SetText(text);
        }
        else if (_conversation != conversation && !conversation.IsClosed && conversation.Draft.Length == 0)
        {
            conversation.Draft = text;
        }
        else
        {
            // Something else was begun there meanwhile.
            _app.KeepUnsent(conversation, text);
        }
    }

    private async Task SendAsync(Conversation conversation, string text)
    {
        var replyTo = conversation.ReplyingTo;

        // Gone at once, so that what is typed next isn't mixed with it. While a question was
        // open, another conversation can have come up, and its text stays.
        if (_conversation == conversation)
        {
            SetText("");
            _back = 0;
            _changed.Clear();
        }
        else
        {
            conversation.Draft = "";
        }

        _pause.Stop();
        _told = TypingState.Done; // The message itself says so.
        _app.WasSent(conversation, text);
        _commandedAt = IsCommand(text) ? Environment.TickCount64 : null;
        if (_commandedAt is null)
        {
            Program.Watch?.Doing("sending", conversation.Kind);
        }
        else
        {
            Program.Watch?.Doing("command", conversation.Kind);
        }

        var isDone = false;
        Sending?.Invoke();
        try
        {
            isDone = await Commands.TypedAsync(_app, conversation, text, replyTo);
        }
        finally
        {
            // A message that couldn't be sent comes back, unless something else is there by now. A
            // command doesn't: what was wrong is told, and Up brings it back to be mended.
            isDone |= IsCommand(text);
            if (!isDone && _conversation == conversation && Text.Length == 0)
            {
                SetText(text);
            }
            else if (!isDone && _conversation != conversation && conversation.Draft.Length == 0)
            {
                conversation.Draft = text;
            }
        }

        if (isDone)
        {
            if (conversation.ReplyingTo == replyTo && !IsCommand(text))
            {
                conversation.ReplyingTo = null;
            }

            Sent?.Invoke();
        }
    }

    private bool IsCommand(string text) => Commands.IsCommand(text, _app.Preferences);

    /// <summary>Puts other text here, for a script.</summary>
    public void Put(string text) => SetText(text);

    /// <summary>Whether the first suggestion is more than what is there already. If it isn't, Enter can only mean sending.</summary>
    private bool IsUnfinished()
    {
        if (_suggestions.Shown is not { } shown)
        {
            return false;
        }

        shown.Choose(0);
        return shown.Text.TrimEnd() != Text.TrimEnd();
    }

    /// <summary>Puts a suggestion in. Tab goes on to the next from there.</summary>
    private bool Use(int index)
    {
        if (_suggestions.Shown is not { } shown)
        {
            return false;
        }

        shown.Choose(index);
        SetText(shown.Text);
        CaretIndex = shown.Caret;
        (_completion, _noMatchAt) = (shown, null);
        _app.Announcer.Answer(shown.Chosen);
        return true;
    }

    /// <summary>What was typed, and where, when Tab last found nothing or nothing more.</summary>
    private (string Text, int Caret)? _noMatchAt;

    private bool Complete(int step)
    {
        if (!_app.Preferences.TabCompletes || _conversation is null || SelectionLength > 0)
        {
            return false;
        }

        var here = (Text, CaretIndex);
        if (_noMatchAt == here)
        {
            // The user knows, and wants to leave.
            (_noMatchAt, _completion) = (null, null);
            return false;
        }

        // Going on with the last one only counts while the caret is still where that put it.
        var known = _completion is { } last && last.Text == Text && last.Caret == CaretIndex ? last : null;
        var wasFinished = known is not null;
        if (known is null)
        {
            known = Completion.Start(_conversation, Text, CaretIndex);
        }
        else if (known.Count == 1)
        {
            // After the only choice comes what follows it, such as the topic after /topic.
            known = known.HasNext ? Completion.Start(_conversation, Text, CaretIndex) : null;
        }

        if (known is null)
        {
            // Nothing to finish. After a word, or what Tab finished, that is said once, and the next Tab goes on as it always does.
            _completion = null;
            if (step < 0 || CaretIndex == 0 || (!wasFinished && char.IsWhiteSpace(Text[CaretIndex - 1])))
            {
                return false;
            }

            _noMatchAt = here;
            _app.Announcer.Answer(wasFinished ? "No more matches" : "No match");
            return true;
        }

        known.Move(step);
        SetText(known.Text);
        CaretIndex = known.Caret;
        (_completion, _noMatchAt) = (known, null);
        _app.Announcer.Answer(known.Chosen);
        return true;
    }

    private bool GoBack(int step)
    {
        if (_conversation is null && step == 1 && _nowhere is { } last && Text != last)
        {
            SetText(last);
            return true;
        }

        if (_conversation is null || _app.SentFrom(_conversation) is not { Count: > 0 } sent || _back + step < 0 || _back + step > sent.Count)
        {
            return false;
        }

        // What was changed on the way is still there on the way back.
        _changed[_back] = Text;
        _back += step;
        SetText(_changed.GetValueOrDefault(_back) ?? (_back == 0 ? "" : sent[^_back]));
        if (Text.Contains('\n', StringComparison.Ordinal))
        {
            // Screen readers read the line that the caret is on by themselves, but only that one.
            _app.Announcer.Answer(Text);
        }

        return true;
    }

    private void Tell(TypingState state)
    {
        _pause.Stop();
        if (state == TypingState.Active)
        {
            _pause.Start();
        }

        // The library keeps "typing" from going out too often.
        if (_conversation is not { } conversation || (state == _told && state != TypingState.Active)
            || (state == TypingState.Paused && _told == TypingState.Done))
        {
            return;
        }

        _told = state;
        _ = conversation.Network.TypingAsync(conversation, state);
    }
}
