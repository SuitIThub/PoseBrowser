using BepInEx;
using KKAPI.Studio.UI;
using UnityEngine;

namespace HS2SandboxPlugin
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess(PluginProcessTargets.StudioNeoV2)]
    public class PoseBrowserModulePlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.hs2.sandbox.posebrowser";
        public const string PluginName = "Pose Browser (HS2)";
        public const string PluginVersion = PoseBrowserVersionInfo.Version;

        private static Texture2D _icon = null!;
        private static ToolbarToggle _toolbarToggle = null!;

        private SandboxGUI? _gui;
        private HS2SandboxPlugin.PoseBrowserNext.Ui.PoseBrowserNextWindow? _pbWindow;
        private HS2SandboxPlugin.PoseBrowserNext.Integration.SkeletonDumpProbe? _probe;

        private void Awake()
        {
            SandboxServices.Initialize(Logger, Config);
            PoseBrowserConfig.Register(Config);
            HS2SandboxPlugin.PoseBrowserNext.PoseBrowserNextConfig.Register(Config);
            HeelzControlService.Initialize(Config);
            PePoseCompatService.Initialize(Config);
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded");
        }

        /// <summary>The Pose Browser's per-frame work runs here, on the plugin class, so profilers that hook a plugin's
        /// Update (BepInEx Profiler) can measure it.</summary>
        private void Update()
        {
            _pbWindow?.Tick();
            _probe?.Tick();
        }

        private void Start()
        {
            HS2SandboxPlugin.PoseBrowserNext.Integration.NgwPoseButtonPatch.TryApply(new HarmonyLib.Harmony(PluginGuid + ".ngw"));
            PePoseCompatService.EnsureDetected();

            _gui = gameObject.AddComponent<SandboxGUI>();
            gameObject.AddComponent<HS2SandboxPlugin.PoseBrowserNext.Ui.KitPreviewWindow>();
            _probe = gameObject.AddComponent<HS2SandboxPlugin.PoseBrowserNext.Integration.SkeletonDumpProbe>();
            var pbWindow = _pbWindow = gameObject.AddComponent<HS2SandboxPlugin.PoseBrowserNext.Ui.PoseBrowserNextWindow>();
            HS2SandboxPlugin.PoseBrowserNext.PoseBrowserNextApi.Gui = _gui;
            _gui.RegisterWindow(SandboxWindowKeys.PoseBrowser, pbWindow, initialVisible: false);


            _icon = ToolbarIconLoader.LoadPng("pose-icon.png");
            _toolbarToggle = CustomToolbarButtons.AddLeftToolbarToggle(
                _icon,
                onValueChanged: val => _gui.SetPoseBrowserVisible(val));
            _toolbarToggle.Value = _gui.IsPoseBrowserVisible;

            _gui.WindowVisibilityChanged += (key, visible) =>
            {
                if (key == SandboxWindowKeys.PoseBrowser && _toolbarToggle != null)
                    _toolbarToggle.Value = visible;
            };
        }
    }
}
