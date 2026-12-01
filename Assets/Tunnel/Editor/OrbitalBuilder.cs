using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the Atorvastatin orbitals movie's parts (see <see cref="TunnelOrbitals"/>): its materials (the ball-and-stick
/// model, and the orbital's blue positive and red negative surfaces), its orbital menu (<see cref="TunnelOrbitalPanel"/>,
/// from the TS Menu's rows and the Containers list's slider, with the movie menu's bar along its top to carry it by),
/// and puts the orbitals on the Box and
/// Sphere containers (Build Containers does the same when it makes them, see <see cref="AddTo"/>).
/// The molecule and its orbitals are Assets/Tunnel/Movie/Orbitals/Atorvastatin.bytes, made from Mol*'s alpha-orbitals
/// demo by make_orbital_data.py in that folder's Source~.
/// Runs from Tunnel > Movie > Build Orbitals.
/// </summary>
static class OrbitalBuilder
{
    const string k_Folder = "Assets/Tunnel/Movie/Orbitals";
    const string k_DataPath = k_Folder + "/Atorvastatin.bytes";
    const string k_PanelPath = k_Folder + "/Orbital_Panel.prefab";
    const string k_ModelMaterialPath = k_Folder + "/Orbital Model.mat";
    const string k_PositivePath = k_Folder + "/Orbital Positive.mat";
    const string k_NegativePath = k_Folder + "/Orbital Negative.mat";
    const string k_SegmentPath = "Assets/Tunnel/TG_TunnelSegment.prefab";
    const string k_ContainerFolder = "Assets/Tunnel/Containers";

    const float k_CanvasScale = 0.0004f;                   // meters per canvas unit, as the movie menu
    static readonly Vector2 k_CanvasSize = new(620f, 700f); // 25 x 28 cm

    [MenuItem("Tunnel/Movie/Build Orbitals")]
    public static string Build() => BuilderScratchScene.Run(() =>
    {
        AssetDatabase.ImportAsset(k_DataPath);
        var report = BuildMaterials();
        report += "; " + BuildPanel();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { k_ContainerFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AddTo(root))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report += $"; orbitals on {root.name}";
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Orbital] Build Orbitals: {report}");
        return report;
    });

    /// <summary>
    /// Puts the orbitals on a container that has a 3D movie (not a splat-box), set up with the data, the menu and the
    /// materials. True if it has them now.
    /// </summary>
    public static bool AddTo(GameObject container)
    {
        if (container.GetComponent<TunnelMovie>() == null)
            return false;
        var orbitals = container.GetComponent<TunnelOrbitals>();
        if (orbitals == null)
            orbitals = container.AddComponent<TunnelOrbitals>();
        orbitals.Configure(new[] { AssetDatabase.LoadAssetAtPath<TextAsset>(k_DataPath) },
            AssetDatabase.LoadAssetAtPath<TunnelOrbitalPanel>(k_PanelPath),
            AssetDatabase.LoadAssetAtPath<Material>(k_ModelMaterialPath),
            AssetDatabase.LoadAssetAtPath<Material>(k_PositivePath),
            AssetDatabase.LoadAssetAtPath<Material>(k_NegativePath));
        EditorUtility.SetDirty(orbitals);
        return true;
    }

    static string BuildMaterials()
    {
        Material Make(string path, string shader, System.Action<Material> set)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shader);
            set(material);
            EditorUtility.SetDirty(material);
            return material;
        }
        Make(k_ModelMaterialPath, "Tunnel/Orbital Model", m => m.SetColor("_Color", Color.white));
        // Mol*'s colours: blue where the orbital is positive, red where it is negative (a little lighter, to read on the headset).
        Make(k_PositivePath, "Tunnel/Orbital Surface", m => m.SetColor("_Color", new Color(0.12f, 0.35f, 1f)));
        Make(k_NegativePath, "Tunnel/Orbital Surface", m => m.SetColor("_Color", new Color(1f, 0.15f, 0.12f)));
        return "materials";
    }

    static string BuildPanel()
    {
        var segment = PrefabUtility.LoadPrefabContents(k_SegmentPath);
        try
        {
            var control = segment.transform.Find("Control Panel");
            var panel = new GameObject("Orbital Panel");

            var canvasObject = new GameObject("Orbital Canvas", typeof(RectTransform));
            canvasObject.layer = control.gameObject.layer;
            var canvas = (RectTransform)canvasObject.transform;
            canvas.SetParent(panel.transform, false);
            foreach (var type in new[] { typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster) })
            {
                var source = control.GetComponent(type);
                if (source != null && UnityEditorInternal.ComponentUtility.CopyComponent(source))
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(canvasObject);
            }
            canvas.sizeDelta = k_CanvasSize;
            canvas.localScale = Vector3.one * k_CanvasScale;
            canvas.localPosition = Vector3.zero;
            canvas.localRotation = Quaternion.identity;

            var menuPanel = control.Find("Menu Panel").GetComponent<Image>();
            var background = UiObject("Background", canvas, Vector2.zero, k_CanvasSize).gameObject.AddComponent<Image>();
            background.sprite = menuPanel.sprite;
            background.type = menuPanel.type;
            background.color = menuPanel.color;

            var titleTemplate = control.Find("Container List/Title").gameObject;
            var title = Text(titleTemplate, canvas, "Title", "Atorvastatin orbitals", new Vector2(0f, 300f), new Vector2(560f, 64f));
            title.alignment = TextAlignmentOptions.Left;

            var data = OrbitalData.Load(AssetDatabase.LoadAssetAtPath<TextAsset>(k_DataPath));
            int last = data.orbitals.Length - 1;

            // The orbital, by its number: 0 to the last, with a tick at the HOMO.
            var orbitalTicks = new System.Collections.Generic.List<(float value, string label)>();
            for (int value = 0; value < last; value += 50)
                if (Mathf.Abs(value - data.homo) > 25)
                    orbitalTicks.Add((value, value.ToString()));
            orbitalTicks.Add((last, last.ToString()));
            orbitalTicks.Add((data.homo, "<color=#9CF>HOMO</color>"));
            var orbital = SliderGroup(control, canvas, "Orbital", new Vector2(0f, 180f), 0f, last, data.homo, orbitalTicks, out var orbitalText);

            var rowTemplate = control.Find("Container List/Box Row").gameObject;
            Button Row(string name, Vector2 position, float width, string text)
            {
                var row = Object.Instantiate(rowTemplate, canvas, false);
                row.name = name;
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = position;
                rect.sizeDelta = new Vector2(width, 56f);
                var button = row.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                var label = row.GetComponentInChildren<TMP_Text>(true);
                label.text = text;
                label.richText = true;
                label.alignment = TextAlignmentOptions.Center;
                label.fontStyle = FontStyles.Bold;
                return button;
            }
            // One at a time, and straight to the frontier orbitals.
            // ◄ HOMO LUMO ►, across the menu.
            var previous = Row("Previous Orbital", new Vector2(-235f, 75f), 90f, "◄");
            var homo = Row("HOMO", new Vector2(-85f, 75f), 190f, "HOMO");
            var lumo = Row("LUMO", new Vector2(115f, 75f), 190f, "LUMO");
            var next = Row("Next Orbital", new Vector2(250f, 75f), 80f, "►");

            // The isosurface level, in tenths: ×0.5 to ×3 of Mol*'s.
            var levelTicks = new System.Collections.Generic.List<(float value, string label)>();
            for (int tenths = 5; tenths <= 30; tenths += 5)
                levelTicks.Add((tenths, $"×{tenths / 10f:0.#}"));
            var level = SliderGroup(control, canvas, "Isosurface Level", new Vector2(0f, -60f), TunnelOrbitals.k_MinLevel * 10f, TunnelOrbitals.k_MaxLevel * 10f,
                TunnelOrbitals.k_DefaultLevel * 10f, levelTicks, out var levelText);

            var status = Text(titleTemplate, canvas, "Status", "", new Vector2(0f, -250f), new Vector2(560f, 150f));
            status.fontSize = 22f;
            status.fontStyle = FontStyles.Normal;
            status.alignment = TextAlignmentOptions.TopLeft;
            status.textWrappingMode = TextWrappingModes.Normal;

            // The movie menu's bar along its top, which hands take it by (one hand moves it, kept upright).
            var grab = MovieBuilder.BuildBar(panel, title.font, k_CanvasSize.y);

            var component = panel.AddComponent<TunnelOrbitalPanel>();
            component.Configure(title, orbital, orbitalText, previous, next, homo, lumo, level, levelText, status, k_CanvasSize.x * k_CanvasScale,
                k_CanvasSize.y * k_CanvasScale, grab, MovieBuilder.k_BarSpace);
            PrefabUtility.SaveAsPrefabAsset(panel, k_PanelPath);
            Object.DestroyImmediate(panel);
            return $"panel {k_PanelPath}";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(segment);
        }
    }

    // A copy of the Containers list's viscosity slider: its label above, whole numbers, and ticks with these labels.
    static Slider SliderGroup(Transform control, RectTransform canvas, string name, Vector2 position, float min, float max, float value,
        System.Collections.Generic.List<(float value, string label)> ticksAt, out TMP_Text text)
    {
        var group = Object.Instantiate(control.Find("Container List/Viscosity").gameObject, canvas, false);
        group.name = name;
        var rect = (RectTransform)group.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(540f, 60f);
        var slider = group.GetComponentInChildren<Slider>(true);
        slider.name = $"{name} Slider";
        slider.onValueChanged = new Slider.SliderEvent();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = true;
        slider.SetValueWithoutNotify(value);
        foreach (var labelName in new[] { "Value Text", "Type Text" })
        {
            var label = slider.transform.Find(labelName);
            if (label != null)
                label.GetComponent<TMP_Text>().text = "";
        }
        text = group.transform.Find("Viscosity Text").GetComponent<TMP_Text>();
        text.name = $"{name} Text";
        text.text = name;
        text.richText = true;
        var ticks = group.transform.Find("Ticks");
        while (ticks.childCount > ticksAt.Count)
            Object.DestroyImmediate(ticks.GetChild(ticks.childCount - 1).gameObject);
        while (ticks.childCount < ticksAt.Count)
            Object.Instantiate(ticks.GetChild(0).gameObject, ticks, false);
        for (int i = 0; i < ticksAt.Count; i++)
        {
            var tick = (RectTransform)ticks.GetChild(i);
            float at = (ticksAt[i].value - min) / (max - min);
            tick.name = $"Tick {ticksAt[i].value}";
            tick.anchorMin = tick.anchorMax = new Vector2(at, 0.5f);
            var label = tick.GetComponent<TMP_Text>();
            label.richText = true;
            label.text = ticksAt[i].label;
            if (ticksAt[i].label.Contains("HOMO"))
                tick.sizeDelta = new Vector2(80f, tick.sizeDelta.y);
        }
        return slider;
    }

    static RectTransform UiObject(string name, RectTransform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static TMP_Text Text(GameObject template, RectTransform parent, string name, string text, Vector2 position, Vector2 size)
    {
        var go = Object.Instantiate(template, parent, false);
        go.name = name;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = go.GetComponent<TMP_Text>();
        label.text = text;
        label.richText = true;
        label.enableAutoSizing = false;
        return label;
    }
}
