#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

internal static class FruitClubHandIosBuild
{
    [PostProcessBuild]
    public static void LinkVision(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS)
            return;

        string projectPath = PBXProject.GetPBXProjectPath(path);
        var project = new PBXProject();
        project.ReadFromFile(projectPath);
        project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "Vision.framework", false);
        project.WriteToFile(projectPath);
    }
}
#endif
