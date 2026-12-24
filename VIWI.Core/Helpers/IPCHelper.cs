namespace VIWI.Helpers
{
    internal interface IPCHelper
    {
        public static bool IsPluginLoaded(string internalName)
        {
            try
            {
                return GlobalServices.PluginInterface?.InstalledPlugins
                    ?.Any(p => p.InternalName == internalName && p.IsLoaded) ?? false;
            }
            catch
            {
                return false;
            }
        }
    }
}
