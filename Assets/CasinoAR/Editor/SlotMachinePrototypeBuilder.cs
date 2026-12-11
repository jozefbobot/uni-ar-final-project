using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasinoAR;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Interaction.Toolkit.AR.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Samples.ARStarterAssets;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using UnityEngine.XR.Templates.AR;
using Object = UnityEngine.Object;

// Rebuilds the small, code-native cabinet and connects it to the existing AR template.
// Menu commands are also available for subsequent project work.
[InitializeOnLoad]
internal static class SlotMachinePrototypeBuilder
{
    const string Root = "Assets/CasinoAR";
    const string PrefabPath = Root + "/Prefabs/SlotMachine.prefab";
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string Request = "Temp/CasinoSlotMachine.request";
    const string Result = "Temp/CasinoSlotMachine.result.json";
    const string Preview = Root + "/Art/SlotMachinePreview.png";
    static double s_NextPoll;

    static SlotMachinePrototypeBuilder() => EditorApplication.update += Poll;

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < s_NextPoll)
            return;
        s_NextPoll = EditorApplication.timeSinceStartup + 1;
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            BuildPipeline.isBuildingPlayer || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        var command = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        try
        {
            if (command == "prepare") Prepare();
            else if (command == "build") BuildAndroid();
            else throw new InvalidOperationException("Unknown prototype command: " + command);
        }
        catch (Exception e)
        {
            File.WriteAllText(Result, JsonUtility.ToJson(new Outcome { success = false, message = e.ToString() }, true));
            Debug.LogException(e);
        }
    }

    [MenuItem("Casino AR/Prepare Slot Machine")]
    static void Prepare()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open " + ScenePath + " before preparing the prototype.");
        Directory.CreateDirectory("Builds/Backups");
        const string backup = "Builds/Backups/SampleScene.before-slot-machine.unity";
        if (!File.Exists(backup)) File.Copy(ScenePath, backup);
        var prefab = BuildCabinet();
        ConfigureScene(scene, prefab);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Validate(scene, prefab);
        File.WriteAllText(Result, JsonUtility.ToJson(new Outcome
        {
            success = true, message = "Prefab, preview and AR scene prepared and validated.",
            path = PrefabPath
        }, true));
        Debug.Log("[CasinoAR] Slot machine prefab and placement scene prepared and validated.");
    }

    public static void RebuildCabinet() => BuildCabinet();

    static GameObject BuildCabinet()
    {
        foreach (var folder in new[] { "Materials", "Meshes", "Prefabs", "Art" })
            Directory.CreateDirectory(Root + "/" + folder);
        AssetDatabase.Refresh();

        var cabinet = CreateCabinet();
        GameObject prefab;
        try { prefab = PrefabUtility.SaveAsPrefabAsset(cabinet, PrefabPath); }
        finally { Object.DestroyImmediate(cabinet); }
        if (prefab == null) throw new InvalidOperationException("Could not save slot machine prefab.");
        RenderPreview(prefab);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    static Material Material(string name, string hex, float metallic = 0, float smoothness = .35f)
    {
        string path = Root + "/Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        ColorUtility.TryParseHtmlString(hex, out var color);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject CreateCabinet()
    {
        var root = new GameObject("SlotMachine");
        var ink = Material("Ink", "#151A26", .2f);
        var plum = Material("Plum", "#442B58", .3f);
        var gold = Material("Gold", "#DDB363", .65f, .55f);
        var cream = Material("Ivory", "#F4EBD9");
        var cyan = Material("Accent", "#64D6CC", .1f);
        var pieces = new List<GameObject>();

        void Box(string name, Material mat, float x, float y, float z, float w, float h, float d)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(root.transform, false);
            obj.transform.localPosition = new Vector3(x, y, z);
            obj.transform.localScale = new Vector3(w, h, d);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            pieces.Add(obj);
        }
        Box("Foot", ink, 0, .04f, 0, .66f, .08f, .67f);
        Box("Foot trim", gold, 0, .085f, .005f, .63f, .018f, .64f);
        Box("Lower cabinet", ink, 0, .49f, 0, .59f, .81f, .57f);
        Box("Left panel", plum, -.296f, .49f, 0, .02f, .78f, .55f);
        Box("Right panel", plum, .296f, .49f, 0, .02f, .78f, .55f);
        Box("Front door", plum, 0, .46f, .291f, .52f, .67f, .018f);
        Box("Door left trim", gold, -.25f, .46f, .305f, .012f, .64f, .008f);
        Box("Door right trim", gold, .25f, .46f, .305f, .012f, .64f, .008f);
        Box("Door top trim", gold, 0, .78f, .305f, .51f, .012f, .008f);
        Box("Payout bezel", gold, 0, .31f, .312f, .34f, .12f, .025f);
        Box("Payout opening", ink, 0, .32f, .331f, .29f, .07f, .018f);
        Box("Payout tray", ink, 0, .265f, .355f, .35f, .025f, .1f);
        Box("Upper cabinet", plum, 0, 1.25f, -.018f, .61f, .65f, .51f);
        Box("Screen surround", gold, 0, 1.265f, .247f, .568f, .49f, .028f);
        Box("Screen inset", ink, 0, 1.265f, .266f, .536f, .459f, .018f);
        Box("Screen accent", cyan, 0, 1.455f, .28f, .48f, .009f, .012f);
        Box("Header", gold, 0, 1.62f, -.003f, .66f, .2f, .54f);
        Box("Header face", ink, 0, 1.62f, .273f, .61f, .152f, .016f);
        Box("Header crown", plum, 0, 1.731f, -.003f, .63f, .022f, .51f);
        Box("Control deck", gold, 0, .94f, .075f, .66f, .12f, .75f);
        Box("Control surface", ink, 0, 1.007f, .083f, .625f, .018f, .718f);

        foreach (float x in new[] { -.175f, 0f, .175f })
            Box("Reel", cream, x, SlotMachineReels.ReelCenterY, .293f, .156f, .272f, .022f);
        // Combine decorative geometry by material: a handful of draw calls on the tablet.
        foreach (var group in pieces.GroupBy(x => x.GetComponent<MeshRenderer>().sharedMaterial))
        {
            var mesh = new Mesh { name = "Slot_" + group.Key.name };
            mesh.CombineMeshes(group.Select(x => new CombineInstance
            {
                mesh = x.GetComponent<MeshFilter>().sharedMesh,
                transform = root.transform.worldToLocalMatrix * x.transform.localToWorldMatrix
            }).ToArray(), true, true);
            string meshPath = Root + "/Meshes/" + mesh.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var visual = new GameObject(group.Key.name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(root.transform, false);
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            visual.GetComponent<MeshRenderer>().sharedMaterial = group.Key;
        }
        foreach (var piece in pieces) Object.DestroyImmediate(piece);

        Label(root, "Brand", "FRUIT CLUB", 0, 1.626f, .287f, .57f, .12f, 6.7f, new Color(.96f, .8f, .47f));
        Label(root, "Cabinet mark", "CASINO AR", 0, .58f, .309f, .43f, .1f, 4.7f, new Color(.96f, .8f, .47f));

        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, .871f, .0525f);
        collider.size = new Vector3(.66f, 1.742f, .795f);
        var grab = root.AddComponent<XRGrabInteractable>();
        grab.colliders.Add(collider);
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = false;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.addDefaultGrabTransformers = false;
        var transformer = root.AddComponent<ARTransformer>();
        transformer.objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Horizontal;
        transformer.useInteractorOrientation = false;
        BlackjackTableBuilder.ConfigureScaling(grab, transformer);
        grab.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
        grab.startingMultipleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
        root.AddComponent<SlotMachine>().Configure(BlackjackSceneBuilder.GetFont());
        root.GetComponent<SlotMachineEffects>().Configure(Shader.Find("Universal Render Pipeline/Unlit"));
        return root;
    }

    static void Label(GameObject root, string name, string text, float x, float y, float z,
        float width, float height, float size, Color color)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(root.transform, false);
        obj.transform.localPosition = new Vector3(x, y, z);
        obj.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var label = obj.AddComponent<TextMeshPro>();
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (label.font == null) throw new InvalidOperationException("The existing TMP font is missing.");
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(width, height);
        label.ForceMeshUpdate(true, true);
        var bounds = label.textBounds;
        float scale = Mathf.Min(width / Mathf.Max(bounds.size.x, .001f), height / Mathf.Max(bounds.size.y, .001f));
        obj.transform.localScale = Vector3.one * scale;
        obj.transform.localPosition -= obj.transform.localRotation * (bounds.center * scale);
    }

    static void ConfigureScene(Scene scene, GameObject prefab)
    {
        var all = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Transform>(true)).ToArray();
        var spawner = all.Select(x => x.GetComponent<ObjectSpawner>()).FirstOrDefault(x => x != null);
        if (spawner == null) throw new InvalidOperationException("Existing AR object spawner is missing.");
        var trigger = spawner.GetComponent<ARInteractorSpawnTrigger>();
        if (trigger == null) throw new InvalidOperationException("Existing AR spawn trigger is missing.");
        var table = AssetDatabase.LoadAssetAtPath<GameObject>(BlackjackTableBuilder.PrefabPath);
        spawner.spawnOptionIndex = 0;
        spawner.applyRandomAngleAtSpawn = false;
        trigger.requireHorizontalUpSurface = true;
        var limiter = spawner.GetComponent<SingleMachinePlacement>();
        if (limiter == null) limiter = spawner.gameObject.AddComponent<SingleMachinePlacement>();
        limiter.objectSpawner = spawner;
        limiter.spawnTrigger = trigger;
        var planeManager = all.Select(x => x.GetComponent<ARPlaneManager>()).FirstOrDefault(x => x != null);
        if (planeManager == null) throw new InvalidOperationException("Existing AR plane manager is missing.");
        planeManager.requestedDetectionMode = PlaneDetectionMode.Horizontal;
        EditorUtility.SetDirty(spawner);
        EditorUtility.SetDirty(trigger);
        EditorUtility.SetDirty(limiter);
        EditorUtility.SetDirty(planeManager);

        var button = all.First(x => x.name == "Button (Cube)" || x.name == "Button (Slot Machine)");
        button.name = "Button (Slot Machine)";
        if (table)
        {
            var roulette = AssetDatabase.LoadAssetAtPath<GameObject>(RouletteSceneBuilder.PrefabPath);
            BlackjackSceneBuilder.ConfigureSpawnMenu(scene, table, roulette, BlackjackSceneBuilder.GetFont());
        }
        else
        {
            spawner.objectPrefabs = new List<GameObject> { prefab };
            foreach (Transform sibling in button.parent)
                if (sibling.name.StartsWith("Button (", StringComparison.Ordinal))
                    sibling.gameObject.SetActive(sibling == button);

            var icon = button.GetComponentsInChildren<UnityEngine.UI.Image>(true).First(x => x.name == "ObjectIcon");
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Preview);
            icon.preserveAspect = true;
            EditorUtility.SetDirty(icon);
        }
        ConfigureScalingInput(scene, trigger);
    }

    internal static void ConfigureScalingInput(Scene scene, ARInteractorSpawnTrigger trigger)
    {
        var ray = trigger.arInteractor.GetComponent<ScreenSpaceRayPoseDriver>();
        if (!ray.TryGetComponent<PinchRayTarget>(out _))
            ray.gameObject.AddComponent<PinchRayTarget>();

        // The AR template's dedicated spawn action listens for taps. Pinches also count as selections.
        var tapAction = ray.tapStartPositionInput.inputActionReference;
        var spawnAction = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(tapAction))
            .OfType<InputActionReference>()
            .First(reference => reference.action?.actionMap == tapAction.action.actionMap && reference.action.name == "Spawn Object");
        trigger.spawnTriggerType = ARInteractorSpawnTrigger.SpawnTriggerType.InputAction;
        var spawnInput = trigger.spawnObjectInput;
        spawnInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputActionReference;
        spawnInput.inputActionReferencePerformed = spawnAction;
        spawnInput.inputActionReferenceValue = spawnAction;
        EditorUtility.SetDirty(trigger);

        var goals = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GoalManager>(true)).FirstOrDefault();
        if (goals != null && goals.stepList.Count > 3)
        {
            var step = goals.stepList[3].stepObject;
            foreach (var text in step.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.name == "Title Text") text.text = "Zmena veľkosti";
                if (text.name == "Description Text") text.text = "Na objekte roztiahni alebo stiahni dva prsty.";
                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
            }
            foreach (var child in step.GetComponentsInChildren<Transform>(true))
            {
                if (child == step.transform || child.name != "Scale Object") continue;
                child.gameObject.SetActive(true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
            }
        }
    }

    static void RenderPreview(GameObject prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var previous = RenderTexture.active;
        var rt = new RenderTexture(800, 1000, 24, RenderTextureFormat.ARGB32);
        Texture2D image = null;
        GameObject model = null;
        Camera camera = null;
        try
        {
            model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            var font = BlackjackSceneBuilder.GetFont();
            model.GetComponent<SlotMachineReels>().Initialize(font);
            model.GetComponent<SlotMachineEffects>().Initialize();
            using var game = new SlotMachineGame(new CasinoWallet(500));
            var hud = new SlotMachineHud(model.transform, font);
            hud.Refresh(game, true);
            Canvas.ForceUpdateCanvases();
            BlackjackTableBuilder.SetPreviewMaterialColors(model);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            var cameraObject = new GameObject("Preview Camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            camera = cameraObject.GetComponent<Camera>();
            camera.cameraType = CameraType.Game;
            camera.scene = scene;
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            camera.transform.position = new Vector3(2.1f, 1.9f, 3.7f);
            camera.transform.LookAt(new Vector3(0, .86f, 0));
            camera.fieldOfView = 30;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .068f, .10f);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 20;
            camera.targetTexture = rt;
            Light Light(string name, Vector3 rotation, float intensity, Color color)
            {
                var obj = new GameObject(name, typeof(UnityEngine.Light));
                SceneManager.MoveGameObjectToScene(obj, scene);
                obj.transform.rotation = Quaternion.Euler(rotation);
                var light = obj.GetComponent<UnityEngine.Light>();
                light.type = LightType.Directional;
                light.intensity = intensity;
                light.color = color;
                light.cullingMask = 1 << 31;
                return light;
            }
            Light("Key", new Vector3(38, -145, 0), 2.6f, new Color(1, .9f, .77f));
            Light("Fill", new Vector3(25, 35, 0), 1.4f, new Color(.65f, .79f, 1));
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture.active = rt;
            image = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Preview, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null) Object.DestroyImmediate(image);
            if (camera)
                camera.targetTexture = null;
            if (model)
            {
                model.GetComponent<SlotMachineReels>().ReleaseGeneratedAssets();
                model.GetComponent<SlotMachineEffects>().ReleaseGeneratedAssets();
            }
            rt.Release();
            Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.ImportAsset(Preview, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Preview);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
    }

    static void Validate(Scene scene, GameObject prefab)
    {
        var grab = prefab.GetComponent<XRGrabInteractable>();
        var transformer = prefab.GetComponent<ARTransformer>();
        var box = prefab.GetComponent<BoxCollider>();
        if (grab == null || !grab.trackScale || transformer == null || transformer.minScale >= 1 || transformer.maxScale <= 1 ||
            transformer.scaleSensitivity <= 0 || transformer.objectPlaneTranslationMode != ARTransformer.PlaneTranslationMode.Horizontal ||
            box == null || Mathf.Abs(box.center.y - box.size.y / 2) > .001f || prefab.transform.localScale != Vector3.one ||
            !prefab.GetComponent<SlotMachine>())
            throw new InvalidOperationException("Prefab placement validation failed.");
        var limiter = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<SingleMachinePlacement>(true)).Single();
        if (limiter.objectSpawner.objectPrefabs.Count == 0 || limiter.objectSpawner.objectPrefabs[0] != prefab ||
            !limiter.spawnTrigger.requireHorizontalUpSurface || !File.Exists(Preview))
            throw new InvalidOperationException("Scene placement validation failed.");
        Debug.Log($"[CasinoAR] Validated: pinch scale, horizontal drag and yaw rotation; {prefab.GetComponentsInChildren<MeshRenderer>().Length} renderers.");
    }

    [MenuItem("Casino AR/Build Android Test")]
    static void BuildAndroid()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new InvalidOperationException("Android must be the active build target.");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Validate(SceneManager.GetActiveScene(), prefab);
        EditorSceneManager.SaveOpenScenes();
        Directory.CreateDirectory("Builds/Android");
        const string path = "Builds/Android/SlotMachineAR.apk";
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath }, target = BuildTarget.Android,
            locationPathName = path, options = BuildOptions.None
        });
        bool success = report.summary.result == BuildResult.Succeeded;
        File.WriteAllText(Result, JsonUtility.ToJson(new Outcome
        {
            success = success, message = report.summary.result.ToString(), path = path
        }, true));
        if (!success) throw new InvalidOperationException("Android build: " + report.summary.result);
    }

    [Serializable]
    sealed class Outcome { public bool success; public string message; public string path; }
}
