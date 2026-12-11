Known Development Issues
========================

If you are working on the MapGuide Maestro source (and not consuming its API), you should be aware of the following issues (and their documented workarounds):

## 1. Assembly Loading Errors (OSGeo.MapGuide.ObjectModels) when opening any Form, Control or UserControl component of Maestro.Editors in the WinForms designer.

### Cause: 

For reasons beyond our control, the WinForms designer wants the signed (`net461`) version of `OSGeo.MapGuide.ObjectModels` but the project reference to `OSGeo.MapGuide.ObjectModels` wants the `netstandard2.0` version, which is not signed causing an assembly load error when opening any Form, Control or UserControl

### Workaround: 

Exit Visual Studio and momentarily edit the following projects and remove the `netstandard2.0` target under the `<TargetFrameworks>` property:

 * `OSGeo.FDO.Expressions`
 * `OSGeo.MapGuide.ObjectModels`
 * `OSGeo.MapGuide.MaestroAPI`

Temporarily unload the following tools and projects:

 * `MgTileSeeder`
 * `Maestro.StaticMapPublisher`
 * `Maestro.StaticMapPublisher.Common`

Temporarily unload all test projects

Rebuild and your Form, Control and UserControl items should now be able to open in the VS WinForms designer.

Once you've made whatever changes in your Form/Control/UserControl, make sure to restore the above projects to their original settings.

## 2. `TreeViewAdv` is a vendored fork

Maestro uses a vendored copy of the Aga.Controls `TreeViewAdv` library at [Thirdparty/TreeViewAdv](./Thirdparty/TreeViewAdv/README.md), taken from <https://github.com/stevencohn/treeviewadv> (a fork of the SourceForge project that includes the AdamsLair fixes and the 1.7.7 assemblies). Do not replace it with the `TreeViewAdv` NuGet package: that package is the 1.7.0 build, which stores its images as `BinaryFormatter` payloads in its embedded resources, and .NET 9 removed BinaryFormatter, so creating the control throws a `NotSupportedException` from `System.Resources.ResourceReader`.

The vendored project targets `net10.0-windows` and generates preserialized resources, so its images do not need BinaryFormatter at build or run time.
