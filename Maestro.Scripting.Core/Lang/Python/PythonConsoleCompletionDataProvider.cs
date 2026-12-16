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

using ICSharpCode.TextEditor;
using ICSharpCode.TextEditor.Document;
using ICSharpCode.TextEditor.Gui.CompletionWindow;
using System.Diagnostics;

namespace Maestro.Scripting.Core.Lang.Python
{
    /// <summary>
    /// Provides code completion for the Python Console window.
    /// </summary>
    internal class PythonConsoleCompletionDataProvider : ICompletionDataProvider, IDisposable
    {
        private IMemberProvider memberProvider;

        public PythonConsoleCompletionDataProvider(IMemberProvider memberProvider)
        {
            this.memberProvider = memberProvider;
            this.DefaultIndex = 0;
            this.PreSelection = null;
            this.ImageList = new System.Windows.Forms.ImageList();
            this.ImageList.Images.Add(Properties.Resources.block);
        }

        public ICompletionData[] GenerateCompletionData(string fileName, TextArea textArea, char charTyped)
        {
            if (charTyped == '.')
                return GenerateCompletionData(GetLineText(textArea));

            return GenerateIdentifierCompletionData(GetTextBeforeCaret(textArea), charTyped);
        }

        /// <summary>
        /// Generates completion data for a name being typed in the console, using the names defined
        /// in the console namespace (e.g. functions and classes loaded with Run File).
        /// </summary>
        /// <param name="textBeforeCaret">The line text up to the caret (including any prompt).</param>
        /// <param name="charTyped">The character that triggered the completion, which has not been inserted yet.</param>
        internal ICompletionData[] GenerateIdentifierCompletionData(string textBeforeCaret, char charTyped)
        {
            List<DefaultCompletionData> items = new List<DefaultCompletionData>();
            if (!TryGetTypedIdentifierPrefix(textBeforeCaret, out string prefix))
                return items.ToArray();

            string typed = prefix + charTyped;
            if (typed.Length == 0 || !IsIdentifierStart(typed[0]))
                return items.ToArray();

            try
            {
                foreach (string global in memberProvider.GetConsoleGlobals(typed))
                {
                    string doc = memberProvider.GetGlobalDoc(global);
                    items.Add(new DefaultCompletionData(global, doc, 0));
                }
            }
            catch
            {
                // Do nothing.
            }
            return items.ToArray();
        }

        private static bool TryGetTypedIdentifierPrefix(string textBeforeCaret, out string prefix)
        {
            prefix = string.Empty;
            int start = textBeforeCaret.Length;
            while (start > 0 && IsIdentifierPart(textBeforeCaret[start - 1]))
                start--;

            // Attribute access (e.g. "obj.") is handled by the member completion path
            if (start > 0 && textBeforeCaret[start - 1] == '.')
                return false;

            prefix = textBeforeCaret.Substring(start);
            return true;
        }

        private static bool IsIdentifierStart(char ch) => char.IsLetter(ch) || ch == '_';

        private static bool IsIdentifierPart(char ch) => char.IsLetterOrDigit(ch) || ch == '_';

        /// <summary>
        /// Generates completion data for the specified text. The text should be everything before
        /// the dot character that triggered the completion. The text can contain the command line prompt
        /// '>>>' as this will be ignored.
        /// </summary>
        public ICompletionData[] GenerateCompletionData(string line)
        {
            List<DefaultCompletionData> items = new List<DefaultCompletionData>();
            string name = GetName(line);
            if (!String.IsNullOrEmpty(name))
            {
                try
                {
                    foreach (string member in memberProvider.GetMemberNames(name))
                    {
                        string doc = memberProvider.GetMemberDoc(name, member);
                        items.Add(new DefaultCompletionData(member, doc, 0));
                    }
                }
                catch
                {
                    // Do nothing.
                }
            }
            return items.ToArray();
        }

        private string GetName(string text)
        {
            //Assume compacted expressions, meaning we need to take into account operators and non-whitespace tokens
            //TODO: Still imperfect. A dot after a function expression brings up nothing. But a dot after a named variable will
            //trigger auto-complete most of the time
            int startIndex = text.LastIndexOfAny(new char[] { ' ', '+', '/', '*', '-', '%', '=', '>', '<', '&', '|', '^', '~', '(', ')' });
            string res = text.Substring(startIndex + 1);
            Debug.WriteLine($"Evaluating python auto-complete options for: {res}"); //NOXLATE
            return res;
        }

        /// <summary>
        /// Gets the line of text up to the cursor position.
        /// </summary>
        private string GetLineText(TextArea textArea)
        {
            LineSegment lineSegment = textArea.Document.GetLineSegmentForOffset(textArea.Caret.Offset);
            return textArea.Document.GetText(lineSegment);
        }

        /// <summary>
        /// Gets the line text up to (but not including) the cursor position.
        /// </summary>
        private static string GetTextBeforeCaret(TextArea textArea)
        {
            LineSegment lineSegment = textArea.Document.GetLineSegmentForOffset(textArea.Caret.Offset);
            int offsetInLine = textArea.Caret.Offset - lineSegment.Offset;
            if (offsetInLine <= 0)
                return string.Empty;
            if (offsetInLine > lineSegment.Length)
                offsetInLine = lineSegment.Length;
            return textArea.Document.GetText(lineSegment.Offset, offsetInLine);
        }

        public System.Windows.Forms.ImageList ImageList { get; private set; }

        public string? PreSelection { get; set; }

        public int DefaultIndex { get; }

        public bool InsertSpace
        {
            get;
            set;
        }

        public CompletionDataProviderKeyResult ProcessKey(char key)
        {
            CompletionDataProviderKeyResult res;
            if (key == ' ' && this.InsertSpace)
            {
                this.InsertSpace = false; // insert space only once
                res = CompletionDataProviderKeyResult.BeforeStartKey;
            }
            else if (char.IsLetterOrDigit(key) || key == '_')
            {
                this.InsertSpace = false; // don't insert space if user types normally
                res = CompletionDataProviderKeyResult.NormalKey;
            }
            else
            {
                // do not reset insertSpace when doing an insertion!
                res = CompletionDataProviderKeyResult.InsertionKey;
            }
            return res;
        }

        public bool InsertAction(ICompletionData data, TextArea textArea, int insertionOffset, char key)
        {
            if (this.InsertSpace)
            {
                textArea.Document.Insert(insertionOffset++, " ");
            }
            textArea.Caret.Position = textArea.Document.OffsetToPosition(insertionOffset);

            return data.InsertAction(textArea, key);
        }

        public void Dispose()
        {
            this.ImageList?.Dispose();
            this.ImageList = null;
        }
    }
}