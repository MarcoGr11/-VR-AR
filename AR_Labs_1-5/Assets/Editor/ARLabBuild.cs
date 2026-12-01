using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor.Events;
using TMPro;

// Batch tools for the AR labs project: scene report and iOS build.
public static class ARLabBuild
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    [MenuItem("AR Labs/Dump Scene")]
    public static void DumpScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var sb = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects()) Dump(root.transform, 0, sb);
        sb.AppendLine("==== BUTTONS / TEXTS");
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var b in root.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            {
                var e = b.onClick; var calls = new StringBuilder();
                for (int i = 0; i < e.GetPersistentEventCount(); i++) calls.Append($"{(e.GetPersistentTarget(i) ? e.GetPersistentTarget(i).name : "null")}.{e.GetPersistentMethodName(i)} ");
                sb.AppendLine($"BTN {Path(b.transform)} active={b.gameObject.activeInHierarchy} -> {calls}");
            }
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t.gameObject.activeInHierarchy || t.name != "Title Text")
                    sb.AppendLine($"TXT {Path(t.transform)} active={t.gameObject.activeInHierarchy} font={(t.font ? t.font.name : "null")} size={t.fontSize} \"{t.text.Replace("\n", " | ")}\"");
            foreach (var r in root.GetComponentsInChildren<RectTransform>(true))
                if (r.parent != null && (r.parent.name == "UI" || r.parent.name == "SelectionPanel" || r.parent.name == "ScanPopup" || r.parent.parent?.name == "SelectionPanel"))
                    sb.AppendLine($"RECT {r.name} aMin={r.anchorMin} aMax={r.anchorMax} pos={r.anchoredPosition} size={r.sizeDelta}");
        }
        sb.AppendLine("==== PREFABS");
        foreach (var g in new[] { "6ea306744cc4b44b2890aa66efa16ad0", "4df3ce82db8e66645afd54ab1d5b0262", "f62f7dc06bd890d4aab43b8fd635fe02" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
            sb.AppendLine($"PREFAB {AssetDatabase.GUIDToAssetPath(g)} scale={go.transform.localScale} rot={go.transform.eulerAngles}");
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); sb.AppendLine($"  bounds size={bb.size}"); }
            Dump(go.transform, 1, sb);
        }
        var font = TMPro.TMP_Settings.defaultFontAsset;
        sb.AppendLine($"TMP default font={font?.name} fallbacks={string.Join(",", TMPro.TMP_Settings.fallbackFontAssets?.Select(f => f?.name) ?? new string[0])} hasCyr={font?.HasCharacter('Ж', true, true)}");
        File.WriteAllText("Logs/scene_dump.txt", sb.ToString());
    }

    static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;

    static void Dump(Transform t, int depth, StringBuilder sb)
    {
        var comps = t.GetComponents<Component>()
            .Where(c => !(c is Transform))
            .Select(c => c == null ? "MISSING" : c.GetType().Name + (c is Behaviour b && !b.enabled ? "(off)" : ""));
        sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(t.gameObject.activeSelf ? "" : " [inactive]")}: {string.Join(", ", comps)}");
        foreach (Transform c in t) Dump(c, depth + 1, sb);
    }

    [MenuItem("AR Labs/Fix Scene UI")]
    public static void FixScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var ui = GameObject.Find("UI").transform;
        var manager = Object.FindAnyObjectByType<ObjectSelectionManager>();
        var manipulator = Object.FindAnyObjectByType<ARObjectManipulator>();
        var template = ui.Find("ObjectsButton");
        var scaler = ui.GetComponent<CanvasScaler>();
        Debug.Log($"[ARLab] scaler mode={scaler.uiScaleMode} ref={scaler.referenceResolution} match={scaler.matchWidthOrHeight}");

        var planes = TopButton(ui.Find("On click") ?? ui.Find("PlanesButton"), template, "PlanesButton", -260, "Площини");
        var follow = TopButton(ui.Find("followbutton") ?? ui.Find("FollowButton"), template, "FollowButton", 0, "Слідувати за камерою");
        var followSo = new SerializedObject(follow.GetComponent<FollowModeButton>());
        followSo.FindProperty("followText").stringValue = "Слідувати за камерою";
        followSo.FindProperty("stopText").stringValue = "Зупинити слідування";
        followSo.ApplyModifiedPropertiesWithoutUndo();

        var deleteTf = ui.Find("DeleteButton");
        if (deleteTf == null)
        {
            deleteTf = Object.Instantiate(template.gameObject, ui).transform;
            var b = deleteTf.GetComponent<Button>();
            while (b.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(b.onClick, 0);
            UnityEventTools.AddVoidPersistentListener(b.onClick, manipulator.DeleteCurrent);
        }
        TopButton(deleteTf, template, "DeleteButton", 260, "Видалити");

        var label = ui.Find("SelectedLabel").GetComponent<TMP_Text>();
        var info = ui.Find("LightInfo").GetComponent<TMP_Text>();
        info.gameObject.SetActive(true);
        Place((RectTransform)info.transform, new Vector2(0.5f, 1f), new Vector2(0, -235), new Vector2(760, 80));
        info.fontSize = 22; info.alignment = TextAlignmentOptions.Center; info.raycastTarget = false;
        info.text = "";

        var hintTf = ui.Find("GestureHint");
        if (hintTf == null) hintTf = Object.Instantiate(label.gameObject, ui).transform;
        hintTf.name = "GestureHint";
        var hint = hintTf.GetComponent<TMP_Text>();
        Place((RectTransform)hintTf, new Vector2(0.5f, 0f), new Vector2(0, 330), new Vector2(900, 110));
        hint.fontSize = 22; hint.alignment = TextAlignmentOptions.Center; hint.raycastTarget = false;
        hint.text = "Тап по площині — перемістити  ·  2 тапи по зброї — колір  ·  3 тапи — анімація\nДва пальці: звести/розвести — масштаб, провести разом — поворот";
        label.raycastTarget = false;

        var so = new SerializedObject(manager);
        so.FindProperty("manipulator").objectReferenceValue = manipulator;
        so.FindProperty("gestureHint").objectReferenceValue = hint.gameObject;
        var items = so.FindProperty("items");
        float[] scales = { 3f, 0.15f, 0.15f };
        for (int i = 0; i < items.arraySize && i < scales.Length; i++)
            items.GetArrayElementAtIndex(i).FindPropertyRelative("scale").floatValue = scales[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // Portrait layout: the old 800x600 reference made the canvas ~580 units wide on iPhone and clipped the bottom buttons.
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        for (int i = 0; i < 3; i++)
            Place((RectTransform)ui.Find(new[] { "PlanesButton", "FollowButton", "DeleteButton" }[i]), new Vector2(0.5f, 1f), new Vector2(-315 + i * 315, -190), new Vector2(295, 110));
        foreach (var n in new[] { "PlanesButton", "FollowButton", "DeleteButton" }) ui.Find(n).GetComponentInChildren<TMP_Text>().fontSize = 30;
        Place((RectTransform)info.transform, new Vector2(0.5f, 1f), new Vector2(0, -310), new Vector2(940, 90)); info.fontSize = 30;
        Place((RectTransform)ui.Find("ObjectsButton"), new Vector2(0.5f, 0f), new Vector2(-240, 170), new Vector2(450, 140));
        Place((RectTransform)ui.Find("PlaceButton"), new Vector2(0.5f, 0f), new Vector2(240, 170), new Vector2(450, 140));
        foreach (var n in new[] { "ObjectsButton", "PlaceButton" }) ui.Find(n).GetComponentInChildren<TMP_Text>().fontSize = 44;
        Place((RectTransform)label.transform, new Vector2(0.5f, 0f), new Vector2(0, 300), new Vector2(940, 70)); label.fontSize = 40;
        label.alignment = TextAlignmentOptions.Center;
        Place((RectTransform)hintTf, new Vector2(0.5f, 0f), new Vector2(0, 450), new Vector2(940, 170)); hint.fontSize = 32;
        hint.text = "Тап по площині — перемістити зброю\n2 тапи по зброї — колір, 3 тапи — анімація\nДва пальці — масштаб і поворот";

        var scan = (RectTransform)ui.Find("ScanPopup");
        Place(scan, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 300));
        var scanText = (RectTransform)scan.GetComponentInChildren<TMP_Text>().transform;
        scanText.anchorMin = Vector2.zero; scanText.anchorMax = Vector2.one;
        scanText.offsetMin = new Vector2(40, 30); scanText.offsetMax = new Vector2(-40, -30);
        var scanTmp = scanText.GetComponent<TMP_Text>(); scanTmp.fontSize = 44; scanTmp.textWrappingMode = TextWrappingModes.Normal;
        scanTmp.margin = Vector4.zero; // was negative, which pushed the text past the popup edges scanTmp.alignment = TextAlignmentOptions.Center;

        var panel = ui.Find("SelectionPanel");
        var title = panel.GetComponentInChildren<TMP_Text>();
        Place((RectTransform)title.transform, new Vector2(0.5f, 0.5f), new Vector2(0, 420), new Vector2(900, 110)); title.fontSize = 64;
        title.alignment = TextAlignmentOptions.Center;
        string[] rows = { "Item1", "Item2", "Item3", "BackButton" };
        float[] ys = { 220, 60, -100, -360 };
        for (int i = 0; i < rows.Length; i++)
        {
            var row = panel.Find(rows[i]);
            Place((RectTransform)row, new Vector2(0.5f, 0.5f), new Vector2(0, ys[i]), new Vector2(640, 130));
            var t = row.GetComponentInChildren<TMP_Text>();
            t.text = t.text.Trim(); t.fontSize = 44; t.alignment = TextAlignmentOptions.Center;
        }

        // The selection panel covers everything else while it is open.
        panel.SetAsLastSibling();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[ARLab] scene fixed");
    }

    static Transform TopButton(Transform t, Transform template, string name, float x, string text)
    {
        t.name = name;
        t.gameObject.SetActive(true);
        Place((RectTransform)t, new Vector2(0.5f, 1f), new Vector2(x, -130), new Vector2(240, 90));
        var src = template.GetComponent<Image>(); var dst = t.GetComponent<Image>();
        dst.sprite = src.sprite; dst.type = src.type; dst.color = src.color;
        t.GetComponent<Button>().colors = template.GetComponent<Button>().colors;
        var srcText = template.GetComponentInChildren<TMP_Text>(); var tmp = t.GetComponentInChildren<TMP_Text>();
        tmp.font = srcText.font; tmp.color = srcText.color; tmp.fontSize = 22;
        tmp.alignment = TextAlignmentOptions.Center; tmp.text = text;
        return t;
    }

    static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition3D = new Vector3(pos.x, pos.y, 0); r.sizeDelta = size; r.localScale = Vector3.one;
    }

    [MenuItem("AR Labs/Preview UI")]
    public static void PreviewUI()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var ui = GameObject.Find("UI");
        var canvas = ui.GetComponent<Canvas>();
        var cam = new GameObject("PreviewCam").AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.35f, 0.4f, 0.45f);
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1;
        ui.transform.Find("LightInfo").GetComponent<TMP_Text>().text = "Яскравість: 0.82\nТемпература світла: 5200 K";
        ui.transform.Find("GestureHint").gameObject.SetActive(true);
        var panel = ui.transform.Find("SelectionPanel").gameObject;
        foreach (var size in new[] { new Vector2Int(1170, 2532), new Vector2Int(750, 1334) })
            foreach (bool open in new[] { false, true })
            {
                panel.SetActive(open);
                ui.transform.Find("ScanPopup").gameObject.SetActive(!open);
                var rt = new RenderTexture(size.x, size.y, 24);
                cam.targetTexture = rt; cam.aspect = (float)size.x / size.y;
                var scaler = ui.GetComponent<CanvasScaler>();
                // CanvasScaler reads Screen size in batch mode, so apply its scale by hand.
                float logW = Mathf.Log(size.x / scaler.referenceResolution.x, 2), logH = Mathf.Log(size.y / scaler.referenceResolution.y, 2);
                float scale = Mathf.Pow(2, Mathf.Lerp(logW, logH, scaler.matchWidthOrHeight));
                scaler.enabled = false; canvas.scaleFactor = scale;
                var rect = (RectTransform)ui.transform; 
                Canvas.ForceUpdateCanvases();
                rect.sizeDelta = new Vector2(size.x / scale, size.y / scale);
                Canvas.ForceUpdateCanvases();
                foreach (var t in ui.GetComponentsInChildren<TMP_Text>()) t.ForceMeshUpdate(true, true);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); tex.Apply();
                File.WriteAllBytes($"Logs/ui_{size.x}_{(open ? "menu" : "main")}.png", tex.EncodeToPNG());
                RenderTexture.active = null;
            }
        Debug.Log("[ARLab] preview done");
    }

    // Xcode project for iPhone in Builds/iOS. Open Unity-iPhone.xcodeproj, pick the phone, Run.
    [MenuItem("AR Labs/Build iOS (Xcode)")]
    public static void BuildIOS()
    {
        PlayerSettings.productName = "AR Guns Babyn";
        PlayerSettings.bundleVersion = "1.1.0";
        PlayerSettings.iOS.buildNumber = "2";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.bogdanbabun.lab3ar");
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.appleDeveloperTeamID = "52G6TLRN4K";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/iOS",
            target = BuildTarget.iOS,
            options = BuildOptions.None
        });
        Debug.Log($"[ARLab] iOS build: {report.summary.result}, errors {report.summary.totalErrors}, warnings {report.summary.totalWarnings}");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
