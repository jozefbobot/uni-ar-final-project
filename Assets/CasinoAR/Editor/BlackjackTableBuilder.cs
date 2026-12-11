using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using Object = UnityEngine.Object;

internal static class BlackjackTableBuilder
{
    const string Root = "Assets/CasinoAR";
    internal const string PrefabPath = Root + "/Prefabs/BlackjackTable.prefab";
    internal const string PreviewPath = Root + "/Art/BlackjackTablePreview.png";
    internal const float FeltHeight = .950f;
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    internal static GameObject CreateTable()
    {
        foreach (string folder in new[] { "Materials", "Meshes", "Prefabs", "Art" })
            Directory.CreateDirectory(Root + "/" + folder);
        AssetDatabase.Refresh();

        var table = new GameObject("BlackjackTable");
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        var geometry = new List<(Material material, Mesh mesh, Matrix4x4 matrix)>();
        try
        {
            var walnut = GetMaterial("Walnut", "#513226", .05f, .37f);
            var leather = GetMaterial("Rail", "#172628", .05f, .43f);
            var brass = GetMaterial("Brass", "#CFAB65", .45f, .5f);
            var felt = GetMaterial("Felt", "#164D3E", 0, .15f);
            var stitching = GetMaterial("Stitch", "#A8BC91", 0, .22f);
            var pad = GetMaterial("CardLane", "#1D5847", 0, .15f);
            var outline = TableOutline();

            AddSlab(walnut, outline, .96f, .805f, .875f);
            AddSlab(brass, outline, .97f, .875f, .885f);
            AddSlab(leather, outline, 1f, .885f, .947f);
            AddSlab(brass, outline, .924f, .947f, .949f);
            AddSlab(felt, outline, .908f, .949f, FeltHeight);
            AddSlab(leather, outline, .68f, 0, .047f);
            AddSlab(brass, outline, .63f, .047f, .055f);
            AddSlab(walnut, outline, .62f, .055f, .082f);
            AddSlab(leather, outline, .63f, .771f, .806f);

            foreach (float x in new[] { -.402f, .402f })
            {
                AddBox(walnut, new Vector3(x, .425f, -.065f), new Vector3(.20f, .72f, .37f));
                AddBox(leather, new Vector3(x, .41f, .127f), new Vector3(.135f, .59f, .025f));
                AddBox(brass, new Vector3(x - .048f, .41f, .143f), new Vector3(.008f, .59f, .006f));
                AddBox(brass, new Vector3(x + .048f, .41f, .143f), new Vector3(.008f, .59f, .006f));
                AddBox(leather, new Vector3(x, .103f, -.065f), new Vector3(.226f, .043f, .39f));
                AddBox(leather, new Vector3(x, .754f, -.065f), new Vector3(.226f, .043f, .39f));
            }
            AddBox(walnut, new Vector3(0, .49f, -.15f), new Vector3(.71f, .118f, .18f));

            AddCardLane(-.24f, .81f, .19f);
            AddCardLane(.17f, .91f, .19f);
            foreach (float x in new[] { -.52f, .52f })
            {
                AddBox(leather, new Vector3(x, .954f, .30f), new Vector3(.322f, .008f, .132f));
                AddBox(brass, new Vector3(x, .959f, .30f), new Vector3(.304f, .002f, .114f));
            }
            BakeGeometry(table.transform, geometry);

            var goldInk = new Color(.99f, .84f, .55f);
            var ivoryInk = new Color(.89f, .94f, .81f);
            var facePlayer = Quaternion.LookRotation(Vector3.down, Vector3.back);
            AddLabel(table.transform, "Dealer legend", "DEALER", new Vector3(0, .953f, -.388f),
                facePlayer, .17f, .023f, ivoryInk);
            AddLabel(table.transform, "Table title", "BLACKJACK", new Vector3(0, .953f, -.061f),
                facePlayer, .42f, .047f, goldInk);
            AddLabel(table.transform, "Player legend", "HRÁČ", new Vector3(0, .953f, .333f),
                facePlayer, .14f, .024f, ivoryInk);
            AddLabel(table.transform, "Front wordmark", "BLACKJACK", new Vector3(0, .84f, .487f),
                Quaternion.Euler(0, 180, 0), .37f, .029f, goldInk);

            // Direct-child, unrotated anchors. +Z is the player's side.
            AddMount(table.transform, "DealerCards", new Vector3(0, .962f, -.24f));
            AddMount(table.transform, "PlayerCards", new Vector3(0, .962f, .17f));
            AddMount(table.transform, "PlayButton", new Vector3(.52f, .970f, .30f));
            AddMount(table.transform, "BetButton", new Vector3(-.52f, .970f, .30f));
            ConfigureManipulation(table, new Vector3(1.8f, FeltHeight, 1f));

            var prefab = PrefabUtility.SaveAsPrefabAsset(table, PrefabPath);
            if (prefab == null)
                throw new InvalidOperationException("Could not save the blackjack table prefab.");
            AssetDatabase.SaveAssets();
            return prefab;

            void AddSlab(Material material, IReadOnlyList<Vector2> plan, float size, float bottom, float top)
            {
                var mesh = Extrude(plan, size, bottom, top);
                geometry.Add((material, mesh, Matrix4x4.identity));
            }

            void AddBox(Material material, Vector3 position, Vector3 size)
            {
                geometry.Add((material, cubeMesh, Matrix4x4.TRS(position, Quaternion.identity, size)));
            }

            void AddCardLane(float z, float width, float depth)
            {
                AddBox(pad, new Vector3(0, .951f, z), new Vector3(width, .002f, depth));
                foreach (float side in new[] { -1f, 1f })
                {
                    AddBox(stitching, new Vector3(0, .952f, z + side * depth / 2),
                        new Vector3(width, .002f, .002f));
                    AddBox(stitching, new Vector3(side * width / 2, .952f, z),
                        new Vector3(.002f, .002f, depth));
                }
            }
        }
        finally
        {
            foreach (var item in geometry)
                if (item.mesh != cubeMesh)
                    Object.DestroyImmediate(item.mesh);
            Object.DestroyImmediate(table);
        }
    }

    static List<Vector2> TableOutline()
    {
        // Flat dealer edge with rounded corners and a broad arc along the player's side.
        var points = new List<Vector2>();
        const int segments = 32;
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.PI * i / segments;
            float cos = Mathf.Cos(angle);
            points.Add(new Vector2(
                .9f * Mathf.Sign(cos) * Mathf.Sqrt(Mathf.Abs(cos)),
                -.31f + .81f * Mathf.Sqrt(Mathf.Max(0, Mathf.Sin(angle)))));
        }
        AddCorner(new Vector2(-.81f, -.41f), 180);
        AddCorner(new Vector2(.81f, -.41f), 270);
        return points;

        void AddCorner(Vector2 center, float startDegrees)
        {
            for (int i = 0; i <= 6; i++)
            {
                float angle = (startDegrees + i * 15) * Mathf.Deg2Rad;
                points.Add(center + .09f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
            }
        }
    }

    static Mesh Extrude(IReadOnlyList<Vector2> plan, float scale, float bottom, float top)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        vertices.Add(new Vector3(0, top, 0));
        foreach (var p in plan) vertices.Add(new Vector3(p.x * scale, top, p.y * scale));
        for (int i = 0; i < plan.Count; i++)
        {
            int next = (i + 1) % plan.Count;
            triangles.AddRange(new[] { 0, next + 1, i + 1 });
            var a = plan[i] * scale;
            var b = plan[next] * scale;
            int edge = vertices.Count;
            vertices.AddRange(new[]
            {
                new Vector3(a.x, bottom, a.y), new Vector3(b.x, bottom, b.y),
                new Vector3(b.x, top, b.y), new Vector3(a.x, top, a.y)
            });
            triangles.AddRange(new[] { edge, edge + 3, edge + 2, edge, edge + 2, edge + 1 });
        }
        int lowerCap = vertices.Count;
        vertices.Add(new Vector3(0, bottom, 0));
        foreach (var p in plan) vertices.Add(new Vector3(p.x * scale, bottom, p.y * scale));
        for (int i = 0; i < plan.Count; i++)
            triangles.AddRange(new[] { lowerCap, lowerCap + i + 1, lowerCap + (i + 1) % plan.Count + 1 });

        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, vertices.Select(v => new Vector2(v.x, v.z)).ToList());
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    static Material GetMaterial(string name, string hex, float metallic, float smoothness)
    {
        string assetName = "Blackjack" + name;
        string path = Root + "/Materials/" + assetName + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                throw new InvalidOperationException("URP Lit shader is unavailable.");
            material = new Material(shader) { name = assetName };
            AssetDatabase.CreateAsset(material, path);
        }
        ColorUtility.TryParseHtmlString(hex, out var color);
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void BakeGeometry(Transform parent, List<(Material material, Mesh mesh, Matrix4x4 matrix)> geometry)
    {
        foreach (var group in geometry.GroupBy(item => item.material))
        {
            var mesh = new Mesh { name = group.Key.name };
            mesh.CombineMeshes(group.Select(item => new CombineInstance
            {
                mesh = item.mesh,
                transform = item.matrix
            }).ToArray(), true, true);
            var path = Root + "/Meshes/" + mesh.name + ".asset";
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (savedMesh == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                savedMesh = mesh;
            }
            else
            {
                EditorUtility.CopySerialized(mesh, savedMesh);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(savedMesh);
            }
            var part = new GameObject(group.Key.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = savedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = group.Key;
        }
    }

    static void AddMount(Transform parent, string name, Vector3 position)
    {
        var mount = new GameObject(name).transform;
        mount.SetParent(parent, false);
        mount.localPosition = position;
    }

    static void AddLabel(Transform parent, string name, string text, Vector3 position,
        Quaternion rotation, float width, float height, Color color)
    {
        var label = new GameObject(name).AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.SetLocalPositionAndRotation(position, rotation);
        label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (label.font == null)
            throw new InvalidOperationException("The project TMP font is missing.");
        label.text = text;
        label.fontSize = 10;
        label.fontStyle = FontStyles.Bold;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(20, 5);
        label.ForceMeshUpdate(true, true);
        Bounds bounds = label.textBounds;
        float size = Mathf.Min(width / Mathf.Max(bounds.size.x, .001f), height / Mathf.Max(bounds.size.y, .001f));
        label.transform.localScale = Vector3.one * size;
        label.transform.localPosition -= rotation * (bounds.center * size);
    }

    internal static void ConfigureManipulation(GameObject table, Vector3 size)
    {
        var body = table.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        var bounds = table.AddComponent<BoxCollider>();
        bounds.center = new Vector3(0, size.y / 2, 0);
        bounds.size = size;
        var grab = table.AddComponent<XRGrabInteractable>();
        grab.colliders.Add(bounds);
        grab.useDynamicAttach = true;
        grab.matchAttachPosition = true;
        grab.matchAttachRotation = false;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.addDefaultGrabTransformers = false;

        var transformer = table.AddComponent<ARTransformer>();
        transformer.objectPlaneTranslationMode = ARTransformer.PlaneTranslationMode.Horizontal;
        transformer.useInteractorOrientation = false;
        ConfigureScaling(grab, transformer);
        grab.startingSingleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
        grab.startingMultipleGrabTransformers = new List<XRBaseGrabTransformer> { transformer };
    }

    internal static void ConfigureScaling(XRGrabInteractable grab, ARTransformer transformer)
    {
        grab.trackScale = true;
        transformer.minScale = .5f;
        transformer.maxScale = 1.5f;
        transformer.scaleSensitivity = .75f;
        transformer.elasticity = 0f;
    }

    internal static Sprite RenderPreview(GameObject prefab, string path = PreviewPath, float size = 1.06f,
        Action<GameObject> initialize = null, Action<GameObject> release = null,
        Vector3? cameraPosition = null, Vector3? lookAt = null)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var previous = RenderTexture.active;
        var target = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32);
        Texture2D image = null;
        GameObject model = null;
        Camera camera = null;
        try
        {
            model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            initialize?.Invoke(model);
            if (initialize != null)
                SetPreviewMaterialColors(model);
            foreach (var part in model.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = 31;

            var cameraObject = new GameObject("Casino Table Preview", typeof(Camera),
                typeof(UniversalAdditionalCameraData));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            camera = cameraObject.GetComponent<Camera>();
            camera.cameraType = CameraType.Game;
            camera.scene = scene;
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            camera.transform.position = cameraPosition ?? new Vector3(1.52f, 1.93f, 2.65f);
            camera.transform.LookAt(lookAt ?? new Vector3(0, .48f, 0));
            camera.orthographic = true;
            camera.orthographicSize = size;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .068f, .10f);
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 20;
            camera.targetTexture = target;
            AddLight(scene, new Vector3(42, -143, 0), 2.3f, new Color(1, .91f, .77f));
            AddLight(scene, new Vector3(32, 32, 0), 1.45f, new Color(.7f, .82f, 1));
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest
            {
                destination = target
            });
            RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null)
                Object.DestroyImmediate(image);
            if (camera)
                camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(target);
            if (model)
                release?.Invoke(model);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static void SetPreviewMaterialColors(GameObject model)
    {
        // Set Lit colors explicitly for newly generated materials before the first editor render.
        var properties = new MaterialPropertyBlock();
        int baseColor = Shader.PropertyToID("_BaseColor");
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
        {
            var material = renderer.sharedMaterial;
            if (!material || !material.HasProperty(baseColor) || renderer.HasPropertyBlock())
                continue;
            properties.SetColor(baseColor, material.GetColor(baseColor));
            renderer.SetPropertyBlock(properties);
        }
    }

    static void AddLight(Scene scene, Vector3 rotation, float intensity, Color color)
    {
        var light = new GameObject("Preview Light").AddComponent<Light>();
        SceneManager.MoveGameObjectToScene(light.gameObject, scene);
        light.transform.rotation = Quaternion.Euler(rotation);
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.color = color;
        light.cullingMask = 1 << 31;
    }
}
