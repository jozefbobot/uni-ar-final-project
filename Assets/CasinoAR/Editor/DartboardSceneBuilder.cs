using System;
using CasinoAR;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

internal static class DartboardSceneBuilder
{
    internal const string PrefabPath = "Assets/CasinoAR/Prefabs/Dartboard.prefab";
    internal const string PreviewPath = "Assets/CasinoAR/Art/DartboardPreview.png";

    [MenuItem("Casino AR/Prepare Darts")]
    public static void Prepare()
    {
        string scenePath = BlackjackSceneBuilder.ScenePath;
        var scene = Application.isBatchMode ? EditorSceneManager.OpenScene(scenePath) : SceneManager.GetActiveScene();
        if (scene.path != scenePath)
            throw new InvalidOperationException("Open SampleScene before preparing the dartboard.");

        var font = BlackjackSceneBuilder.GetFont();
        var root = new GameObject("Dartboard");
        GameObject prefab;
        try
        {
            root.AddComponent<Dartboard>().Configure(font);
            ConfigurePinchScaling(root);
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (!prefab)
                throw new InvalidOperationException("Could not save the dartboard prefab.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        DartboardHud hud = null;
        var preview = BlackjackTableBuilder.RenderPreview(prefab, PreviewPath, .70f,
            initialize: model =>
            {
                model.GetComponent<DartboardArt>().Initialize(font);
                hud = new DartboardHud(model.transform, font);
                hud.Refresh(new DartsRound(), 501, true, DartsBotDifficulty.Medium, true, false);
                Canvas.ForceUpdateCanvases();
            },
            release: model =>
            {
                hud?.Dispose();
                model.GetComponent<DartboardArt>().ReleaseGeneratedAssets();
            },
            cameraPosition: new Vector3(.29f, .19f, 2.25f), lookAt: new Vector3(0f, -.108f, 0f));
        if (!preview)
            throw new InvalidOperationException("Could not render the dartboard menu icon.");

        var blackjack = AssetDatabase.LoadAssetAtPath<GameObject>(BlackjackTableBuilder.PrefabPath);
        var roulette = AssetDatabase.LoadAssetAtPath<GameObject>(RouletteSceneBuilder.PrefabPath);
        BlackjackSceneBuilder.ConfigureSpawnMenu(scene, blackjack, roulette, font);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the dartboard placement menu.");
        AssetDatabase.SaveAssets();
    }

    internal static void ConfigurePinchScaling(GameObject root)
    {
        // Keep the grab bounds on the board face, between the controls and score displays.
        BlackjackTableBuilder.ConfigureManipulation(root, new Vector3(.66f, .62f, .06f));
        root.GetComponent<BoxCollider>().center = new Vector3(0f, 0f, .03f);
        var grab = root.GetComponent<XRGrabInteractable>();
        grab.trackPosition = false;
        grab.trackRotation = false;
        root.GetComponent<ARTransformer>().objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Vertical;
    }

    internal static void ConfigurePlacement(ObjectSpawner spawner, ARPlaneManager planes)
    {
        var placement = spawner.GetComponent<SingleMachinePlacement>();
        var trigger = placement ? placement.spawnTrigger : null;
        if (!trigger || !planes)
            throw new InvalidOperationException("Dart placement requires the casino spawn trigger and AR plane manager.");

        planes.requestedDetectionMode |= PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
        var spawnEvent = new UnityEvent<Vector3, Vector3>();
        UnityEventTools.AddPersistentListener(spawnEvent, placement.PlaceSelectedObject);
        trigger.objectSpawnTriggered = spawnEvent;
        EditorUtility.SetDirty(trigger);
        EditorUtility.SetDirty(planes);
    }
}
