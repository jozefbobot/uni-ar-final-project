using System;
using CasinoAR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class RouletteSceneBuilder
{
    internal const string ScenePath = "Assets/Scenes/SampleScene.unity";
    internal const string PrefabPath = "Assets/CasinoAR/Prefabs/RouletteTable.prefab";
    internal const string PreviewPath = "Assets/CasinoAR/Art/RouletteTablePreview.png";

    [MenuItem("Casino AR/Prepare Roulette Table")]
    public static void Prepare()
    {
        var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(ScenePath) : SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open SampleScene before preparing the roulette table.");

        var font = BlackjackSceneBuilder.GetFont();
        var root = new GameObject("RouletteTable");
        GameObject prefab;
        try
        {
            var table = root.AddComponent<RouletteTable>();
            table.Configure(font);
            BlackjackTableBuilder.ConfigureManipulation(root,
                new Vector3(RouletteWheel.TableWidth, RouletteWheel.TableHeight, RouletteWheel.TableDepth));
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (prefab == null)
                throw new InvalidOperationException("Could not save the roulette table prefab.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        var preview = BlackjackTableBuilder.RenderPreview(prefab, PreviewPath, 1.29f,
            model =>
            {
                model.GetComponent<RouletteWheel>().Initialize(font);
                var hud = new RouletteHud(model.transform, font);
                using var game = new RouletteGame(new CasinoWallet(500));
                hud.SetAvailable(true);
                hud.Refresh(game);
                Canvas.ForceUpdateCanvases();
            },
            model => model.GetComponent<RouletteWheel>().ReleaseGeneratedAssets());
        if (!preview)
            throw new InvalidOperationException("Could not render the roulette menu icon.");

        var blackjack = AssetDatabase.LoadAssetAtPath<GameObject>(BlackjackTableBuilder.PrefabPath);
        BlackjackSceneBuilder.ConfigureSpawnMenu(scene, blackjack, prefab, font);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the roulette placement menu.");
        AssetDatabase.SaveAssets();
    }
}
