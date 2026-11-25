using System;
using CasinoAR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class DrainGateSceneBuilder
{
    internal const string PrefabPath = "Assets/CasinoAR/Prefabs/DrainGate.prefab";
    internal const string PreviewPath = "Assets/CasinoAR/Art/DrainGatePreview.png";
    const string ZeusPath = "Assets/CasinoAR/Art/DrainGateZeus.png";

    [MenuItem("Casino AR/Prepare Gates of Žumpizmus")]
    public static void Prepare()
    {
        string scenePath = BlackjackSceneBuilder.ScenePath;
        var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(scenePath) : SceneManager.GetActiveScene();
        if (scene.path != scenePath)
            throw new InvalidOperationException("Open SampleScene before preparing Gates of Žumpizmus.");

        var font = BlackjackSceneBuilder.GetFont();
        var zeus = AssetDatabase.LoadAssetAtPath<Sprite>(ZeusPath);
        if (!zeus)
            throw new InvalidOperationException("The Gates of Žumpizmus Zeus sprite is missing.");

        var root = new GameObject("Gates of Žumpizmus");
        GameObject prefab;
        try
        {
            root.AddComponent<DrainGateMachine>().Configure(font);
            root.GetComponent<DrainGateCelebration>().Configure(zeus);
            BlackjackTableBuilder.ConfigureManipulation(root,
                new Vector3(DrainGateCabinetArt.Width, DrainGateCabinetArt.Height, DrainGateCabinetArt.Depth));
            root.GetComponent<BoxCollider>().center += Vector3.forward * .06f;
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (!prefab)
                throw new InvalidOperationException("Could not save the Gates of Žumpizmus prefab.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        DrainGateHud hud = null;
        var preview = BlackjackTableBuilder.RenderPreview(prefab, PreviewPath, 1.24f,
            initialize: model =>
            {
                model.GetComponent<DrainGateCabinetArt>().Initialize(font);
                hud = new DrainGateHud(model.transform, font);
                using var game = new DrainGateGame(new CasinoWallet(500), new System.Random(7));
                hud.Refresh(game, true);
                Canvas.ForceUpdateCanvases();
            },
            release: model =>
            {
                hud?.Dispose();
                model.GetComponent<DrainGateCabinetArt>().ReleaseGeneratedAssets();
            },
            cameraPosition: new Vector3(1.15f, 1.82f, 3.65f), lookAt: new Vector3(0f, 1.06f, 0f));
        if (!preview)
            throw new InvalidOperationException("Could not render the Gates of Žumpizmus menu icon.");

        var blackjack = AssetDatabase.LoadAssetAtPath<GameObject>(BlackjackTableBuilder.PrefabPath);
        var roulette = AssetDatabase.LoadAssetAtPath<GameObject>(RouletteSceneBuilder.PrefabPath);
        BlackjackSceneBuilder.ConfigureSpawnMenu(scene, blackjack, roulette, font);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the Gates of Žumpizmus placement menu.");
        AssetDatabase.SaveAssets();
    }
}
