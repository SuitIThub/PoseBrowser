using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.PoseBrowserNext.Model.Plugins;
using UnityEngine;
#if HS2 || AI
using Studio;
#endif

namespace HS2SandboxPlugin.PoseBrowserNext.Ui
{
    /// <summary>Plugins tab (plugins-tab spec §3): one collapsible card per known plugin — status, what the Pose Browser
    /// does with it and its settings. Heelz (HS2/AI) is fully integrated here; the old Heelz Control window is gone.</summary>
    internal sealed partial class Inspector
    {
        public const string CardHeelz = "heelz", CardPe = "pe", CardNgw = "ngw", CardTranslator = "xunity";
        private readonly HashSet<string> _openCards = new HashSet<string>(StringComparer.Ordinal) { CardHeelz };
        private static readonly string[] HeelzModeNames = { "Auto", "On", "Off" };

        /// <summary>Opens (and scrolls to the top of) a card on the Plugins tab.</summary>
        public void OpenCard(string card)
        {
            _openCards.Add(card);
            VirtualScroll.Set(ScrollIds[Model.InspectorTabs.Plugins], 0f);
        }

        public bool IsCardOpen(string card) => _openCards.Contains(card);

        private float DrawPlugins(float w, float y)
        {
            Gfx.Text(new Rect(0, y, w - Kit.S(28), Kit.S(36)), "Plugins the Pose Browser works with. Click a name to open its settings.",
                Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            if (Widgets.IconButton(new Rect(w - Kit.S(24), y, Kit.S(22), Kit.S(22)), "circle-help", "Open the handbook page"))
                _w.OpenHelp(Model.Help.HelpTopics.Plugins);
            y += Kit.S(40);
#if HS2 || AI
            y = Card(w, y, CardHeelz, "Heelz", HeelzControlService.IsHeelzDetected, "Heels per character, switched by pose tags", DrawHeelzCard);
#endif
            y = Card(w, y, CardPe, PePoseCompatService.PluginDisplayName, PePoseCompatService.IsPeDetected, "Breast/butt physics stored in poses", DrawPeCard);
            y = Card(w, y, CardNgw, "NextGen Workspace", Integration.NgwPoseButtonPatch.IsNgwLoaded, "Its Poses button opens this browser", DrawNgwCard);
            y = Card(w, y, CardTranslator, "XUnity AutoTranslator", StudioAutoTranslation.IsAvailable, "Translated Japanese/Chinese names", DrawTranslatorCard);
            return y;
        }

        private float Card(float w, float y, string key, string title, bool found, string summary, Func<float, float, float> body)
        {
            bool open = _openCards.Contains(key);
            float headH = Kit.S(40);
            Rect head = new Rect(0, y, w, headH);
            bool hover = Kit.Hover(head);
            if (Event.current.type == EventType.Repaint)
            {
                Gfx.Rect(head, hover ? Kit.CardHover : Kit.CardBg, Kit.T.RadiusChip);
                Icons.Draw(new Rect(Kit.S(6), y + Kit.S(13), Kit.S(14), Kit.S(14)), open ? "chevron-down" : "chevron-right", Kit.TextDim);
                float tx = Kit.S(26), tw = w - tx - Kit.S(78);
                Gfx.Text(new Rect(tx, y + Kit.S(3), tw, Kit.S(18)), Kit.Fit(title, Kit.Body, tw), Kit.Style(Kit.T.FontSize, true), Kit.Text);
                Gfx.Text(new Rect(tx, y + Kit.S(21), w - tx - Kit.S(8), Kit.S(15)), Kit.Fit(summary, Kit.Small, w - tx - Kit.S(8)), Kit.Small, Kit.TextDim);
                Color dot = found ? new Color(0.35f, 0.85f, 0.45f, 1f) : Kit.TextDim;
                Rect sr = new Rect(w - Kit.S(76), y + Kit.S(4), Kit.S(70), Kit.S(16));
                Gfx.Rect(new Rect(sr.x, sr.y + Kit.S(4), Kit.S(8), Kit.S(8)), dot, Kit.S(4));
                Gfx.Text(new Rect(sr.x + Kit.S(12), sr.y, sr.width - Kit.S(12), sr.height), found ? "found" : "not found", Kit.Small, found ? Kit.Text : Kit.TextDim);
            }
            if (Widgets.Clicked(head))
            {
                if (open) _openCards.Remove(key); else _openCards.Add(key);
                open = !open;
            }
            y += headH + Kit.S(4);
            if (open)
            {
                y = body(w, y) + Kit.S(6);
            }
            return y + Kit.S(4);
        }

        private float NotInstalled(float w, float y, string what)
        {
            Gfx.Text(new Rect(0, y, w, Kit.S(36)), what, Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            return y + Kit.S(40);
        }

        // ---------------------------------------------------------------- Heelz

#if HS2 || AI
        private float _heelzRefreshAt;
        private readonly List<(OCIChar oci, HeelzCharacterState state, HeelzMode mode)> _heelzRows = new List<(OCIChar, HeelzCharacterState, HeelzMode)>();

        private void RefreshHeelzRows(bool force)
        {
            if (!force && Time.realtimeSinceStartup < _heelzRefreshAt) return;
            _heelzRefreshAt = Time.realtimeSinceStartup + 0.5f;
            HeelzControlService.CleanupDestroyedCharacters();
            _heelzRows.Clear();
            foreach (var p in StudioCharacterSelection.GetSceneCharacters())
            {
                if (p.Oci?.charInfo == null) continue;
                _heelzRows.Add((p.Oci, HeelzControlService.GetCharacterState(p.Oci), HeelzControlService.GetMode(p.Oci.charInfo)));
            }
        }

        private float DrawHeelzCard(float w, float y)
        {
            if (!HeelzControlService.IsHeelzDetected)
                return NotInstalled(w, y, "HS2Heelz / AIHeelz is not installed. With it, heels can be switched per character here and by pose tags.");
            RefreshHeelzRows(false);
            Widgets.Section(new Rect(0, y, w, Kit.S(18)), "CHARACTERS");
            y += Kit.S(22);
            if (_heelzRows.Count == 0)
            {
                Widgets.Label(new Rect(0, y, w, Kit.S(18)), "No characters in the scene.", dim: true, small: true);
                y += Kit.S(24);
            }
            float segW = Mathf.Min(Kit.S(132), w * 0.5f);
            for (int i = 0; i < _heelzRows.Count; i++)
            {
                var (oci, st, mode) = _heelzRows[i];
                float rh = Kit.S(38);
                Rect row = new Rect(0, y, w, rh);
                bool selected = C.SelectedChars.Contains(oci);
                if (Event.current.type == EventType.Repaint)
                {
                    Gfx.Rect(row, selected ? Kit.Accent * new Color(1, 1, 1, 0.16f) : Kit.CardBg, Kit.T.RadiusChip);
                    Icons.Draw(new Rect(Kit.S(6), y + Kit.S(12), Kit.S(14), Kit.S(14)), "footprints", st.HeelzActive ? Kit.Accent : Kit.TextDim);
                    float tw = w - segW - Kit.S(34);
                    Gfx.Text(new Rect(Kit.S(26), y + Kit.S(2), tw, Kit.S(18)), Kit.Fit(st.DisplayName, Kit.Body, tw), Kit.Body, Kit.Text);
                    string sub = !st.ShoesOn ? "no shoes" : st.HeelzActive ? "heels on · " + st.HeelLabel : "heels off";
                    if (mode == HeelzMode.Auto) sub = "auto · " + sub;
                    Gfx.Text(new Rect(Kit.S(26), y + Kit.S(20), tw, Kit.S(15)), Kit.Fit(sub, Kit.Small, tw), Kit.Small, Kit.TextDim);
                }
                int cur = (int)mode;
                int nm = Widgets.Tabs(new Rect(w - segW - Kit.S(4), y + Kit.S(7), segW, Kit.S(24)), HeelzModeNames, cur);
                if (nm != cur)
                {
                    HeelzControlService.SetMode(oci.charInfo, (HeelzMode)nm);
                    RefreshHeelzRows(true);
                }
                if (Kit.Hover(new Rect(0, y, w - segW - Kit.S(8), rh)))
                    Tooltip.Set(row, "Auto: the tag rules below decide when a pose is applied.\nOn / Off: pinned — the rules leave this character alone.");
                y += rh + Kit.S(3);
            }
            y += Kit.S(6);
            y = TagEditor(w, y, HeelzControlService.HeelsOffTags.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList(), _ => true, (t, add) =>
            {
                var s = new HashSet<string>(HeelzControlService.HeelsOffTags, StringComparer.OrdinalIgnoreCase);
                if (add) s.Add(t); else s.Remove(t);
                HeelzControlService.SetHeelsOffTags(s);
            }, "HEELS OFF FOR POSES TAGGED", "pb_heelz_off");
            y = TagEditor(w, y, HeelzControlService.HeelsOnTags.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList(), _ => true, (t, add) =>
            {
                var s = new HashSet<string>(HeelzControlService.HeelsOnTags, StringComparer.OrdinalIgnoreCase);
                if (add) s.Add(t); else s.Remove(t);
                HeelzControlService.SetHeelsOnTags(s);
            }, "HEELS ON FOR POSES TAGGED", "pb_heelz_on");
            Gfx.Text(new Rect(0, y, w, Kit.S(34)), "\"Off\" rules win when a pose matches both. Only characters on Auto follow the rules.",
                Kit.Style(Kit.T.FontSizeSmall, false, TextAnchor.UpperLeft, wrap: true), Kit.TextDim);
            return y + Kit.S(36);
        }
#endif

        // ---------------------------------------------------------------- other plugins

        private float DrawPeCard(float w, float y)
        {
            if (!PePoseCompatService.IsPeDetected)
                return NotInstalled(w, y, PePoseCompatService.PluginDisplayName + " is not installed. With it, its Advanced Mode breast/butt physics can be saved into poses.");
            if (PePoseCompatService.IncludeBreastButtInPoses is { } pe)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Save breast/butt physics into poses", pe.Value,
                    tooltip: "Gravity and force from " + PePoseCompatService.PluginDisplayName + "'s Advanced Mode go into the pose file and come back on apply");
                if (v != pe.Value) pe.Value = v;
                y += Kit.S(24);
            }
            return y;
        }

        private float DrawNgwCard(float w, float y)
        {
            if (PoseBrowserNextConfig.NgwPoseButtonRedirect is { } ngw)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Its Poses button opens this browser", ngw.Value,
                    tooltip: "Needs NextGen Workspace (and Global Search, which provides that button)");
                if (v != ngw.Value) ngw.Value = v;
                y += Kit.S(24);
            }
            if (!Integration.NgwPoseButtonPatch.IsNgwLoaded)
                y = NotInstalled(w, y, "NextGen Workspace is not installed — the setting applies once it is.");
            return y;
        }

        private float DrawTranslatorCard(float w, float y)
        {
            if (!StudioAutoTranslation.IsAvailable)
                y = NotInstalled(w, y, "XUnity AutoTranslator is not installed. With it, Japanese and Chinese folder and pose names are shown translated.");
            if (PoseBrowserNextConfig.TranslateNames is { } tn)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Translate Japanese/Chinese names", tn.Value,
                    tooltip: "Uses XUnity AutoTranslator's online translation; results are cached");
                if (v != tn.Value) tn.Value = v;
                y += Kit.S(24);
            }
            if (PoseBrowserNextConfig.ShowTranslatedNames is { } sn)
            {
                bool v = Widgets.Toggle(new Rect(0, y, w, Kit.S(20)), "Show translated names", sn.Value);
                if (v != sn.Value) sn.Value = v;
                y += Kit.S(24);
            }
            return y;
        }
    }
}
