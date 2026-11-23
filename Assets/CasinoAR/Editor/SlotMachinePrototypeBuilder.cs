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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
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
        foreach (var folder in new[] { "Materials", "Meshes", "Prefabs", "Art" })
            Directory.CreateDirectory(Root + "/" + folder);
        AssetDatabase.Refresh();

        var cabinet = CreateCabinet();
        GameObject prefab;
        try { prefab = PrefabUtility.SaveAsPrefabAsset(cabinet, PrefabPath); }
        finally { Object.DestroyImmediate(cabinet); }
        if (prefab == null) throw new InvalidOperationException("Could not save slot machine prefab.");
        RenderPreview(prefab);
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
        var red = Material("Cherry", "#CF354F", .15f, .5f);
        var green = Material("Leaf", "#51B986");
        var yellow = Material("Lemon", "#F4CB4D");
        var cyan = Material("Accent", "#64D6CC", .1f);
        var pieces = new List<GameObject>();

        GameObject Shape(string name, PrimitiveType type, Material mat, Vector3 p, Vector3 size, Quaternion? rotation = null)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(root.transform, false);
            obj.transform.localPosition = p;
            obj.transform.localScale = size;
            if (rotation.HasValue) obj.transform.localRotation = rotation.Value;
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            pieces.Add(obj);
            return obj;
        }
        void Box(string name, Material mat, float x, float y, float z, float w, float h, float d)
            => Shape(name, PrimitiveType.Cube, mat, new Vector3(x, y, z), new Vector3(w, h, d));
        void Ball(string name, Material mat, float x, float y, float z, float w, float h, float d)
            => Shape(name, PrimitiveType.Sphere, mat, new Vector3(x, y, z), new Vector3(w, h, d));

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
        Box("Control deck", gold, 0, .94f, .04f, .66f, .12f, .7f);
        Box("Control surface", ink, 0, 1.007f, .055f, .625f, .018f, .66f);
        Shape("Spin button", PrimitiveType.Cylinder, red, new Vector3(.185f, 1.03f, .325f), new Vector3(.105f, .02f, .105f));
        Shape("Small button", PrimitiveType.Cylinder, cyan, new Vector3(.035f, 1.028f, .325f), new Vector3(.055f, .014f, .055f));
        Box("Coin slot bezel", gold, -.17f, 1.022f, .325f, .135f, .012f, .065f);
        Box("Coin slot", ink, -.17f, 1.031f, .325f, .085f, .008f, .014f);

        foreach (float x in new[] { -.175f, 0f, .175f })
            Box("Reel", cream, x, 1.235f, .293f, .156f, .272f, .022f);
        Ball("Cherry A", red, -.197f, 1.215f, .318f, .065f, .07f, .035f);
        Ball("Cherry B", red, -.151f, 1.215f, .318f, .065f, .07f, .035f);
        Shape("Cherry stem A", PrimitiveType.Cube, green, new Vector3(-.188f, 1.269f, .32f), new Vector3(.008f, .072f, .009f), Quaternion.Euler(0, 0, -18));
        Shape("Cherry stem B", PrimitiveType.Cube, green, new Vector3(-.163f, 1.269f, .32f), new Vector3(.008f, .072f, .009f), Quaternion.Euler(0, 0, 18));
        Ball("Cherry leaf", green, -.144f, 1.304f, .32f, .047f, .018f, .012f);
        Ball("Lemon", yellow, 0, 1.232f, .322f, .082f, .121f, .035f);
        Ball("Lemon leaf", green, .024f, 1.298f, .322f, .046f, .019f, .012f);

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
        Label(root, "Seven", "7", .175f, 1.235f, .315f, .14f, .25f, 18, new Color(.68f, .1f, .22f));
        Label(root, "Reel caption", "SEVEN / LEMON / CHERRY", 0, 1.065f, .283f, .5f, .07f, 1.65f, Color.white);
        Label(root, "Cabinet mark", "CASINO AR", 0, .58f, .309f, .43f, .1f, 4.7f, new Color(.96f, .8f, .47f));

        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0, .871f, .0275f);
        collider.size = new Vector3(.66f, 1.742f, .755f);
        var grab = root.AddComponent<XRGrabInteractable>();
        grab.colliders.Add(collider);
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = false;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.trackScale = false;
        grab.addDefaultGrabTransformers = false;
        var transformer = root.AddComponent<ARTransformer>();
        transformer.objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Horizontal;
        transformer.useInteractorOrientation = false;
        transformer.minScale = 1;
        transformer.maxScale = 1;
        transformer.scaleSensitivity = 0;
        transformer.elasticity = 0;
        grab.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
        grab.startingMultipleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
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
        var table = spawner.objectPrefabs.FirstOrDefault(item => item != null && item.GetComponent<BlackjackTable>() != null);
        spawner.objectPrefabs = table == null ? new List<GameObject> { prefab } : new List<GameObject> { prefab, table };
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
        foreach (Transform sibling in button.parent)
            if (sibling.name.StartsWith("Button (", StringComparison.Ordinal))
                sibling.gameObject.SetActive(sibling == button || (table != null && sibling.name == "Button (Blackjack)"));
        button.name = "Button (Slot Machine)";
        var icon = button.GetComponentsInChildren<UnityEngine.UI.Image>(true).First(x => x.name == "ObjectIcon");
        icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Preview);
        icon.preserveAspect = true;
        EditorUtility.SetDirty(icon);
        // Keep the template's onboarding queue, but replace its now-inapplicable scaling hint.
        var goals = all.Select(x => x.GetComponent<GoalManager>()).FirstOrDefault(x => x != null);
        if (goals != null && goals.stepList.Count > 3)
        {
            var step = goals.stepList[3].stepObject;
            foreach (var text in step.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.name == "Title Text") text.text = "Pevná veľkosť";
                if (text.name == "Description Text") text.text = "Automat má reálnu veľkosť. Pokračuj klepnutím.";
            }
            foreach (var child in step.GetComponentsInChildren<Transform>(true))
                if (child != step.transform && child.name == "Scale Object") child.gameObject.SetActive(false);
        }
    }

    static void RenderPreview(GameObject prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var previous = RenderTexture.active;
        var rt = new RenderTexture(800, 1000, 24, RenderTextureFormat.ARGB32);
        Texture2D image = null;
        try
        {
            var model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            var cameraObject = new GameObject("Preview Camera", typeof(Camera), typeof(UniversalAdditionalCameraData));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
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
        if (grab == null || grab.trackScale || transformer == null || transformer.minScale != 1 ||
            transformer.maxScale != 1 || transformer.objectPlaneTranslationMode != ARTransformer.PlaneTranslationMode.Horizontal ||
            box == null || Mathf.Abs(box.center.y - box.size.y / 2) > .001f || prefab.transform.localScale != Vector3.one)
            throw new InvalidOperationException("Prefab placement validation failed.");
        var limiter = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<SingleMachinePlacement>(true)).Single();
        if (limiter.objectSpawner.objectPrefabs.Count == 0 || limiter.objectSpawner.objectPrefabs[0] != prefab ||
            !limiter.spawnTrigger.requireHorizontalUpSurface || !File.Exists(Preview))
            throw new InvalidOperationException("Scene placement validation failed.");
        Debug.Log($"[CasinoAR] Validated: fixed scale, horizontal drag and yaw rotation; {prefab.GetComponentsInChildren<MeshRenderer>().Length} renderers.");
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
