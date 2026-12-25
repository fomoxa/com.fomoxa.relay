using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Fomoxa.Relay.Editor
{
    internal sealed class RoomTokenInBuilds : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            foreach (string found in AssetDatabase.FindAssets($"t:{nameof(FomoxaRelaySettings)}"))
            {
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<FomoxaRelaySettings>(AssetDatabase.GUIDToAssetPath(found)));
            }

            FomoxaRelaySettings.LeavesOutRoomToken = report.summary.platform == BuildTarget.WebGL;
            EditorApplication.update -= PutBackAfterBuild;
            EditorApplication.update += PutBackAfterBuild;
        }

        public void OnPostprocessBuild(BuildReport report) => PutBack();

        private static void PutBackAfterBuild()
        {
            if (!BuildPipeline.isBuildingPlayer)
            {
                PutBack();
            }
        }

        private static void PutBack()
        {
            FomoxaRelaySettings.LeavesOutRoomToken = false;
            EditorApplication.update -= PutBackAfterBuild;
        }
    }
}
