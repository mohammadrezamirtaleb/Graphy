using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Pf.Plugins.Abstractions;

namespace Pf.Core.Plugins;

public class PluginLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string pluginPath) : base(isCollectible: true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginPath);
        _resolver = new AssemblyDependencyResolver(pluginPath);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        ArgumentNullException.ThrowIfNull(assemblyName);

        if (assemblyName.Name != null &&
            (assemblyName.Name.Equals("Pf.Plugins.Abstractions", StringComparison.OrdinalIgnoreCase) ||
             assemblyName.Name.Equals("Pf.Core", StringComparison.OrdinalIgnoreCase) ||
             assemblyName.Name.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
             assemblyName.Name.Equals("netstandard", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        string? assemblyPath = _resolver.ResolveAssemblyToPath(assemblyName);
        if (assemblyPath != null)
        {
            return LoadFromAssemblyPath(assemblyPath);
        }

        return null;
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        ArgumentNullException.ThrowIfNull(unmanagedDllName);

        string? libraryPath = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        if (libraryPath != null)
        {
            return LoadUnmanagedDllFromPath(libraryPath);
        }

        return IntPtr.Zero;
    }
}

public class PluginHostContext : IPluginHostContext
{
    private readonly Dictionary<Type, object> _services = [];
    private readonly List<string> _logs = [];

    public IReadOnlyList<string> Logs => _logs;

    public void RegisterService<TService>(TService service) where TService : class
    {
        ArgumentNullException.ThrowIfNull(service);
        _services[typeof(TService)] = service;
    }

    public TService? GetService<TService>() where TService : class
    {
        if (_services.TryGetValue(typeof(TService), out var service))
        {
            return (TService)service;
        }
        return null;
    }

    public void Log(string message)
    {
        _logs.Add($"[{DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture)}] {message}");
    }
}

public sealed class PluginManager : IDisposable
{
    private readonly IPluginHostContext _hostContext;
    private readonly List<(PluginLoadContext? Context, IPlugin Plugin)> _loadedPlugins = [];
    private bool _disposed;

    public IReadOnlyList<IPlugin> LoadedPlugins => _loadedPlugins.ConvertAll(p => p.Plugin);

    public PluginManager(IPluginHostContext? hostContext = null)
    {
        _hostContext = hostContext ?? new PluginHostContext();
    }

    public IPlugin LoadPluginFromAssembly(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);
        if (!File.Exists(assemblyPath))
        {
            throw new FileNotFoundException($"Plugin assembly not found: {assemblyPath}");
        }

        var loadContext = new PluginLoadContext(assemblyPath);
        var assembly = loadContext.LoadFromAssemblyPath(Path.GetFullPath(assemblyPath));

        IPlugin? createdPlugin = null;
        foreach (var type in assembly.GetTypes())
        {
            if (typeof(IPlugin).IsAssignableFrom(type) && !type.IsAbstract && !type.IsInterface)
            {
                if (Activator.CreateInstance(type) is IPlugin plugin)
                {
                    plugin.Initialize(_hostContext);
                    _loadedPlugins.Add((loadContext, plugin));
                    createdPlugin = plugin;
                    break;
                }
            }
        }

        if (createdPlugin == null)
        {
            loadContext.Unload();
            throw new InvalidOperationException($"No class implementing IPlugin was found in '{assemblyPath}'.");
        }

        return createdPlugin;
    }

    public void RegisterPluginInstance(IPlugin plugin)
    {
        ArgumentNullException.ThrowIfNull(plugin);
        plugin.Initialize(_hostContext);
        _loadedPlugins.Add((null, plugin));
    }

    public IEnumerable<TPlugin> GetPlugins<TPlugin>() where TPlugin : IPlugin
    {
        return _loadedPlugins.Select(p => p.Plugin).OfType<TPlugin>();
    }

    public bool UnloadPlugin(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        int index = _loadedPlugins.FindIndex(p => string.Equals(p.Plugin.Id, pluginId, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;

        var (context, plugin) = _loadedPlugins[index];
        _loadedPlugins.RemoveAt(index);

        try
        {
            plugin.Shutdown();
        }
        finally
        {
            context?.Unload();
        }

        return true;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            foreach (var (context, plugin) in _loadedPlugins)
            {
                try
                {
                    plugin.Shutdown();
                }
                finally
                {
                    context?.Unload();
                }
            }
            _loadedPlugins.Clear();
            _disposed = true;
        }
    }
}
