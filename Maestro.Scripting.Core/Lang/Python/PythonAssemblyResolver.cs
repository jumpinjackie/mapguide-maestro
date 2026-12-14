#region Disclaimer / License

// Copyright (C) 2026, Jackie Ng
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

using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;

namespace Maestro.Scripting.Core.Lang.Python
{
    /// <summary>
    /// Resolves the dependencies of an assembly loaded from a path by looking next to that assembly,
    /// so a compiled library that ships its own dependencies alongside it can be loaded from the
    /// console and used.
    /// </summary>
    /// <remarks>
    /// IronPython loads an assembly given by path with <see cref="Assembly.LoadFile(string)"/>, which
    /// does not bind the dependencies in its folder, and its own resolve hook only searches the Python
    /// search paths. Without this hook such an assembly loads but throws when a type from it touches one
    /// of its dependencies.
    /// </remarks>
    internal static class PythonAssemblyResolver
    {
        private static readonly object _syncRoot = new();

        private static readonly Dictionary<string, AssemblyDependencyResolver> _dependencyResolvers =
            new(StringComparer.OrdinalIgnoreCase);

        private static bool _installed;

        /// <summary>
        /// Installs the resolve hook. Calling this more than once has no effect.
        /// </summary>
        public static void Install()
        {
            lock (_syncRoot)
            {
                if (_installed)
                    return;
                _installed = true;
                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            }
        }

        /// <remarks>
        /// This runs only after an assembly has failed to bind, and resolves nothing that the runtime
        /// could resolve itself: it answers from the directory of the assembly that asked for it (and
        /// from that assembly's own dependency manifest when it has one) and returns null otherwise.
        /// </remarks>
        private static Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
        {
            try
            {
                if (string.IsNullOrEmpty(args.Name))
                    return null;

                AssemblyName requested;
                try
                {
                    requested = new AssemblyName(args.Name);
                }
                catch (Exception)
                {
                    return null;
                }
                if (string.IsNullOrEmpty(requested.Name))
                    return null;

                string? componentPath = null;
                var requesting = args.RequestingAssembly;
                if (requesting != null)
                {
                    try
                    {
                        componentPath = requesting.Location;
                    }
                    catch (Exception)
                    {
                        // Dynamic and in-memory assemblies have no location
                        return null;
                    }
                }

                if (string.IsNullOrEmpty(componentPath))
                    return null;

                return ResolveFromComponent(componentPath, requested);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Failed to resolve assembly reference: " + ex); //NOXLATE
                return null;
            }
        }

        private static Assembly? ResolveFromComponent(string componentPath, AssemblyName requested)
        {
            var resolver = GetDependencyResolver(componentPath);
            if (resolver != null)
            {
                var path = resolver.ResolveAssemblyToPath(requested);
                if (!string.IsNullOrEmpty(path))
                {
                    var resolved = LoadFromPath(path);
                    if (resolved != null)
                        return resolved;
                }
            }

            var directory = Path.GetDirectoryName(componentPath);
            if (string.IsNullOrEmpty(directory))
                return null;

            var candidate = Path.Combine(directory, requested.Name + ".dll");
            if (!File.Exists(candidate))
                return null;

            return LoadFromPath(candidate);
        }

        private static Assembly? LoadFromPath(string path)
        {
            try
            {
                return AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));
            }
            catch (Exception ex)
            {
                // Already loaded from somewhere else, which is what a plugin shipping its own copy of
                // an assembly that is already present looks like
                Debug.WriteLine("Failed to load " + path + " by path: " + ex); //NOXLATE
                return AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <remarks>
        /// Only an assembly that carries its own dependency manifest can be resolved from it; the rest
        /// are answered by probing the directory that holds them.
        /// </remarks>
        private static AssemblyDependencyResolver? GetDependencyResolver(string componentPath)
        {
            var manifest = Path.ChangeExtension(componentPath, ".deps.json");
            if (!File.Exists(manifest))
                return null;

            lock (_syncRoot)
            {
                if (_dependencyResolvers.TryGetValue(componentPath, out var resolver))
                    return resolver;

                try
                {
                    resolver = new AssemblyDependencyResolver(componentPath);
                    _dependencyResolvers[componentPath] = resolver;
                    return resolver;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Failed to read dependency manifest of " + componentPath + ": " + ex); //NOXLATE
                    return null;
                }
            }
        }
    }
}
