using System.Collections.Generic;
using UnityEngine;

namespace HS2SandboxPlugin
{
    // TEMPORARY (PoseBrowser Next, Task 0): the AI partials were removed; these inert members keep the legacy
    // window compiling until it is deleted in Task 19. Nothing here does anything.
    public partial class PoseBrowserWindow
    {
        private const int IndexWindowId = SandboxImguiWindowIds.PoseBrowser.Index;
        private float IndexPaneDefaultWidth => 0f;
        private bool _showIndexPane;
        private Rect _indexWindowRect;
        private bool _aiSearchActive;
        private bool _aiSearchEnabled;
        private bool _aiLinkFolderActive;
        private bool _aiLinkFolderIsTemp;
        private string _aiLinkFolderTitle = "";
        private bool AiSearchActive => false;

        private void InitIndexPane() { }
        private void DrawIndexTopBarButton() { }
        private void DrawIndexWindowContent(int id) { }
        private void InvalidateAiSearchAllowlist() { }
        private void ApplyAiSearchIntersection() { }
        private void SubmitUnifiedAiSearch() { }
        private void DrawAiToggleAndStatusInFilterBar() { }
        private string BuildAiStatusLine() => "";
        private void DrawStudioAiDebugOptionsSection(GUIStyle wrap) { }
        private void TriggerIndexSelection(IList<PoseGridItem> selected) { }
        private void ActivateAiLinkFolderView() { }
        private void DrawAiLinkFolderTreeRow() { }
        private void DrawAiLinkFolderActions() { }
        private bool IsCurrentPermanentLinkFolder(out string folderPath) { folderPath = ""; return false; }
        private void DuplicateLinksHere(IList<PoseGridItem> selected) { }
        private void RemoveSelectedPoseLinks(IList<PoseGridItem> selected) { }
        private void DeactivateAiLinkFolderViewIfNeeded() { }

        private List<PoseGridItem> GetSelectedLibraryItems()
        {
            var list = new List<PoseGridItem>();
            if (_filteredItems == null) return list;
            foreach (var item in _filteredItems)
                if (item != null && item.IsSelected && string.IsNullOrEmpty(item.ImportPackEntryId) && !string.IsNullOrEmpty(item.FilePath))
                    list.Add(item);
            return list;
        }

        internal List<string> GetSelectedLibraryRelativePaths()
        {
            var list = new List<string>();
            string root = _dataService.PoseRootPath;
            foreach (var it in GetSelectedLibraryItems())
            {
                string rel = it.RelativePath(root);
                if (!string.IsNullOrEmpty(rel)) list.Add(rel);
            }
            return list;
        }

        internal List<string> GetSelectedLibraryAbsolutePaths()
        {
            var list = new List<string>();
            foreach (var it in GetSelectedLibraryItems()) list.Add(it.FilePath);
            return list;
        }
    }
}

namespace HS2SandboxPlugin
{
    // TEMPORARY (Task 0): inert stand-in for the removed StudioAI bridge; deleted with the legacy window (Task 19).
    internal static class StudioAiInterop
    {
        public static bool IsPluginLoaded => false;
        public static bool IsTypePresent => false;
        public static bool IsIndexBusy => false;
    }
}
