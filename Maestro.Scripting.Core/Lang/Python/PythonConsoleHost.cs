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

using ICSharpCode.Core;
using IronPython.Hosting;
using IronPython.Runtime;
using Maestro.Editors.Common;
using Microsoft.Scripting.Hosting;
using Microsoft.Scripting.Hosting.Providers;
using Microsoft.Scripting.Hosting.Shell;
using System.Diagnostics;
using System.Text;

namespace Maestro.Scripting.Core.Lang.Python
{
    public interface IConsoleLineHook
    {
        void OnBeginWaitForNextLine();
    }

    /// <summary>
    /// Hosts the python console.
    /// </summary>
    public class PythonConsoleHost : ConsoleHost, IDisposable, IConsoleLineHook
    {
        private Thread? _thread;
        private PythonConsole? _pythonConsole;
        private PythonOutputStream? _pyStream;

        public PythonConsole? Console => _pythonConsole;

        readonly ITextEditor _textEditor;
        readonly object _hostApp;

        public PythonConsoleHost(ITextEditor textEditor, object hostApp)
        {
            _textEditor = textEditor;
            _hostApp = hostApp;
        }

        protected override Type Provider => typeof(PythonContext);

        /// <summary>
        /// Runs the console host in its own thread.
        /// </summary>
        public void Run()
        {
            _thread = new Thread(RunConsole);
            _thread.Start();
        }

        public void Dispose()
        {
            if (_pythonConsole != null)
            {
                _pythonConsole.Dispose();
            }

            if (_thread != null)
            {
                _thread.Join();
            }
        }

        protected override CommandLine CreateCommandLine() => new PythonCommandLine();

        protected override OptionsParser CreateOptionsParser() => new PythonOptionsParser();

        protected override ScriptRuntimeSetup CreateRuntimeSetup()
        {
            ScriptRuntimeSetup srs = ScriptRuntimeSetup.ReadConfiguration();
            var paths = PropertyService.Get(ScriptingConfigProperties.IronPythonModulePath, ScriptingConfigProperties.DefaultIronPythonModulePath).Split(';');
            if (srs.LanguageSetups.Count > 0)
            {
                foreach (var langSetup in srs.LanguageSetups)
                {
                    if (langSetup.FileExtensions.Contains(".py")) //NOXLATE
                    {
                        langSetup.Options["SearchPaths"] = paths; //NOXLATE
                    }
                }
            }
            else
            {
                srs.Options["SearchPaths"] = paths; //NOXLATE
            }
            return srs;
        }

        protected override void ExecuteInternal()
        {
            var pc = HostingHelpers.GetLanguageContext(Engine) as PythonContext;
            pc.SetModuleState(typeof(ScriptEngine), Engine);
            base.ExecuteInternal();
        }

        /// <remarks>
        /// After the engine is created the standard output is replaced with our custom Stream class so we
        /// can redirect the stdout to the text editor window.
        /// This can be done in this method since the Runtime object will have been created before this method
        /// is called.
        /// </remarks>
        protected override IConsole CreateConsole(ScriptEngine engine, CommandLine commandLine, ConsoleOptions options)
        {
            _pythonConsole = new PythonConsole(_textEditor, commandLine, this, _hostApp);
            SetScriptStream(new PythonOutputStream(_pythonConsole, _textEditor));
            SetStandardStreamEncoding(engine);
            PythonAssemblyResolver.Install();
            return _pythonConsole;
        }

        /// <remarks>
        /// The engine binds <c>sys.stdout</c> and <c>sys.stderr</c> to the process console when it is
        /// created, before the streams above are redirected. A console-less (GUI) process reports a
        /// UTF-16 console, so those streams keep encoding at UTF-16 while writing to a stream that
        /// decodes UTF-8, which interleaves NUL characters into everything printed. Rebind them to
        /// UTF-8 over the same underlying stream, matching what <see cref="SetScriptStream"/> configured.
        /// </remarks>
        private const string StreamEncodingScript = @"
import sys
import io

for __name in ('stdout', 'stderr'):
    __stream = getattr(sys, __name)
    __buffer = getattr(__stream, 'buffer', None)
    __encoding = getattr(__stream, 'encoding', '') or ''
    if __buffer is not None and __encoding.lower().replace('-', '') != 'utf8':
        setattr(sys, __name, io.TextIOWrapper(__stream.detach(), encoding='utf-8', line_buffering=True))
del __name, __stream, __buffer, __encoding
";

        private static void SetStandardStreamEncoding(ScriptEngine engine)
        {
            try
            {
                engine.Execute(StreamEncodingScript);
            }
            catch (Exception ex)
            {
                // The standard streams keep us working, just with the engine's own encoding
                Debug.WriteLine("Failed to set standard stream encoding: " + ex); //NOXLATE
            }
        }

        void IConsoleLineHook.OnBeginWaitForNextLine()
        {
            if (_pyStream != null)
                _pyStream.DoneReadingForNow = false;
        }

        protected virtual void SetScriptStream(PythonOutputStream stream)
        {
            _pyStream = stream;
            Runtime.IO.SetInput(_pyStream, Encoding.UTF8);
            Runtime.IO.SetOutput(_pyStream, Encoding.UTF8);
        }

        /// <summary>
        /// Runs the console.
        /// </summary>
        private void RunConsole() => Run(new string[0]);
    }
}