#region Disclaimer / License

// Copyright (C) 2025, Jackie Ng
// https://github.com/jumpinjackie/mapguide-maestro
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

using OSGeo.MapGuide.ObjectModels.ApplicationDefinition;
using System.Windows.Forms;

namespace Maestro.Editors.Fusion
{
    internal static class WidgetClipboard
    {
        private const string DATA_FORMAT = "MapGuideMaestro.ApplicationDefinition.Widget"; //NOXLATE

        public static bool SetWidget(IWidget widget)
        {
            try
            {
                Clipboard.SetData(DATA_FORMAT, widget.ToXml());
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool HasWidget()
        {
            try
            {
                return Clipboard.ContainsData(DATA_FORMAT);
            }
            catch
            {
                return false;
            }
        }

        public static IWidget GetWidget()
        {
            try
            {
                if (!Clipboard.ContainsData(DATA_FORMAT))
                    return null;

                var xml = Clipboard.GetData(DATA_FORMAT) as string;
                if (string.IsNullOrEmpty(xml))
                    return null;

                return ExtensionMethods.DeserializeWidget(xml);
            }
            catch
            {
                return null;
            }
        }
    }
}
