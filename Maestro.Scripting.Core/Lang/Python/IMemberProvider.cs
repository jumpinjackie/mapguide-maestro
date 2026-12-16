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


namespace Maestro.Scripting.Core.Lang.Python
{
    /// <summary>
    /// Returns member names or global names for the python console command line.
    /// </summary>
    internal interface IMemberProvider
    {
        IList<string> GetMemberNames(string name);

        IList<string> GetGlobals(string name);

        /// <summary>
        /// Gets the names defined in the console namespace (e.g. functions and classes loaded by
        /// Run File, or names created by earlier console input) that start with the specified prefix.
        /// </summary>
        /// <param name="prefix">The prefix to match.</param>
        IList<string> GetConsoleGlobals(string prefix);

        /// <summary>
        /// Gets documentation for a name defined in the console namespace, including call signatures if available.
        /// </summary>
        /// <param name="name">The name of the global to inspect.</param>
        /// <returns>A string containing the call signatures and/or docstring, or an empty string if unavailable.</returns>
        string GetGlobalDoc(string name);

        /// <summary>
        /// Gets documentation for a specific member of a named object, including call signatures if available.
        /// </summary>
        /// <param name="name">The name of the object to inspect.</param>
        /// <param name="memberName">The name of the member to get documentation for.</param>
        /// <returns>A string containing the call signatures and/or docstring, or an empty string if unavailable.</returns>
        string GetMemberDoc(string name, string memberName);
    }
}