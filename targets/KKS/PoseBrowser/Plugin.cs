using BepInEx;
using KKAPI.Studio.UI;
using UnityEngine;

namespace HS2SandboxPlugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess(PluginProcessTargets.CharaStudio)]
    public class PoseBrowserModulePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.kks.sandbox.posebrowser";
        public const string PluginName = "Pose Browser (KKS)";
        public const string PluginVersion = PoseBrowserVersionInfo.Version;

        private static Texture2D _icon = null!;
        private static ToolbarToggle _toolbarToggle = null!;

        private void Awake()
        {
            SandboxServices.Initialize(Logger, Config);
            PoseBrowserConfig.Register(Config);
            HS2SandboxPlugin.PoseBrowserNext.PoseBrowserNextConfig.Register(Config);
            PePoseCompatService.Initialize(Config);
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded");
        }

        private HS2SandboxPlugin.PoseBrowserNext.Ui.PoseBrowserNextWindow? _pbWindow;

        /// <summary>The Pose Browser's per-frame work runs here, on the plugin class, so profilers that hook a plugin's
        /// Update (BepInEx Profiler) can measure it.</summary>
        private void Update() => _pbWindow?.Tick();

        private void Start()
        {
            HS2SandboxPlugin.PoseBrowserNext.Integration.NgwPoseButtonPatch.TryApply(new HarmonyLib.Harmony(PluginGuid + ".ngw"));
            PePoseCompatService.EnsureDetected();

            var gui = gameObject.AddComponent<SandboxGUI>();
            gameObject.AddComponent<HS2SandboxPlugin.PoseBrowserNext.Ui.KitPreviewWindow>();
            _pbWindow = gameObject.AddComponent<HS2SandboxPlugin.PoseBrowserNext.Ui.PoseBrowserNextWindow>();
            gui.RegisterWindow(SandboxWindowKeys.PoseBrowser, _pbWindow, initialVisible: false);
            HS2SandboxPlugin.PoseBrowserNext.PoseBrowserNextApi.Gui = gui;

            _icon = ToolbarIconLoader.LoadPng("pose-icon.png");
            _toolbarToggle = CustomToolbarButtons.AddLeftToolbarToggle(
                _icon,
                onValueChanged: val => gui.SetPoseBrowserVisible(val));
            _toolbarToggle.Value = gui.IsPoseBrowserVisible;

            gui.WindowVisibilityChanged += (key, visible) =>
            {
                if (key == SandboxWindowKeys.PoseBrowser && _toolbarToggle != null)
                    _toolbarToggle.Value = visible;
            };
        }
    }
}
