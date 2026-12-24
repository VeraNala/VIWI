using Dalamud.Configuration;
using VIWI.Modules.AutoLogin;
using VIWI.Modules.KitchenSink;

//using VIWI.Modules.Viwiwi;
using VIWI.Modules.Workshoppa;
using static VIWI.Core.GlobalServices;

namespace VIWI.Core
{
    [Serializable]
    public sealed class VIWIConfig : IPluginConfiguration
    {
        public int Version { get; set; } = 1;
        public const bool DEVMODE = false;
        public bool Unlocked { get; set; } = false;
        public bool SillyMode { get; set; } = false;

        public LoginToolsConfig LoginTools { get; set; } = new();
        public KitchenSinkConfig KitchenSink { get; set; } = new();
        //public ViwiwiConfig Viwiwi { get; set; } = new();
        public WorkshoppaConfig Workshoppa { get; set; } = new();



        [NonSerialized]
        private IDalamudPluginInterface? pluginInterface;

        public void Initialize(IDalamudPluginInterface pi)
        {
            pluginInterface = pi;
        }

        public void Save()
        {
            if (pluginInterface == null)
            {
                return;
            }

            try
            {
                pluginInterface.SavePluginConfig(this);
                PluginLog.Information("Saved CONFIG.");
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, "Failed to save CONFIG.");
            }
        }
    }
}
