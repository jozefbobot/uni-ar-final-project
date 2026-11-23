using System;
using CasinoAR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class GreyhoundSceneBuilder
{
    internal const string PrefabPath = "Assets/CasinoAR/Prefabs/GreyhoundTrack.prefab";
    internal const string PreviewPath = "Assets/CasinoAR/Art/GreyhoundTrackPreview.png";

    [MenuItem("Casino AR/Prepare Greyhound Track")]
    public static void Prepare()
    {
        string scenePath = BlackjackSceneBuilder.ScenePath;
        var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(scenePath) : SceneManager.GetActiveScene();
        if (scene.path != scenePath)
            throw new InvalidOperationException("Open SampleScene before preparing the greyhound track.");

        var font = BlackjackSceneBuilder.GetFont();
        var root = new GameObject("GreyhoundTrack");
        GameObject prefab;
        try
        {
            root.AddComponent<GreyhoundRaceTrack>().Configure(font);
            BlackjackTableBuilder.ConfigureManipulation(root, new Vector3(
                GreyhoundTrackVisuals.TrackWidth, GreyhoundTrackVisuals.CollisionHeight, GreyhoundTrackVisuals.TrackDepth));
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (!prefab)
                throw new InvalidOperationException("Could not save the greyhound track prefab.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        var preview = BlackjackTableBuilder.RenderPreview(prefab, PreviewPath, 1.46f,
            initialize: model =>
            {
                model.GetComponent<GreyhoundTrackVisuals>().Initialize(font);
                var hud = new GreyhoundRaceHud(model.transform, font);
                using var race = new GreyhoundRace(new CasinoWallet(500));
                hud.SetAvailable(true);
                hud.Refresh(race);
                Canvas.ForceUpdateCanvases();
            },
            release: model => model.GetComponent<GreyhoundTrackVisuals>().ReleaseGeneratedAssets(),
            cameraPosition: new Vector3(1.70f, 3.15f, 2.75f), lookAt: new Vector3(0f, .10f, .19f));
        if (!preview)
            throw new InvalidOperationException("Could not render the greyhound menu icon.");

        var blackjack = AssetDatabase.LoadAssetAtPath<GameObject>(BlackjackTableBuilder.PrefabPath);
        var roulette = AssetDatabase.LoadAssetAtPath<GameObject>(RouletteSceneBuilder.PrefabPath);
        BlackjackSceneBuilder.ConfigureSpawnMenu(scene, blackjack, roulette, font);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the greyhound placement menu.");
        AssetDatabase.SaveAssets();
    }
}
