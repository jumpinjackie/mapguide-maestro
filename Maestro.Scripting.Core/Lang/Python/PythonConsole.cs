#region Disclaimer / License

// Copyright (C) 2012, Jackie Ng
// https://github.com/jumpinjackie/mapguide-maestro
//
// Original code from SharpDevelop 3.2.1 licensed under the same terms (LGPL 2.1)
// Copyright 2002-2010 by
//
//  AlphaSierraPapa, Christoph Wille
//  Vordernberger Strasse 27/8
//  A-8700 Leoben
//  Austria
//
//  email: office@alphasierrapapa.com
//  court of jurisdiction: Landesgericht Leoben
//
//
// This library is free software; you can redistribute it and/or
// modify it under the terms of the GNU Lesser General Public
// License as published by the Free Software Foundation; either
// version 2.1 of the License, or (at your option) any later version.
//
// This library is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// Lesser General Public License for more details.
//
// You should have received a copy of the GNU Lesser General Public
// License along with this library; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA  02110-1301  USA
//

#endregion Disclaimer / License

using ICSharpCode.TextEditor.Document;
using Maestro.Editors.Common;
using Microsoft.Scripting.Hosting;
using Microsoft.Scripting.Hosting.Shell;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Maestro.Scripting.Core.Lang.Python
{
    public class PythonConsole : IConsole, IDisposable, IMemberProvider
    {
        readonly ITextEditor _textEditor;
        readonly CommandLineHistory _commandLineHistory = new CommandLineHistory();

        private int lineReceivedEventIndex = 0; // The index into the waitHandles array where the lineReceivedEvent is stored.
        private ManualResetEvent _inputLineReceivedEvent = new ManualResetEvent(false);
        private ManualResetEvent _lineReceivedEvent = new ManualResetEvent(false);
        private ManualResetEvent _disposedEvent = new ManualResetEvent(false);
        private WaitHandle[] _waitHandles;
        private int _promptLength;
        private List<string> _previousLines = new List<string>();
        private CommandLine _commandLine;
        private string? _inputLine;
        private bool bHostAppInitialized = false;

        public CommandLine CommandLine => this._commandLine;

        private IConsoleLineHook _hook;
        readonly object _hostApp;

        public PythonConsole(ITextEditor textEditor, CommandLine commandLine, IConsoleLineHook hook, object hostApp)
        {
            _hook = hook;
            _hostApp = hostApp;
            _waitHandles = new WaitHandle[] { _lineReceivedEvent, _disposedEvent };

            _commandLine = commandLine;
            _textEditor = textEditor;

            _textEditor.KeyPress += ProcessKeyPress;
            _textEditor.DialogKeyPress += ProcessDialogKeyPress;
            _textEditor.IndentStyle = IndentStyle.None;
        }

        ~PythonConsole()
        {
            Dispose(false);
        }

        private void Dispose(bool disposing)
        {
            if (disposing)
            {
                _textEditor.KeyPress -= ProcessKeyPress;
                _textEditor.DialogKeyPress -= ProcessDialogKeyPress;

                _disposedEvent.Set();
                _disposedEvent.Dispose();

                _inputLineReceivedEvent.Dispose();

                _lineReceivedEvent.Dispose();
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public TextWriter Output
        {
            get
            {
                Debug.WriteLine("PythonConsole.Output get"); //NOXLATE
                return null;
            }
            set
            {
                Debug.WriteLine("PythonConsole.Output set"); //NOXLATE
            }
        }

        public TextWriter ErrorOutput
        {
            get
            {
                Debug.WriteLine("PythonConsole.ErrorOutput get"); //NOXLATE
                return null;
            }
            set
            {
                Debug.WriteLine("PythonConsole.ErrorOutput get"); //NOXLATE
            }
        }

        /// <summary>
        /// Gets the member names of the specified item.
        /// </summary>
        public IList<string> GetMemberNames(string name) => _commandLine.GetMemberNames(name);

        public IList<string> GetGlobals(string name) => _commandLine.GetGlobals(name);

        /// <summary>
        /// Gets the names defined in the console namespace (e.g. functions and classes loaded by
        /// Run File, or names created by earlier console input) that start with the specified prefix.
        /// </summary>
        public IList<string> GetConsoleGlobals(string prefix)
        {
            var globals = new List<string>();
            var scope = _commandLine.ScriptScope;
            if (scope == null)
                return globals;

            foreach (string name in scope.GetVariableNames())
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                    globals.Add(name);
            }
            globals.Sort(StringComparer.Ordinal);
            return globals;
        }

        /// <inheritdoc/>
        public string GetGlobalDoc(string name)
        {
            try
            {
                var scope = _commandLine.ScriptScope;
                if (scope == null)
                    return string.Empty;

                if (!IsValidMemberAccessExpression(name) || name.IndexOf('.') >= 0)
                    return string.Empty;

                if (!scope.ContainsVariable(name))
                    return string.Empty;

                var value = scope.GetVariable(name);
                if (value == null)
                    return string.Empty;

                return DescribeMember(scope.Engine.CreateOperations(), value);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <inheritdoc/>
        public string GetMemberDoc(string name, string memberName)
        {
            try
            {
                var scope = _commandLine.ScriptScope;
                if (scope == null)
                    return string.Empty;

                var engine = scope.Engine;
                var ops = engine.CreateOperations();

                // Only allow plain identifiers and attribute access (e.g. "os" or "sys.path")
                // to avoid executing arbitrary code with side effects
                if (!IsValidMemberAccessExpression(name))
                    return string.Empty;

                // Evaluate the parent object in the current scope
                var obj = engine.Execute(name, scope);
                if (obj == null)
                    return string.Empty;

                // Get the specific member
                if (!ops.TryGetMember(obj, memberName, out object? member) || member == null)
                    return string.Empty;

                return DescribeMember(ops, member);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string DescribeMember(ObjectOperations ops, object member)
        {
            // Collect call signatures (for functions/methods/constructors)
            var signatures = ops.GetCallSignatures(member);

            // Prefer .NET XML documentation (has summary + parameter descriptions),
            // fall back to the DLR's built-in documentation if XML docs are unavailable
            var doc = XmlDocHelper.GetFullMemberDoc(member)
                   ?? ops.GetDocumentation(member)
                   ?? string.Empty;

            if (signatures != null && signatures.Count > 0)
            {
                string sigText = string.Join(Environment.NewLine, signatures);
                if (!string.IsNullOrEmpty(doc))
                    return sigText + Environment.NewLine + Environment.NewLine + doc;
                return sigText;
            }

            return doc;
        }

        /// <summary>
        /// Returns true if <paramref name="expression"/> is a safe Python identifier or dotted
        /// attribute access chain (e.g. "os" or "sys.path"), which ensures no arbitrary code
        /// with side effects is executed during member documentation lookup.
        /// </summary>
        private static bool IsValidMemberAccessExpression(string expression)
        {
            if (string.IsNullOrEmpty(expression))
                return false;

            // Match one or more Python identifiers separated by dots
            return System.Text.RegularExpressions.Regex.IsMatch(
                expression,
                @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$"); //NOXLATE
        }

        /// <summary>
        /// Returns the next line typed in by the console user. If no line is available this method
        /// will block.
        /// </summary>
        string? IConsole.ReadLine(int autoIndentSize)
        {
            Debug.WriteLine("PythonConsole.ReadLine(): autoIndentSize: " + autoIndentSize); //NOXLATE
            string indent = String.Empty;
            if (autoIndentSize > 0)
            {
                indent = String.Empty.PadLeft(autoIndentSize);
                Write(indent, Style.Prompt);
            }

            var line = ReadLineFromTextEditor();
            if (line != null)
            {
                Debug.WriteLine("ReadLine: " + indent + line); //NOXLATE
                return indent + line;
            }
            return null;
        }

        /// <summary>
        /// Writes text to the console.
        /// </summary>
        public void Write(string text, Style style)
        {
            Debug.WriteLine("PythonConsole.Write(text, style): " + text); //NOXLATE
            if (style == Style.Error)
                _textEditor.Write(text, Color.Red, Color.White);
            else if (style == Style.Warning)
                _textEditor.Write(text, Color.Yellow, Color.Black);
            else
                _textEditor.Write(text);

            if (style == Style.Prompt)
            {
                _promptLength = text.Length;
                _textEditor.MakeCurrentContentReadOnly();
            }

            //HACK: This seems to be the safest point which to inject our Host Application
            if (!bHostAppInitialized && this._commandLine.ScriptScope != null)
            {
                this._commandLine.ScriptScope.SetVariable(ScriptGlobals.HostApp, _hostApp);
                bHostAppInitialized = true;
            }
        }

        /// <summary>
        /// Writes text followed by a newline to the console.
        /// </summary>
        public void WriteLine(string text, Style style) => Write(text + Environment.NewLine, style);

        /// <summary>
        /// Writes an empty line to the console.
        /// </summary>
        public void WriteLine() => Write(Environment.NewLine, Style.Out);

        /// <summary>
        /// Indicates whether there is a line already read by the console and waiting to be processed.
        /// </summary>
        public bool IsLineAvailable
        {
            get
            {
                lock (_previousLines)
                {
                    return _previousLines.Count > 0;
                }
            }
        }

        /// <summary>
        /// Gets the text that is yet to be processed from the console. This is the text that is being
        /// typed in by the user who has not yet pressed the enter key.
        /// </summary>
        public string GetCurrentLine()
        {
            string fullLine = GetLastTextEditorLine();
            return fullLine.Substring(_promptLength);
        }

        /// <summary>
        /// Gets the lines that have not been returned by the ReadLine method. This does not
        /// include the current line.
        /// </summary>
        public string[] GetUnreadLines() => _previousLines.ToArray();

        private string GetLastTextEditorLine() => _textEditor.GetLine(_textEditor.TotalLines - 1);

        private readonly object _syncInput = new object();
        private bool _IsReadingInput;

        internal bool IsReadingInput
        {
            get
            {
                lock (_syncInput)
                    return _IsReadingInput;
            }
            set
            {
                lock (_syncInput)
                {
                    _IsReadingInput = value;
                    Debug.WriteLine("({0}): IsReadingInput: {1}", Thread.CurrentThread.ManagedThreadId, value); //NOXLATE
                    if (!value)
                    {
                        Debug.WriteLine("({0}): IsReadingInput - Reset line received event", Thread.CurrentThread.ManagedThreadId); //NOXLATE
                        _inputLineReceivedEvent.Reset();
                    }
                }
            }
        }

        internal string? GetLineForInput(string lastWrittenLine)
        {
            Debug.WriteLine(string.Format("({0}): GetLineForInput() - BEGIN", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
            _inputLineReceivedEvent.WaitOne();
            Debug.WriteLine("({0}): GetLineForInput() - {1}", Thread.CurrentThread.ManagedThreadId, _inputLine); //NOXLATE
            string? lineInput = null;
            if (_inputLine != null)
            {
                lineInput = _inputLine.Substring(lastWrittenLine.Substring(_promptLength).Length);
                _inputLine = null;
            }
            this.IsReadingInput = false;
            return lineInput;
        }
        
        private string? ReadLineFromTextEditor()
        {
            Debug.WriteLine(string.Format("({0}): ReadLineFromTextEditor()", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
            _hook.OnBeginWaitForNextLine();
            int result = WaitHandle.WaitAny(_waitHandles);
            if (result == lineReceivedEventIndex)
            {
                Debug.WriteLine(string.Format("({0}): Received line", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
                lock (_previousLines)
                {
                    string line = _previousLines[0];
                    _previousLines.RemoveAt(0);
                    if (_previousLines.Count == 0)
                    {
                        Debug.WriteLine(string.Format("({0}): ReadLineFromTextEditor - Reset line received event", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
                        _lineReceivedEvent.Reset();
                    }
                    return line;
                }
            }
            return null;
        }

        /// <summary>
        /// Processes characters entered into the text editor by the user.
        /// </summary>
        private bool ProcessKeyPress(char ch)
        {
            if (IsInReadOnlyRegion)
            {
                return true;
            }
            
            if (ch == '\n')
            {
                OnEnterKeyPressed();
            }

            if (ch == '.')
            {
                ShowCompletionWindow(ch);
            }
            else if (_textEditor.IsCompletionWindowDisplayed)
            {
                // Dismiss the completion list once the typed character can no longer be part of the
                // name being completed
                if (!IsIdentifierPart(ch) || (_identCompletionActive && ShouldDismissNameCompletion(ch)))
                    _textEditor.ProcessKeyPress(Keys.Escape);
            }
            else if (IsIdentifierStart(ch))
            {
                ShowCompletionWindow(ch);
            }
            return false;
        }

        private static bool IsIdentifierStart(char ch) => char.IsLetter(ch) || ch == '_';

        private static bool IsIdentifierPart(char ch) => char.IsLetterOrDigit(ch) || ch == '_';

        private bool _identCompletionActive;

        /// <summary>
        /// Gets the identifier text being typed at the cursor.
        /// </summary>
        private string GetTypedIdentifier()
        {
            string line = _textEditor.GetLine(_textEditor.Line);
            int column = _textEditor.Column;
            if (column > line.Length)
                column = line.Length;
            int start = column;
            while (start > 0 && IsIdentifierPart(line[start - 1]))
                start--;
            return line.Substring(start, column - start);
        }

        private bool ShouldDismissNameCompletion(char ch)
        {
            string typed = GetTypedIdentifier() + ch;
            if (typed.Length == 0 || !IsIdentifierStart(typed[0]))
                return true;

            var matches = GetConsoleGlobals(typed);
            return matches.Count == 0 || (matches.Count == 1 && matches[0] == typed);
        }

        /// <summary>
        /// Process dialog keys such as the enter key when typed into the editor by the user.
        /// </summary>
        private bool ProcessDialogKeyPress(Keys keyData)
        {
            if (_textEditor.ProcessKeyPress(keyData))
                return true;

            if (_textEditor.IsCompletionWindowDisplayed)
            {
                return false;
            }

            if (IsInReadOnlyRegion)
            {
                switch (keyData)
                {
                    // Let these keys propagate back to the text editor
                    case Keys.Left:
                    case Keys.Right:
                    case Keys.Up:
                    case Keys.Down:
                    case Keys.Control | Keys.C:
                        return false;
                    default:
                        return true;
                }
            }

            switch (keyData)
            {
                case Keys.Back:
                    return !CanBackspace;

                case Keys.Home:
                    MoveToHomePosition();
                    return true;

                case Keys.Down:
                    MoveToNextCommandLine();
                    return true;

                case Keys.Up:
                    MoveToPreviousCommandLine();
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Move cursor to the end of the line before retrieving the line.
        /// </summary>
        private void OnEnterKeyPressed()
        {
            Debug.WriteLine(string.Format("({0}): OnEnterKeyPressed", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
            lock (_previousLines)
            {
                // Move cursor to the end of the line.
                _textEditor.Column = GetLastTextEditorLine().Length;

                // Append line.
                string currentLine = GetCurrentLine();

                if (IsReadingInput)
                {
                    _inputLine = currentLine;
                    Debug.WriteLine(string.Format("({0}): Set input line received event", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
                    _inputLineReceivedEvent.Set();
                }
                else
                {
                    _previousLines.Add(currentLine);
                    _commandLineHistory.Add(currentLine);

                    Debug.WriteLine(string.Format("({0}): Set line received event", Thread.CurrentThread.ManagedThreadId)); //NOXLATE
                    _lineReceivedEvent.Set();
                }
            }
        }

        /// <summary>
        /// Returns true if the cursor is in a readonly text editor region.
        /// </summary>
        private bool IsInReadOnlyRegion => IsCurrentLineReadOnly || IsInPrompt;

        /// <summary>
        /// Only the last line in the text editor is not read only.
        /// </summary>
        private bool IsCurrentLineReadOnly => _textEditor.Line < _textEditor.TotalLines - 1;

        /// <summary>
        /// Determines whether the current cursor position is in a prompt.
        /// </summary>
        private bool IsInPrompt => _textEditor.Column - _promptLength < 0;

        /// <summary>
        /// Returns true if the user can backspace at the current cursor position.
        /// </summary>
        private bool CanBackspace
        {
            get
            {
                int cursorIndex = _textEditor.Column - _promptLength;
                int selectionStartIndex = _textEditor.SelectionStart - _promptLength;
                return cursorIndex > 0 && selectionStartIndex > 0;
            }
        }

        private void ShowCompletionWindow(char ch)
        {
            if (_textEditor.IsCompletionWindowDisplayed)
                _textEditor.ProcessKeyPress(Keys.Escape);

            using (var completionProvider = new PythonConsoleCompletionDataProvider(this))
            {
                _identCompletionActive = ch != '.';
                if (_identCompletionActive)
                {
                    // Tell the completion window to replace the identifier already typed, not just
                    // the characters following the trigger character
                    completionProvider.PreSelection = GetTypedIdentifier();
                }
                _textEditor.ShowCompletionWindow(completionProvider, ch);
            }
        }

        /// <summary>
        /// The home position is at the start of the line after the prompt.
        /// </summary>
        private void MoveToHomePosition() => _textEditor.Column = _promptLength;

        /// <summary>
        /// Shows the previous command line in the command line history.
        /// </summary>
        private void MoveToPreviousCommandLine()
        {
            if (_commandLineHistory.MovePrevious())
            {
                ReplaceCurrentLineTextAfterPrompt(_commandLineHistory.Current);
            }
        }

        /// <summary>
        /// Shows the next command line in the command line history.
        /// </summary>
        private void MoveToNextCommandLine()
        {
            if (_commandLineHistory.MoveNext())
            {
                ReplaceCurrentLineTextAfterPrompt(_commandLineHistory.Current);
            }
        }

        /// <summary>
        /// Replaces the current line text after the prompt with the specified text.
        /// </summary>
        private void ReplaceCurrentLineTextAfterPrompt(string text)
        {
            string currentLine = GetCurrentLine();
            _textEditor.Replace(_promptLength, currentLine.Length, text);

            // Put cursor at end.
            _textEditor.Column = _promptLength + text.Length;
        }
    }
}