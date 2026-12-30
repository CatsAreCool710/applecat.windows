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

using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AppleCat.Core;
using AppleCat.Core.Extensions;

namespace AppleCat;

/// <summary>Changes a script, checks it and loads it again. Tab leaves the text, as everywhere else.</summary>
internal sealed class ScriptEditor : Dialog
{
    private static readonly List<ScriptEditor> _open = [];

    private readonly ChatApp _app;
    private readonly string _name;
    private readonly string _path;
    private readonly FieldText _text = new()
    {
        AcceptsReturn = true,
        FontFamily = MessageList.FixedFont,
        FlowDirection = FlowDirection.LeftToRight,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        MinHeight = 200,
    };

    private readonly TextBox _state;
    private readonly TextBlock _place = new() { Margin = new Thickness(8, 0, 8, 0) };

    /// <summary>The text as it is in the file, and when that was written.</summary>
    private string _saved = "";
    private DateTime _writtenAt;
    private string _ending = "\n";
    private string _sought = "";
    private bool _isDone;

    private ScriptDraft _draft = null!;
    private bool _unreadable;

    /// <summary>What Problems says about a draft that couldn't be written, until one can be.</summary>
    private string? _told;

    /// <summary>The text that the user lets go of when AppleCat closes.</summary>
    private string? _givenUp;

    /// <summary>Keep the changes after a pause, or while typing goes on, at least every ten seconds.</summary>
    private readonly DispatcherTimer _pause = new();
    private long? _began;

    private readonly Func<MessageBoxResult>? _answerBeforeClosing;

    internal Action<string>? WriteDraft { get; set; }

    public ScriptEditor(Window? owner, ChatApp app, string name, Func<MessageBoxResult>? answerBeforeClosing = null, Func<string, bool>? openDraft = null)
        : base(owner, $"Edit {name}", canResize: true)
    {
        Size(820, 640);
        _answerBeforeClosing = answerBeforeClosing;
        (_app, _name, _path) = (app, name, app.Extensions.ScriptPath(name));
        var notes = Read(owner, openDraft);
        var state = new Form();
        _state = state.AddText("_Problems", "None", hasLines: true);
        _state.IsReadOnly = true;
        _state.TextWrapping = TextWrapping.Wrap;
        _state.MinLines = 2;
        AutomationProperties.SetName(_text, "Script");
        var label = new FieldLabel { Content = "Sc_ript:", Target = _text, Margin = new Thickness(8, 8, 8, 0), Padding = new Thickness(0, 0, 0, 2) };
        _text.Margin = new Thickness(8, 0, 8, 4);
        Fill(
            Stack(label, _text, new StackPanel { Children = { _place, state } }),
            Tip(MakeButton("_Save", () => Save()), "Ctrl+S"),
            Tip(MakeButton("Save and _load", () => SaveAndLoad()), "F5"),
            Tip(MakeButton("_Go to line…", GoToLine), "Ctrl+G"),
            Tip(MakeButton("_Find…", Find), "Ctrl+F, and F3 for the next one"),
            MakeButton("Close", Close, isCancel: true));
        _text.PreviewKeyDown += OnTextKey;
        _text.SelectionChanged += (_, _) => ShowPlace();
        _pause.Tick += (_, _) => KeepWhileTyping();
        _text.TextChanged += (_, _) =>
        {
            _began ??= _app.Clock.GetTimestamp();
            var left = TimeSpan.FromSeconds(10) - _app.Clock.GetElapsedTime(_began.Value);
            if (left <= TimeSpan.Zero)
            {
                KeepWhileTyping();
                return;
            }

            _pause.Stop();
            _pause.Interval = left < TimeSpan.FromSeconds(2) ? left : TimeSpan.FromSeconds(2);
            _pause.Start();
        };
        ShowPlace();
        if (app.Catalog.Find(name, isPlugin: false) is not null)
        {
            notes.Add("There is a script of this name on AppleCat's site. Updates leave your changes alone unless you say so, and then your files are kept");
        }

        if (notes.Count > 0)
        {
            _state.Text = string.Join(Environment.NewLine, notes);
        }

        _open.Add(this);
        Closed += (_, _) =>
        {
            _pause.Stop();
            _open.Remove(this);
        };
        Loaded += (_, _) => _text.Focus();
    }

    private bool IsChanged => _text.Text.ReplaceLineEndings("\n") != _saved;

    internal TextBox Text => _text;

    internal string State => _state.Text;

    public static ScriptEditor? Editing(ChatApp app, string name) =>
        _open.Find(e => e._app == app && e._name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Opens a script, or brings its window up when it is open already.</summary>
    public static void Open(Window owner, ChatApp app, string name)
    {
        if (Editing(app, name) is { } open)
        {
            BringUp(open);
            return;
        }

        new ScriptEditor(owner, app, name).Show();
    }

    private static bool _isAsking;

    /// <summary>
    /// Whether AppleCat may close: what isn't saved is kept for the next time, and only when that
    /// can't be done the user is asked. What they let go of isn't asked about again.
    /// </summary>
    public static bool MayClose() => MayClose(UnkeptWindow.Ask);

    internal static bool MayClose(Func<ScriptEditor, string, string, UnkeptAnswer> ask)
    {
        // Exit can be chosen again while the question is open.
        if (_isAsking)
        {
            return false;
        }

        _isAsking = true;
        try
        {
            foreach (var editor in _open.ToList())
            {
                while (editor._text.Text != editor._givenUp && editor.Keep() is { } problem)
                {
                    switch (ask(editor, editor._name, problem))
                    {
                        case UnkeptAnswer.Close:
                            editor._givenUp = editor._text.Text;
                            break;
                        case UnkeptAnswer.Stay:
                            return false;
                        default:
                            break;
                    }
                }
            }

            return true;
        }
        finally
        {
            _isAsking = false;
        }
    }

    /// <summary>What couldn't be kept. When signing out we have one more place to try.</summary>
    public static List<string> KeepAll(bool signingOut = false, string? temporary = null)
    {
        List<string> failed = [];
        foreach (var editor in _open)
        {
            if (!editor._isDone && editor.Keep() is not null && !(signingOut && editor.KeepElsewhere(temporary)))
            {
                failed.Add(editor._name);
            }
        }

        // On an ordinary exit the user has already answered what to do with changes that can't be kept.
        // On signing out they may stay, in which case every editor must still ask before closing.
        if (!signingOut || failed.Count == 0)
        {
            foreach (var editor in _open)
            {
                editor._isDone = true;
            }
        }

        return failed;
    }

    // A different place for each data folder, as for the name of the running copy of AppleCat.
    private static string OtherFolder(ChatApp app, string? temporary)
    {
        var name = Path.TrimEndingDirectorySeparator(Path.GetFullPath(app.DataFolder)).ToUpperInvariant();
        var id = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name));
        return Path.Combine(temporary ?? Path.GetTempPath(), "AppleCat-scripts-" + Convert.ToHexString(id, 0, 8));
    }

    private bool KeepElsewhere(string? temporary)
    {
        try
        {
            var folder = Directory.CreateDirectory(OtherFolder(_app, temporary));
            var file = Path.Combine(folder.FullName, $"{_name}-{Guid.NewGuid():N}.txt");
            File.WriteAllText(file + ".new", WithEndings());
            File.Move(file + ".new", file);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e.ToString());
            return false;
        }
    }

    public static string? KeptAtSignOut(ChatApp app, string? temporary = null)
    {
        try
        {
            var folder = OtherFolder(app, temporary);
            if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.txt").Any())
            {
                return $"When you signed out, AppleCat couldn't keep your changes beside the scripts. Move the copies you want to keep out of this temporary folder before Windows clears it:\n\n{folder}";
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e.ToString());
        }

        return null;
    }

    /// <summary>
    /// Keeps what isn't saved, in case AppleCat or the computer stops. Without changes there is nothing
    /// to keep. Returns what is wrong, or null.
    /// </summary>
    internal string? Keep()
    {
        _pause.Stop();
        _began = null;
        if (!IsChanged)
        {
            Forget();
            return null;
        }

        try
        {
            (WriteDraft ?? _draft.Keep)(WithEndings());
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e.ToString());
            return e.Message;
        }
    }

    /// <summary>The same after a pause in typing. That it doesn't work is told once, and not at every pause.</summary>
    internal void KeepWhileTyping()
    {
        var problem = Keep();
        if (problem is not null && _told is null)
        {
            _state.Text = _told = $"Your unsaved changes can't be kept in case AppleCat stops: {problem}";
            _app.Announcer.Hint(_told);
        }
        else if (problem is null && _told is not null)
        {
            // Something else can be there by now.
            _state.Text = _state.Text == _told ? "None" : _state.Text;
            _told = null;
        }
    }

    private static Button Tip(Button button, string keys)
    {
        button.ToolTip = keys;
        return button;
    }

    private string WithEndings() => _text.Text.ReplaceLineEndings(_ending);

    private List<string> Read(Window? owner, Func<string, bool>? openDraft)
    {
        List<string> notes = [];
        string script;
        try
        {
            script = File.ReadAllText(_path);
            _writtenAt = File.GetLastWriteTimeUtc(_path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            script = "";
            _unreadable = true;
            notes.Add($"The script couldn't be read: {e.Message}");
        }

        _draft = new ScriptDraft(_path, script);
        if (_draft.State == DraftState.Unreadable)
        {
            notes.Add($"The changes from last time couldn't be read: {_draft.Problem.TrimEnd('.')}. They are still in {_draft.FileName}");
        }
        else if (_draft.State == DraftState.ScriptChanged && !_unreadable)
        {
            var question = $"{_name} changed since you wrote this. Open what you wrote, or the newer script? What you wrote stays until you save the newer one.";
            if (!(openDraft?.Invoke(question) ?? new DraftChoiceWindow(owner, question).ShowDialog() == true))
            {
                _draft.StartFromCurrent();
            }
        }

        if (_draft.Text is { } previous)
        {
            notes.Add("This has the changes from last time, which weren't saved");
            if (_unreadable)
            {
                // Without the script to compare it to, keep this copy even on closing without changes.
                script = previous;
                _draft.StartFromCurrent();
            }

            _text.Text = previous;
        }
        else
        {
            _text.Text = script;
        }

        _ending = script.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        _saved = script.ReplaceLineEndings("\n");

        // Undo would go back to an empty text.
        (_text.IsUndoEnabled, _text.CaretIndex) = (false, 0);
        _text.IsUndoEnabled = true;
        return notes;
    }

    // ---- Saving.

    /// <summary>Saves it, and says what is wrong with it. It is saved all the same, to go on with later.</summary>
    internal bool Save(bool isQuiet = false)
    {
        if (_unreadable || (File.Exists(_path) && File.GetLastWriteTimeUtc(_path) != _writtenAt))
        {
            var why = _unreadable ? $"AppleCat couldn't read {_name} when you opened it." : $"Another program changed {_name} since you opened it.";
            if (!ChoiceWindow.Agrees(this, $"{why} Replace it with what you have here?", Title, "_Replace"))
            {
                return false;
            }
        }

        var text = WithEndings();
        if (_app.Extensions.Save(_name, text) is { } problem)
        {
            _state.Text = problem;
            MessageBox.Show(this, problem, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        (_saved, _writtenAt, _told) = (text.ReplaceLineEndings("\n"), File.GetLastWriteTimeUtc(_path), null);
        _pause.Stop();
        _began = null;
        _unreadable = false;
        Forget(_draft.ForgetDeclined);
        Forget(_draft.Forget);
        _draft = new ScriptDraft(_path, text);
        // A copy that was unreadable before the save may be readable now. It isn't this editor's.
        _draft.StartFromCurrent();
        if (ExtensionList.FindMistake(_saved) is { } mistake)
        {
            _state.Text = $"Line {mistake.Line}, column {mistake.Column}: {mistake.What}";
            _app.Announcer.Answer($"Saved. {_state.Text}");
            GoTo(mistake.Line, mistake.Column);
            return false;
        }

        _state.Text = "None";
        if (!isQuiet)
        {
            _app.Announcer.Answer("Saved");
        }

        return true;
    }

    internal void SaveAndLoad()
    {
        if (!Save(isQuiet: true))
        {
            return;
        }

        if (_app.Extensions.Load(_name, isPlugin: false) is { } problem)
        {
            _state.Text = problem;
            _app.Announcer.Answer($"Saved, and not loaded. {problem}");
        }
        else
        {
            _app.Announcer.Answer(_app.Extensions.Greeting(_name));
        }
    }

    private void Forget() => Forget(_draft.Forget);

    private static void Forget(Action forget)
    {
        try
        {
            forget();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(e.ToString());
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_isDone)
        {
            return;
        }

        if (!IsChanged)
        {
            // Changes that were undone since the last pause are in the draft still.
            Forget();
            return;
        }

        switch (_answerBeforeClosing?.Invoke() ?? ChoiceWindow.Ask(this, $"Save the changes to {_name}?", Title, "_Save", "_Discard"))
        {
            case MessageBoxResult.Yes:
                // With a mistake in it, it is saved and closes. Only when it couldn't be saved it stays.
                _ = Save(isQuiet: true);
                e.Cancel = IsChanged;
                break;
            case MessageBoxResult.No:
                Forget();
                break;
            default:
                e.Cancel = true;
                break;
        }
    }

    // ---- Moving around.

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        Action? run = (e.Key, e.KeyboardDevice.Modifiers) switch
        {
            (Key.S, ModifierKeys.Control) => () => Save(),
            (Key.F5, ModifierKeys.None) => SaveAndLoad,
            (Key.G, ModifierKeys.Control) => GoToLine,
            (Key.F, ModifierKeys.Control) => Find,
            (Key.F3, ModifierKeys.None) => () => FindNext(1),
            (Key.F3, ModifierKeys.Shift) => () => FindNext(-1),
            _ => null,
        };
        if (run is not null)
        {
            e.Handled = true;
            run();
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>A new line begins as far in as the one before.</summary>
    private void OnTextKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyboardDevice.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var text = _text.Text;
        var at = _text.SelectionStart;
        var start = text.LastIndexOf('\n', Math.Max(0, at - 1), Math.Max(0, at - 1) + (text.Length > 0 ? 1 : 0)) + 1;
        var end = start;
        while (end < at && text[end] is ' ' or '\t')
        {
            end++;
        }

        if (end > start)
        {
            e.Handled = true;
            _text.SelectedText = Environment.NewLine + text[start..end];
            _text.Select(_text.SelectionStart + _text.SelectionLength, 0);
        }
    }

    /// <summary>The line and column of the caret, which start at 1.</summary>
    internal (int Line, int Column) Place()
    {
        var before = _text.Text.AsSpan(0, _text.CaretIndex);
        return (before.Count('\n') + 1, before.Length - before.LastIndexOf('\n'));
    }

    private void ShowPlace()
    {
        var (line, column) = Place();
        _place.Text = $"Line {line}, column {column}";
    }

    internal void GoTo(int line, int column = 1)
    {
        var text = _text.Text;
        var at = 0;
        for (var i = 1; i < line && text.IndexOf('\n', at) is >= 0 and var end; i++)
        {
            at = end + 1;
        }

        var length = text.AsSpan(at).IndexOfAny('\r', '\n');
        _text.Focus();
        _text.Select(at + Math.Min(column - 1, length < 0 ? text.Length - at : length), 0);
        if (_text.IsLoaded && _text.GetLineIndexFromCharacterIndex(_text.CaretIndex) is >= 0 and var shown)
        {
            _text.ScrollToLine(shown);
        }
    }

    private void GoToLine()
    {
        var last = _text.Text.AsSpan().Count('\n') + 1;
        static int? Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out var number) && number > 0 ? number : null;
        if (FieldsWindow.For(this, "Go to line", null, new Field($"_Line (1 to {last})", $"{Place().Line}") { WhyNot = t => Number(t) is null ? "Type a number" : null }) is [var typed])
        {
            GoTo(Math.Min(Number(typed)!.Value, last));
        }
    }

    private void Find()
    {
        var selected = _text.SelectedText;
        if (FieldsWindow.For(this, "Find in the script", null, new Field("Find _what", selected.Length is > 0 and < 100 && !selected.Contains('\n', StringComparison.Ordinal) ? selected : _sought) { WhyNot = Field.Needed }) is [var text])
        {
            _sought = text;
            FindNext(1);
        }
    }

    /// <summary>Goes to the next place with the text, and from the last on to the first.</summary>
    internal void FindNext(int step)
    {
        if (_sought.Length == 0)
        {
            Find();
            return;
        }

        const StringComparison How = StringComparison.CurrentCultureIgnoreCase;
        var text = _text.Text;
        var start = _text.SelectionStart;
        var at = step > 0 ? text.IndexOf(_sought, Math.Min(text.Length, start + _text.SelectionLength), How)
            : start == 0 ? -1 : text.LastIndexOf(_sought, start - 1, How);
        at = at >= 0 ? at : step > 0 ? text.IndexOf(_sought, How) : text.LastIndexOf(_sought, How);
        if (at < 0)
        {
            _app.Announcer.Answer($"{_sought} not found");
            return;
        }

        _text.Focus();
        _text.Select(at, _sought.Length);
        var line = Place().Line;
        _app.Announcer.Answer($"Line {line}: {text.Split('\n')[line - 1].Trim()}");
    }
}

/// <summary>The script on disk is the first choice, and what Escape takes. Both copies stay until the user saves.</summary>
internal sealed class DraftChoiceWindow : Dialog
{
    internal DraftChoiceWindow(Window? owner, string question) : base(owner, "Open script")
    {
        var form = new Form();
        form.AddNote(question);
        var newer = MakeButton("_Newer script", () => DialogResult = false, isDefault: true, isCancel: true);
        AutomationProperties.SetHelpText(newer, question);
        Fill(form, newer, MakeButton("_What I wrote", () => DialogResult = true));
        FocusManager.SetFocusedElement(this, newer);
        Loaded += (_, _) => newer.Focus();
    }
}

/// <summary>What to do about changes that can't be kept when AppleCat closes.</summary>
internal enum UnkeptAnswer
{
    Stay,
    TryAgain,
    Close,
}

/// <summary>Asks before AppleCat closes and changes to a script are lost.</summary>
internal sealed class UnkeptWindow : Dialog
{
    private UnkeptAnswer _answer = UnkeptAnswer.Stay;

    internal UnkeptWindow(Window? owner, string name, string problem)
        : base(owner, $"Changes to {name} can't be kept")
    {
        var form = new Form();
        var box = form.AddText("_What is wrong",
            $"You haven't saved your changes to {name}, and AppleCat can't keep them for the next time: {problem}\n\nTry again, close AppleCat anyway and lose the changes to {name}, or stay to save them or copy them somewhere else.",
            hasLines: true);
        box.IsReadOnly = true;
        box.TextWrapping = TextWrapping.Wrap;
        Fill(
            form,
            MakeButton("_Try again", () => Choose(UnkeptAnswer.TryAgain)),
            MakeButton("_Close and lose the changes", () => Choose(UnkeptAnswer.Close)),
            MakeButton("_Stay", () => { }, isCancel: true));
        Loaded += (_, _) => box.Focus();
    }

    private void Choose(UnkeptAnswer answer)
    {
        _answer = answer;
        DialogResult = true;
    }

    public static UnkeptAnswer Ask(ScriptEditor editor, string name, string problem)
    {
        // Whoever stays is where the changes are.
        BringUp(editor);
        var window = new UnkeptWindow(editor, name, problem);
        window.ShowDialog();
        return window._answer;
    }
}
