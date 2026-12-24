using ECommons.Logging;

namespace VIWI.Utils
{
    public static class Log
    {
        public static void Info(string module, string msg) => PluginLog.Information($"[{module}] {msg}");
        public static void Warn(string module, string msg) => PluginLog.Warning($"[{module}] {msg}");
        public static void Debug(string module, string msg) => PluginLog.Debug($"[{module}] {msg}");
        public static void Verbose(string module, string msg) => PluginLog.Verbose($"[{module}] {msg}");
        public static void Error(string module, Exception ex, string msg) => PluginLog.Error($"[{module}] {ex} // {msg}");
    }
}