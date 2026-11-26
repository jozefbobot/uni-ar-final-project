using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasinoAR;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Templates.AR;

internal static class BlackjackSceneBuilder
{
    internal const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string TablePath = "Assets/CasinoAR/Prefabs/BlackjackTable.prefab";
    const string SlotPath = "Assets/CasinoAR/Prefabs/SlotMachine.prefab";
    const string BuildPath = "Builds/Android/CasinoBlackjack.apk";

    [MenuItem("Casino AR/Prepare Blackjack Table")]
    internal static void Prepare()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open SampleScene before preparing the blackjack table.");

        Directory.CreateDirectory("Builds/Backups");
        const string backup = "Builds/Backups/SampleScene.before-blackjack.unity";
        if (!File.Exists(backup))
            File.Copy(ScenePath, backup);

        var font = GetFont();
        var table = BlackjackTableBuilder.CreateTable();
        using (var edit = new PrefabUtility.EditPrefabContentsScope(TablePath))
        {
            var root = edit.prefabContentsRoot;
            var play = TableControl(root.transform.Find("PlayButton"), font, "HRAŤ", true);
            var bet = TableControl(root.transform.Find("BetButton"), font, "STÁVKA  10", false);
            var component = root.GetComponent<BlackjackTable>();
            if (component == null)
                component = root.AddComponent<BlackjackTable>();
            foreach (var title in root.GetComponentsInChildren<TextMeshPro>(true))
                title.font = font;
            component.Configure(font, GetCardMaterial(), root.transform.Find("DealerCards"),
                root.transform.Find("PlayerCards"), play.canvas, play.button, play.label,
                bet.canvas, bet.button, bet.label);
        }

        table = AssetDatabase.LoadAssetAtPath<GameObject>(TablePath);
        if (BlackjackTableBuilder.RenderPreview(table) == null)
            throw new InvalidOperationException("Could not render the blackjack menu icon.");
        ConfigureSpawnMenu(scene, table, AssetDatabase.LoadAssetAtPath<GameObject>(RouletteSceneBuilder.PrefabPath), font);

        var goals = FindInScene<GoalManager>(scene);
        foreach (var label in goals.stepList[3].stepObject.GetComponentsInChildren<TMP_Text>(true))
            if (label.name == "Description Text")
                label.text = "Objekty majú reálnu veľkosť. Pokračuj klepnutím.";

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save SampleScene.");
        AssetDatabase.SaveAssets();
        Validate(scene, table);
        Debug.Log("[CasinoAR] Blackjack table and AR placement menu saved.");
    }

    [MenuItem("Casino AR/Build Android Blackjack")]
    internal static void BuildAndroid()
    {
        Validate(SceneManager.GetActiveScene(), AssetDatabase.LoadAssetAtPath<GameObject>(TablePath));
        Directory.CreateDirectory("Builds/Android");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            target = BuildTarget.Android,
            locationPathName = BuildPath,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Blackjack build failed: " + report.summary.result);
        Debug.Log("[CasinoAR] Blackjack APK built at " + BuildPath);
    }

    static T FindInScene<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

    static void Validate(Scene scene, GameObject table)
    {
        var spawner = FindInScene<ObjectSpawner>(scene);
        if (table == null || table.GetComponent<BlackjackTable>() == null ||
            spawner.objectPrefabs.Count < 2 || spawner.objectPrefabs[1] != table ||
            spawner.GetComponent<SingleMachinePlacement>() == null)
            throw new InvalidOperationException("Blackjack table or AR menu is not wired.");
        if (table.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length != 2)
            throw new InvalidOperationException("Expected two world-space blackjack controls.");
    }

    internal static TMP_FontAsset GetFont()
    {
        const string path = "Assets/CasinoAR/Art/BlackjackFont.asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font != null)
            return font;
        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf");
        font = TMP_FontAsset.CreateFontAsset(source, 52, 6, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, false);
        if (font == null)
            throw new InvalidOperationException("Could not create the blackjack font.");
        font.name = "BlackjackFont";
        var glyphs = string.Concat(Enumerable.Range(32, 95).Select(code => (char)code))
            + "áäčďéíĺľňóôŕšťúýžÁÄČĎÉÍĹĽŇÓÔŔŠŤÚÝŽ♠♥♦♣×−–—";
        font.TryAddCharacters(glyphs, out string missing);
        if (!string.IsNullOrEmpty(missing))
            Debug.LogWarning("[CasinoAR] Glyphs unavailable in Liberation Sans: " + missing);
        AssetDatabase.CreateAsset(font, path);
        AssetDatabase.AddObjectToAsset(font.material, font);
        foreach (var atlas in font.atlasTextures)
            AssetDatabase.AddObjectToAsset(atlas, font);
        AssetDatabase.SaveAssets();
        return font;
    }

    static Material GetCardMaterial()
    {
        const string path = "Assets/CasinoAR/Materials/BlackjackCard.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "BlackjackCard" };
        material.SetFloat("_Smoothness", .23f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static (Canvas canvas, UnityEngine.UI.Button button, TextMeshProUGUI label) TableControl(
        Transform mount, TMP_FontAsset font, string text, bool primary)
    {
        if (mount == null)
            throw new InvalidOperationException("The blackjack prefab has a missing button mount.");
        var existing = mount.Find("TableControl");
        if (existing != null)
            UnityEngine.Object.DestroyImmediate(existing.gameObject);
        var panel = new GameObject("TableControl", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.GraphicRaycaster));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(mount, false);
        rect.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
        rect.localScale = Vector3.one * .001f;
        rect.sizeDelta = new Vector2(300, 112);
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 2;

        var border = new GameObject("BrassBorder", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        Stretch((RectTransform)border.transform, rect);
        border.GetComponent<UnityEngine.UI.Image>().color = new Color32(223, 188, 119, 255);
        border.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        var face = new GameObject("TouchTarget", typeof(RectTransform), typeof(UnityEngine.UI.Image),
            typeof(UnityEngine.UI.Button));
        var button = face.GetComponent<UnityEngine.UI.Button>();
        var image = face.GetComponent<UnityEngine.UI.Image>();
        var faceRect = (RectTransform)face.transform;
        Stretch(faceRect, rect);
        faceRect.offsetMin = new Vector2(6, 6);
        faceRect.offsetMax = new Vector2(-6, -6);
        image.color = primary ? new Color32(215, 178, 98, 255) : new Color32(14, 48, 37, 255);
        button.targetGraphic = image;
        button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        var label = AddLabel(faceRect, font, text, 34,
            primary ? new Color32(25, 35, 31, 255) : new Color32(255, 239, 209, 255));
        return (canvas, button, label);
    }

    internal static void ConfigureSpawnMenu(Scene scene, GameObject table, GameObject roulette, TMP_FontAsset font)
    {
        var slot = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPath);
        if (!slot || !table)
            throw new InvalidOperationException("The slot machine or blackjack table prefab is missing.");

        var spawner = FindInScene<ObjectSpawner>(scene);
        var menu = FindInScene<ARTemplateMenuManager>(scene);
        var buttons = menu.objectMenu.GetComponentsInChildren<Button>(true);
        var slotButton = buttons.Single(button => button.name == "Button (Slot Machine)");
        var blackjackButton = buttons.Single(button => button.name is "Button (Triangle)" or "Button (Blackjack)");
        blackjackButton.name = "Button (Blackjack)";
        var choices = new List<(GameObject Prefab, Button Button, string Caption, string PreviewPath)>
        {
            (slot, slotButton, "Automat", "Assets/CasinoAR/Art/SlotMachinePreview.png"),
            (table, blackjackButton, "Blackjack", BlackjackTableBuilder.PreviewPath)
        };
        AddChoice(roulette, "Button (Roulette)", "Ruleta", RouletteSceneBuilder.PreviewPath);
        var greyhounds = AssetDatabase.LoadAssetAtPath<GameObject>(GreyhoundSceneBuilder.PrefabPath);
        AddChoice(greyhounds, "Button (Greyhounds)", "Chrty", GreyhoundSceneBuilder.PreviewPath);
        var drainGate = AssetDatabase.LoadAssetAtPath<GameObject>(DrainGateSceneBuilder.PrefabPath);
        AddChoice(drainGate, "Button (Drain Gate)", "Žumpizmus", DrainGateSceneBuilder.PreviewPath);
        var dartboard = AssetDatabase.LoadAssetAtPath<GameObject>(DartboardSceneBuilder.PrefabPath);
        AddChoice(dartboard, "Button (Darts)", "Šípky", DartboardSceneBuilder.PreviewPath);
        if (dartboard)
            DartboardSceneBuilder.ConfigurePlacement(spawner, menu.planeManager);

        spawner.objectPrefabs = choices.Select(choice => choice.Prefab).ToList();
        spawner.spawnOptionIndex = 0;
        var selectionBoxes = choices.Select(choice => choice.Button.transform.Find("SelectionBox")).ToArray();
        for (int i = 0; i < choices.Count; i++)
        {
            var choice = choices[i];
            choice.Button.gameObject.SetActive(true);
            choice.Button.transform.SetSiblingIndex(i);
            var icon = choice.Button.GetComponentsInChildren<Image>(true).Single(image => image.name == "ObjectIcon");
            icon.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(choice.PreviewPath);
            icon.preserveAspect = true;
            ConfigureMenuButton(choice.Button, menu, i, font, choice.Caption, selectionBoxes);
        }

        EditorUtility.SetDirty(spawner);

        void AddChoice(GameObject prefab, string name, string caption, string path)
        {
            var button = buttons.SingleOrDefault(candidate => candidate.name == name);
            if (!prefab)
            {
                if (button)
                    button.gameObject.SetActive(false);
                return;
            }

            if (!button)
            {
                button = UnityEngine.Object.Instantiate(slotButton, slotButton.transform.parent, false);
                button.name = name;
            }
            choices.Add((prefab, button, caption, path));
        }
    }

    static void ConfigureMenuButton(Button button, ARTemplateMenuManager menu, int index, TMP_FontAsset font,
        string caption, IReadOnlyList<Transform> selectionBoxes)
    {
        button.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddIntPersistentListener(button.onClick, menu.SetObjectToSpawn, index);
        for (int i = 0; i < selectionBoxes.Count; i++)
        {
            var selectionBox = selectionBoxes[i];
            if (selectionBox)
                UnityEventTools.AddBoolPersistentListener(button.onClick, selectionBox.gameObject.SetActive, index == i);
        }
        if (selectionBoxes[index])
            selectionBoxes[index].gameObject.SetActive(index == 0);
        var label = button.transform.Find("Caption")?.GetComponent<TextMeshProUGUI>();
        if (!label)
        {
            label = AddLabel((RectTransform)button.transform, font, caption, 22, Color.white);
            label.name = "Caption";
        }
        label.font = font;
        label.text = caption;
        label.rectTransform.anchorMin = new Vector2(0, 0);
        label.rectTransform.anchorMax = new Vector2(1, 0);
        label.rectTransform.offsetMin = new Vector2(0, 3);
        label.rectTransform.offsetMax = new Vector2(0, 33);
        EditorUtility.SetDirty(button);
    }

    static TextMeshProUGUI AddLabel(RectTransform parent, TMP_FontAsset font, string value, float size, Color color)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        Stretch(label.rectTransform, parent);
        label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    static void Stretch(RectTransform child, RectTransform parent)
    {
        child.SetParent(parent, false);
        child.anchorMin = Vector2.zero;
        child.anchorMax = Vector2.one;
        child.offsetMin = Vector2.zero;
        child.offsetMax = Vector2.zero;
    }
}
