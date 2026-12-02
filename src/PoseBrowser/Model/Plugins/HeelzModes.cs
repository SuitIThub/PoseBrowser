using System.Collections.Generic;

namespace HS2SandboxPlugin.PoseBrowserNext.Model.Plugins
{
    /// <summary>The one Heelz switch per character (plugins-tab spec §4).</summary>
    public enum HeelzMode { Auto, On, Off }

    /// <summary>Maps the Heelz service state (override: 0 = default, 1 = forced off, 2 = forced on; plus "auto" =
    /// tag rules allowed) to the single Auto / On / Off switch and back.</summary>
    public static class HeelzModes
    {
        public const int OverrideDefault = 0, OverrideOff = 1, OverrideOn = 2;

        public static HeelzMode FromState(int overrideValue, bool autoEnabled)
        {
            if (autoEnabled) return HeelzMode.Auto;
            return overrideValue == OverrideOn ? HeelzMode.On : overrideValue == OverrideOff ? HeelzMode.Off : HeelzMode.Auto;
        }

        public static (int overrideValue, bool autoEnabled) ToState(HeelzMode mode) => mode switch
        {
            HeelzMode.On => (OverrideOn, false),
            HeelzMode.Off => (OverrideOff, false),
            _ => (OverrideDefault, true)
        };

        /// <summary>Radial toggle: if any selected character currently has heels active, all go Off, else all On.</summary>
        public static HeelzMode ToggleTarget(IEnumerable<bool> heelsActive)
        {
            foreach (bool a in heelsActive)
                if (a) return HeelzMode.Off;
            return HeelzMode.On;
        }
    }
}
