using System.Reflection;

namespace VIWI.Core
{
    public static class ModuleManager
    {
        private static readonly List<IVIWIModule> modules = new();
        private static bool initialized;

        public static IReadOnlyList<IVIWIModule> Modules => modules;
        public static VIWIConfig Config { get; private set; } = null!;

        public static void Initialize(VIWIConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config), "[VIWI] ModuleManager.Initialize received null config.");

            if (initialized)
            {
                Log.Warn("ModuleManager", "Initialize called more than once; ignoring.");
                return;
            }

            initialized = true;
            Config = config;

            Log.Info("ModuleManager", "Loading VIWI modules...");

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var name = asm.GetName().Name ?? string.Empty;
                    if (!name.StartsWith("VIWI", StringComparison.OrdinalIgnoreCase))
                        continue;

                    LoadModulesFromAssembly(asm, config);
                }
            }
            catch (Exception ex)
            {
                Log.Error("ModuleManager", ex, $"Unexpected error during module scan: {ex}");
            }

            Log.Info("ModuleManager", $"Loaded {modules.Count} module(s).");
        }

        public static void Dispose()
        {
            if (!initialized)
                return;

            for (var i = modules.Count - 1; i >= 0; i--)
            {
                var module = modules[i];
                try
                {
                    module.Dispose();
                    Log.Info("ModuleManager", $"Unloaded module: {module.Name}");
                }
                catch (Exception ex)
                {
                    Log.Error("ModuleManager", ex, $"Error unloading module {module.Name}: {ex}");
                }
            }

            modules.Clear();
            initialized = false;
        }

        private static void LoadModulesFromAssembly(Assembly asm, VIWIConfig config)
        {
            IEnumerable<Type> moduleTypes;

            try
            {
                moduleTypes = asm
                    .GetTypes()
                    .Where(t =>
                        typeof(IVIWIModule).IsAssignableFrom(t) &&
                        !t.IsInterface &&
                        !t.IsAbstract);
            }
            catch (ReflectionTypeLoadException rtle)
            {
                moduleTypes = rtle.Types
                    .Where(t => t != null &&
                                typeof(IVIWIModule).IsAssignableFrom(t) &&
                                !t.IsInterface &&
                                !t.IsAbstract)!;
            }

            foreach (var type in moduleTypes)
            {
                IVIWIModule? module = null;

                try
                {
                    module = CreateModuleInstance(type, config);
                    if (module == null)
                        continue;

                    modules.Add(module);
                    module.Initialize(config);

                    Log.Info("ModuleManager", $"Loaded module: {module.Name}");
                }
                catch (Exception ex)
                {
                    Log.Error("ModuleManager", ex, $"Error loading module {type.FullName}: {ex}");

                    if (module != null)
                    {
                        try 
                        { 
                            module.Dispose(); 
                        } 
                        catch { }
                        modules.Remove(module);
                    }
                }
            }
        }

        private static IVIWIModule? CreateModuleInstance(Type type, VIWIConfig config)
        {
            var ctorWithConfig = type.GetConstructor(new[] { typeof(VIWIConfig) });
            if (ctorWithConfig != null)
                return ctorWithConfig.Invoke(new object[] { config }) as IVIWIModule;

            if (Activator.CreateInstance(type) is IVIWIModule m)
                return m;

            return null;
        }
    }


}
