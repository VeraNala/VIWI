using ECommons.EzHookManager;
using VIWI.Modules.KitchenSink.Commands;
using static VIWI.Core.GlobalServices;
using CSPlayerState = FFXIVClientStructs.FFXIV.Client.Game.UI.PlayerState;
using KitchenWeatherForecast = VIWI.Modules.KitchenSink.Commands.WeatherForecast;

namespace VIWI.Modules.KitchenSink
{
    public sealed unsafe class KitchenSinkModule : VIWIModuleBase<KitchenSinkConfig>
    {
        public const string ModuleName = "KitchenSink";
        public override string Name => ModuleName;
        public KitchenSinkConfig _configuration => ModuleConfig;
        private VIWIConfig Core => CoreConfig;
        internal static KitchenSinkModule? Instance { get; private set; }
        public static bool Enabled => Instance?._configuration.Enabled ?? false;

        protected override KitchenSinkConfig CreateConfig() => new KitchenSinkConfig();
        protected override KitchenSinkConfig GetConfigBranch(VIWIConfig core) => core.KitchenSink;
        protected override void SetConfigBranch(VIWIConfig core, KitchenSinkConfig _configuration) => core.KitchenSink = _configuration;
        protected override bool GetEnabled(KitchenSinkConfig _configuration) => _configuration.Enabled;
        protected override void SetEnabledValue(KitchenSinkConfig _configuration, bool enabled) => _configuration.Enabled = enabled;
        public void SaveConfig() => Core.Save();

        private readonly WindowSystem _windowSystem = new($"{nameof(VIWI)}.{ModuleName}");
        private AutoRetainerIPC _autoRetainer = null!;
        private CharacterSwitch? _characterSwitch;
        private DropboxQueue? _dropboxQueue;
        private GlamourSetter? _glamourSetter;
        private WeaponIcons? _weaponIcons;
        private KitchenWeatherForecast? _weatherForecast;
        private BunnyBlessed? _bunnyBlessed;
        private Leves? _leves;
        public AutoRetainerIPC? GetAutoRetainer() => _autoRetainer;

        /*private EzHook<CSPlayerState.Delegates.GetGrandCompanyRank>? _gcRankHook;
        private static unsafe byte GrandCompanyRankDetour(CSPlayerState* thisPtr) => 17;*/
        /*internal static ref byte ActiveRender => ref Unsafe.AddByteOffset(
                                                                     ref Unsafe.AsRef<byte>(FFXIVClientStructs.FFXIV.Client.Graphics.Render.Manager.Instance()),
                                                                     0x38358
                                                                    );

        ref var activeRender = ref ActiveRender;
        var current = activeRender != 0;

        if (ImGui.Checkbox("Disable Render", ref current))
            activeRender = current
                                   ? (byte)1
                                   : (byte)0;*/

        // ----------------------------
        // Module Base
        // ----------------------------

        public override void Initialize(VIWIConfig config)
        {
            Instance = this;
            base.Initialize(config);

            if (_configuration.Enabled)
                Enable();
        }
        public override void Enable()
        {
            /*_gcRankHook ??= new EzHook<CSPlayerState.Delegates.GetGrandCompanyRank>(
                (nint)CSPlayerState.MemberFunctionPointers.GetGrandCompanyRank,
                GrandCompanyRankDetour,
                false);

            _gcRankHook.Enable();*/
            _autoRetainer ??= new AutoRetainerIPC();

            _characterSwitch ??= new CharacterSwitch(
                _autoRetainer,
                CommandManager,
                ClientState,
                ObjectTable,
                ChatGui,
                NotificationManager,
                DtrBar,
                Condition,
                GlobalServices.PlayerState,
                PluginLog,
                Framework);

            _dropboxQueue ??= new DropboxQueue(
                PluginInterface,
                CommandManager,
                ChatGui,
                PluginLog);

            _glamourSetter ??= new GlamourSetter(
                PluginInterface,
                DataManager,
                ClientState,
                GlobalServices.PlayerState,
                ChatGui,
                CommandManager,
                AddonLifecycle,
                _configuration,
                SaveConfig);

            _weaponIcons ??= new WeaponIcons(GameGui, KeyState, DataManager, TextureProvider, PluginLog, _configuration);

            _weatherForecast ??= new KitchenWeatherForecast(
                ClientState,
                DataManager,
                CommandManager,
                ChatGui,
                TextureProvider);

            _bunnyBlessed ??= new BunnyBlessed(
                PluginInterface,
                ClientState,
                Framework,
                CommandManager,
                ChatGui,
                ObjectTable);

            _leves ??= new Leves(
                Framework,
                ClientState,
                GlobalServices.PlayerState,
                ChatGui,
                _configuration);
            if (_configuration.WeaponIconsEnabled)
            {
                PluginInterface.UiBuilder.Draw += _weaponIcons.Draw;
            }
            PluginInterface.UiBuilder.Draw += _windowSystem.Draw;

            if (_glamourSetter != null)
                _windowSystem.AddWindow(_glamourSetter);

            if (_weatherForecast != null)
                _windowSystem.AddWindow(_weatherForecast);

            PluginLog.Information("Enabled.");
        }
        public override void Disable()
        {
            /*_gcRankHook?.Disable();
            _gcRankHook = null;*/

            PluginInterface.UiBuilder.Draw -= _windowSystem.Draw;

            if (_glamourSetter != null)
                _windowSystem.RemoveWindow(_glamourSetter);

            if (_weatherForecast != null)
                _windowSystem.RemoveWindow(_weatherForecast);
            if (_weaponIcons != null)
            {
                PluginInterface.UiBuilder.Draw -= _weaponIcons.Draw;
                _weaponIcons.Dispose();
                _weaponIcons = null;
            }

            _leves?.Dispose();
            _bunnyBlessed?.Dispose();
            _weatherForecast?.Dispose();
            _glamourSetter?.Dispose();
            _dropboxQueue?.Dispose();
            _characterSwitch?.Dispose();

            PluginLog.Information("Disabled.");
        }
        public override void Dispose()
        {
            Disable();
            if (Instance == this)
                Instance = null;
            PluginLog.Information("Disposed");
        }
    }
}