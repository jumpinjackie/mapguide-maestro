# Aga.Controls (TreeViewAdv)

Vendored copy of <https://github.com/stevencohn/treeviewadv> at commit
`2bfeedbd71b8047f24b5184a759f3cb063fc9b4e`, a fork of the SourceForge TreeViewAdv project that
includes the AdamsLair fork's fixes and the 1.7.7 line.

Local changes:

- The project targets `net10.0-windows` and generates preserialized resources
  (`GenerateResourceUsePreserializedResources`). The images in `Properties/Resources.resx` are
  `ResXFileRef` entries, so the compiled resources no longer contain BinaryFormatter payloads.
  BinaryFormatter was removed in .NET 9, and the NuGet `TreeViewAdv` 1.7.0 package still embeds
  serialized `Bitmap` objects that `ResourceManager` cannot read there.
- The Code Access Security attributes were dropped from `AssemblyInfo.cs`, `TreeNodeAdv.cs` and
  `TreeViewAdv.cs`. They are not supported by .NET Core and were no-ops. No other source changes.

Licensed under the BSD license in [license.txt](./license.txt); the original copyright notice is
retained there and in [Aga.Controls/Properties/AssemblyInfo.cs](./Aga.Controls/Properties/AssemblyInfo.cs).
