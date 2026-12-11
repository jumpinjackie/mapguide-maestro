#region Disclaimer / License

// Copyright (C) 2011, Jackie Ng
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

using ICSharpCode.Core;
using Maestro.AddIn.Local.Services;
using Maestro.Editors.Preview;
using OSGeo.MapGuide;
using OSGeo.MapGuide.MaestroAPI;
using OSGeo.MapGuide.MaestroAPI.Local;
using System;

namespace Maestro.AddIn.Local.Commands
{
    public class StartupCommand : AbstractCommand
    {
        public override void Run()
        {
            // TODO: Remove this workaround when the OSGeo.MapGuide.Portable 4.0.1 package
            // is updated to fix foundational OSGeo.MapGuide assembly detection.
            GC.KeepAlive(typeof(MgEnvelope));

            ResourceService.RegisterNeutralImages(Properties.Resources.ResourceManager);
            ResourceService.RegisterNeutralStrings(Strings.ResourceManager);

            if (!Platform.IsRunningOnMono)
            {
                ResourcePreviewerFactory.RegisterPreviewer(LocalConnection.PROVIDER_NAME, new LocalPreviewer());

                System.Windows.Forms.Application.ApplicationExit += new EventHandler(OnAppExit);
            }
            else
            {
                LoggingService.Info("Skipping local connection provider registration because I am guessing we're running Mono on Linux/Mac"); //NOXLATE
            }
        }

        private void OnAppExit(object sender, EventArgs e)
        {
            try
            {
                MgPortablePlatform.Terminate();
            }
            catch (MgException ex)
            {
                ex.Dispose();
            }
        }
    }
}