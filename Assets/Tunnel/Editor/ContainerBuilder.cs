using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

/// <summary>
/// Makes the TS Menu's Containers (see <see cref="TunnelContainer"/>): a box, a sphere and a splat-box prefab, each a
/// copy of the 2PLV molecule's toy without its molecule (so they are grabbed, scaled and shared the same way), and the
/// menu's Containers button and list in the tunnel segment prefab. The splat-box (see <see cref="SplatBox"/>) gets the
/// splats, their library and its menu from <see cref="SplatBuilder"/>, made first. Runs from
/// Tunnel > Containers > Build Containers.
/// </summary>
static class ContainerBuilder
{
    static string k_TemplatePath => MoleculeLibraryBuilder.TemplatePath; // 2PLV's toy, wherever its category folder is
    const string k_Folder = "Assets/Tunnel/Containers";
    const string k_EdgeMaterialPath = "Assets/Tunnel/Materials/ContainerEdge.mat";
    const string k_GlassMaterialPath = "Assets/Tunnel/Materials/ContainerMRGlass.mat";
    const string k_WallMaterialPath = "Assets/Tunnel/Materials/ContainerMRWall.mat";
    const string k_WindowMaterialPath = "Assets/Tunnel/Materials/ContainerMRWindow.mat";
    // The tunnel shell's materials, which open where a mixed reality box's window is.
    static readonly string[] k_ShellMaterialPaths = { "Assets/Tunnel/Materials/TG_Shell_Opaque.mat", "Assets/Tunnel/Materials/TG_Shell_Transparent.mat" };
    const string k_RegistryPath = "Assets/Tunnel/TunnelPrefabs.asset";
    const string k_SegmentPath = "Assets/Tunnel/TG_TunnelSegment.prefab";
    const string k_NetworkListPath = "Assets/MRTabletopAssets/Prefabs/GameModes/Sandbox/NetworkedPrefabs/_SandboxPrefabList.asset";
    const string k_MoviePanelPath = "Assets/Tunnel/Movie/Movie_Panel.prefab";

    // A new container is 30 cm across; a new splat-box 60 cm on its longest side.
    const float k_Size = 0.3f;
    const float k_SplatBoxSize = 0.6f;

    [MenuItem("Tunnel/Containers/Build Containers")]
    public static string Build() => BuilderScratchScene.Run(BuildAll);

    static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel", "Containers");
        var material = EdgeMaterial();
        var wall = WallMaterial();
        var window = WindowMaterial();
        var glass = GlassMaterial();
        foreach (var path in k_ShellMaterialPaths)
        {
            var shell = AssetDatabase.LoadAssetAtPath<Material>(path);
            shell.SetFloat("_WindowStencilComp", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            EditorUtility.SetDirty(shell);
        }
        var box = MakePrefab(TunnelContainer.Shape.Box, material, wall, window, glass);
        var sphere = MakePrefab(TunnelContainer.Shape.Sphere, material, wall, window, glass);
        var library = SplatBuilder.BuildLibrary();
        var splatMenu = SplatBuilder.BuildPanel();
        var splatBox = MakePrefab(TunnelContainer.Shape.SplatBox, material, wall, window, glass, library, splatMenu);

        var registry = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>(k_RegistryPath);
        registry.containerBox = box;
        registry.containerSphere = sphere;
        EditorUtility.SetDirty(registry);

        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(k_NetworkListPath);
        foreach (var entry in list.PrefabList.Where(p => p.Prefab == null).ToList())
            list.Remove(entry);
        foreach (var prefab in new[] { box, sphere, splatBox })
            if (!list.PrefabList.Any(p => p.Prefab == prefab))
                list.Add(new NetworkPrefab { Prefab = prefab });
        EditorUtility.SetDirty(list);

        string menu = BuildMenu(registry, splatBox);
        AssetDatabase.SaveAssets();
        string log = $"[Containers] built {AssetDatabase.GetAssetPath(box)}, {AssetDatabase.GetAssetPath(sphere)} and {AssetDatabase.GetAssetPath(splatBox)} ({splatBox.transform.localScale.x:F2} x {splatBox.transform.localScale.y:F2} x {splatBox.transform.localScale.z:F2} m, {library.count} splat(s)); {menu}";
        Debug.Log(log);
        return log;
    }

    // The box's edges: a light, slightly metallic grey, lit.
    static Material EdgeMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_EdgeMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ContainerEdge" };
            AssetDatabase.CreateAsset(material, k_EdgeMaterialPath);
        }
        material.SetColor("_BaseColor", new Color(0.78f, 0.82f, 0.88f));
        material.SetFloat("_Metallic", 0.5f);
        material.SetFloat("_Smoothness", 0.7f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material GlassMaterial()
    {
        var shader = Shader.Find("Tunnel/Container Glass");
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_GlassMaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "ContainerMRGlass" };
            AssetDatabase.CreateAsset(material, k_GlassMaterialPath);
        }
        // Clear glass with reflections only: the shader's own settings, nothing left over from older ones.
        var fresh = new Material(shader);
        material.CopyPropertiesFromMaterial(fresh);
        Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(material);
        return material;
    }

    // The mixed reality box's walls: opaque, a dark slate grey, lit.
    static Material WallMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_WallMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ContainerMRWall" };
            AssetDatabase.CreateAsset(material, k_WallMaterialPath);
        }
        material.SetColor("_BaseColor", new Color(0.2f, 0.22f, 0.27f));
        material.SetFloat("_Smoothness", 0.15f);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material WindowMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(k_WindowMaterialPath);
        if (material != null)
            return material;
        material = new Material(Shader.Find("Tunnel/Container Window")) { name = "ContainerMRWindow" };
        AssetDatabase.CreateAsset(material, k_WindowMaterialPath);
        return material;
    }

    static GameObject MakePrefab(TunnelContainer.Shape shape, Material material, Material wall, Material window, Material glass,
        SplatLibrary library = null, SplatBoxPanel splatMenu = null)
    {
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(k_TemplatePath);
        // Made in a preview scene, so the open scene is left as it was.
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var container = (GameObject)PrefabUtility.InstantiatePrefab(template, scene);
            PrefabUtility.UnpackPrefabInstance(container, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            container.name = $"Container_{shape}_Networked";

            // Only the toy's workings: no molecule, its colour feedback or its collider.
            for (int i = container.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(container.transform.GetChild(i).gameObject);
            Object.DestroyImmediate(container.GetComponent<MoleculeGravity>());
            if (container.TryGetComponent(out CapsidSites sites)) // 2PLV's binding sites (Tunnel > Movie)
                Object.DestroyImmediate(sites);
            container.transform.localScale = Vector3.one * k_Size;

            // It stays where it's left and pushes what's inside when moved, but isn't pushed itself.
            var body = container.GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = container.GetComponent<XRGrabInteractable>();
            grab.throwOnDetach = false;
            // Not frozen when it appears (a frozen kinematic box turns in the hand but doesn't move).
            if (container.TryGetComponent(out XRMultiplayer.NetworkPhysicsInteractable networkPhysics))
                networkPhysics.spawnLocked = false;
            var grabSo = new SerializedObject(grab);
            grabSo.FindProperty("m_Colliders").ClearArray(); // collected when it wakes, after it builds them
            grabSo.ApplyModifiedPropertiesWithoutUndo();

            var general = container.GetComponent<XRGeneralGrabTransformer>();
            var generalSo = new SerializedObject(general);
            generalSo.FindProperty("m_MinimumScaleRatio").floatValue = 0.15f;
            generalSo.FindProperty("m_MaximumScaleRatio").floatValue = 15f;
            generalSo.ApplyModifiedPropertiesWithoutUndo();

            var component = container.AddComponent<TunnelContainer>();
            var so = new SerializedObject(component);
            so.FindProperty("m_Shape").enumValueIndex = (int)shape;
            so.FindProperty("m_EdgeMaterial").objectReferenceValue = material;
            so.FindProperty("m_WallMaterial").objectReferenceValue = wall;
            so.FindProperty("m_WindowMaterial").objectReferenceValue = window;
            so.FindProperty("m_GlassMaterial").objectReferenceValue = glass;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (shape == TunnelContainer.Shape.Box)
                container.AddComponent<ContainerStretchTransformer>(); // the sphere and the splat-box scale evenly

            if (shape == TunnelContainer.Shape.SplatBox)
            {
                // Only a frame for a splat: no movie; sized to its first splat, which it scales evenly with.
                var splat = container.AddComponent<SplatBox>();
                splat.Configure(library, splatMenu);
                container.transform.localScale = SplatBuilder.BoxSize(library, splat.margin, k_SplatBoxSize);
            }
            else
            {
                // Its Antibody action (3D movie), the controls shown on it (made by Tunnel > Movie > Build 3D Movie),
                // and the molecules list Play again makes the starting state's molecules from.
                var movie = container.AddComponent<TunnelMovie>();
                var movieSo = new SerializedObject(movie);
                movieSo.FindProperty("m_PanelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TunnelMoviePanel>(k_MoviePanelPath);
                movieSo.FindProperty("m_Prefabs").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TunnelPrefabRegistry>(k_RegistryPath);
                movieSo.ApplyModifiedPropertiesWithoutUndo();
                // Its Atorvastatin orbitals movie's model, menu and materials (Tunnel > Movie > Build Orbitals).
                OrbitalBuilder.AddTo(container);
                // Its Poliovirus assembly movie (Tunnel > Movie > Build Pentamer Assembly).
                PentamerBuilder.AddTo(container);
                // Its HK97 assembly movie (Tunnel > Movie > Build HK97 Assembly).
                HK97Builder.AddTo(container);
                // Its Chiral separation movie (Tunnel > Movie > Build Chiral Separation).
                ChiralBuilder.AddTo(container);
                // Its Click reaction movie (Tunnel > Movie > Build Click Reaction).
                ClickBuilder.AddTo(container);
                // Its Piezo channel movie (Tunnel > Movie > Build Piezo Channel).
                PiezoBuilder.AddTo(container);
                // Its Tafamidis and transthyretin movie (Tunnel > Movie > Build Transthyretin).
                TransthyretinBuilder.AddTo(container);
                // Its Ribosome assembly movie (Tunnel > Movie > Build Ribosome Assembly).
                RibosomeBuilder.AddTo(container);
                // Its Spike: locked or sprung movie (Tunnel > Movie > Build Spike).
                SpikeBuilder.AddTo(container);
            }

            string path = $"{k_Folder}/{container.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(container, path);
            Object.DestroyImmediate(container);
            return prefab;
        }
        finally
        {
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    static string BuildMenu(TunnelPrefabRegistry registry, GameObject splatBox)
    {
        var root = PrefabUtility.LoadPrefabContents(k_SegmentPath);
        try
        {
            var control = root.transform.Find("Control Panel");
            var menuPanel = control.Find("Menu Panel");

            // The Containers button, under Molecules; the panel's buttons re-spaced to fit one more.
            var containersButton = menuPanel.Find("Containers Button");
            if (containersButton == null)
            {
                var molecules = menuPanel.Find("Molecules Button");
                containersButton = Object.Instantiate(molecules.gameObject, menuPanel, false).transform;
                containersButton.name = "Containers Button";
                containersButton.SetSiblingIndex(molecules.GetSiblingIndex() + 1);
            }
            var button = containersButton.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            var label = containersButton.Find("Button Front/Text (TMP)").GetComponent<TMPro.TMP_Text>();
            label.text = "Containers";

            // Delete, under Containers: while on, the eraser is out (see TunnelEraser, Tunnel > Eraser > Build Eraser).
            var deleteButton = menuPanel.Find("Delete Button");
            if (deleteButton == null)
            {
                deleteButton = Object.Instantiate(containersButton.gameObject, menuPanel, false).transform;
                deleteButton.name = "Delete Button";
                deleteButton.SetSiblingIndex(containersButton.GetSiblingIndex() + 1);
            }
            var delete = deleteButton.GetComponent<Button>();
            delete.onClick = new Button.ButtonClickedEvent();
            var deleteLabel = deleteButton.Find("Button Front/Text (TMP)").GetComponent<TMPro.TMP_Text>();
            deleteLabel.text = "Delete";
            deleteLabel.richText = true;

            TunnelMenuLayout.Arrange(menuPanel);

            // The Containers list: the molecule list's panel, title and status, with two shape rows and a Place button.
            var old = control.Find("Container List");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var moleculeList = control.Find("Molecule List");
            var list = Object.Instantiate(moleculeList.gameObject, control, false);
            list.name = "Container List";
            Object.DestroyImmediate(list.transform.Find("Scroll View").gameObject);
            var nozzleRow = list.transform.Find(NozzleBuilder.k_RowName); // the Molecules list's own (Build Spawn Nozzle)
            if (nozzleRow != null)
                Object.DestroyImmediate(nozzleRow.gameObject);
            // Two columns: the rows on the left, the thermometer on the right. Placed from the Molecules list's top,
            // which stays put when that list grows downward.
            var panelRect = (RectTransform)list.transform;
            panelRect.sizeDelta = new Vector2(680f, 930f);
            var moleculeRect = (RectTransform)moleculeList;
            float moleculeTop = moleculeRect.anchoredPosition.y + moleculeRect.sizeDelta.y * 0.5f;
            panelRect.anchoredPosition = new Vector2(moleculeRect.anchoredPosition.x - 70f, moleculeTop - 280f - 165f);
            const float rowsX = -80f, rowsWidth = 460f, thermometerX = 225f;

            var title = (RectTransform)list.transform.Find("Title");
            title.anchoredPosition = new Vector2(title.anchoredPosition.x - 70f, 425f);
            title.GetComponent<TMPro.TMP_Text>().text = "Containers";
            var status = (RectTransform)list.transform.Find("Status");
            status.anchoredPosition = new Vector2(0f, 350f);
            status.sizeDelta = new Vector2(620f, 100f);

            var template = list.transform.Find("Row Template");
            Button Row(string name, float y, string text, float x = rowsX, float width = rowsWidth)
            {
                var row = Object.Instantiate(template.gameObject, list.transform, false);
                row.name = name;
                row.SetActive(true);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(width, 56f);
                rect.anchoredPosition = new Vector2(x, y);
                var b = row.GetComponent<Button>();
                b.onClick = new Button.ButtonClickedEvent();
                var rowLabel = row.GetComponentInChildren<TMPro.TMP_Text>(true);
                rowLabel.text = text;
                rowLabel.richText = true;
                return b;
            }
            // Box and Splat-box side by side.
            const float halfRow = rowsWidth / 2f - 6f;
            var boxRow = Row("Box Row", 250f, "■  Box", rowsX - rowsWidth / 4f - 3f, halfRow);
            var splatBoxRow = Row("Splat-box Row", 250f, "□  Splat-box", rowsX + rowsWidth / 4f + 3f, halfRow);
            var sphereRow = Row("Sphere Row", 185f, "□  Sphere");
            var place = Row("Place Button", 120f, "Place Container");
            var placeLabel = place.GetComponentInChildren<TMPro.TMP_Text>(true);
            placeLabel.alignment = TMPro.TextAlignmentOptions.Center;
            placeLabel.fontStyle = TMPro.FontStyles.Bold;
            var mixedRealityRow = Row("Mixed Reality Row", 30f, "□  Mixed reality box");
            var unsnapRow = Row("Unsnap Row", -35f, "Unsnap from wall");
            var randomRow = Row("Random Row", -125f, "■  Random motion");
            var ballisticRow = Row("Ballistic Row", -190f, "□  Ballistic motion");
            var movieRow = Row("Movie Row", -385f, "□  3D movie controls");
            var clearRow = Row("Clear Row", -450f, "Clear contents");

            // Viscosity: the molecule list's Magnification slider, 0 to 1 in tenths.
            var viscosity = list.transform.Find("Magnification");
            // (its copy, made first, becomes the thermometer)
            var heat = Object.Instantiate(viscosity.gameObject, list.transform, false).transform;
            viscosity.name = "Viscosity";
            ((RectTransform)viscosity).anchoredPosition = new Vector2(rowsX, -290f);
            ((RectTransform)viscosity).sizeDelta = new Vector2(rowsWidth, 60f);
            var viscositySlider = viscosity.GetComponentInChildren<Slider>(true);
            viscositySlider.name = "Viscosity Slider";
            viscositySlider.onValueChanged = new Slider.SliderEvent();
            viscositySlider.minValue = 0f;
            viscositySlider.maxValue = 10f;
            viscositySlider.wholeNumbers = true;
            viscositySlider.SetValueWithoutNotify(10f);
            var viscosityText = viscosity.Find("Magnification Text").GetComponent<TMPro.TMP_Text>();
            viscosityText.name = "Viscosity Text";
            viscosityText.richText = true;
            viscosityText.text = "Viscosity: 1.0";
            var ticks = viscosity.Find("Ticks");
            while (ticks.childCount < 11)
                Object.Instantiate(ticks.GetChild(ticks.childCount - 1).gameObject, ticks, false);
            for (int i = 0; i < ticks.childCount; i++)
            {
                var tick = (RectTransform)ticks.GetChild(i);
                tick.name = $"Tick {i / 10f:0.0}";
                tick.anchorMin = tick.anchorMax = new Vector2(i / 10f, 0.5f);
                tick.GetComponent<TMPro.TMP_Text>().text = i == 0 ? "0" : i == 10 ? "1" : $".{i}";
            }

            var thermometer = BuildThermometer(heat, thermometerX, out var temperatureSlider, out var temperatureText);
            ((RectTransform)thermometer).anchoredPosition = new Vector2(0f, 70f); // its title just under the status
            Object.DestroyImmediate(template.gameObject);

            // Room for Clear contents: the panel grows 70 downward, its top and everything on it staying put.
            const float grow = 70f;
            panelRect.sizeDelta += new Vector2(0f, grow);
            panelRect.anchoredPosition -= new Vector2(0f, grow * 0.5f);
            foreach (RectTransform child in list.transform)
                if (Mathf.Approximately(child.anchorMin.y, child.anchorMax.y))
                    child.anchoredPosition += new Vector2(0f, grow * (1f - child.anchorMin.y));
            list.SetActive(false);

            // The menu that runs it, beside the molecule menu, and the TS Menu's links to both.
            var moleculeMenu = root.GetComponent<TunnelMoleculeMenu>();
            var containerMenu = root.GetComponent<TunnelContainerMenu>() ?? root.AddComponent<TunnelContainerMenu>();
            var so = new SerializedObject(containerMenu);
            so.FindProperty("m_Prefabs").objectReferenceValue = registry;
            so.FindProperty("m_Geometry").objectReferenceValue = new SerializedObject(moleculeMenu).FindProperty("m_Geometry").objectReferenceValue;
            so.FindProperty("m_ListPanel").objectReferenceValue = list;
            so.FindProperty("m_BoxRow").objectReferenceValue = boxRow;
            so.FindProperty("m_SphereRow").objectReferenceValue = sphereRow;
            so.FindProperty("m_SplatBoxRow").objectReferenceValue = splatBoxRow;
            so.FindProperty("m_SplatBoxPrefab").objectReferenceValue = splatBox;
            so.FindProperty("m_PlaceButton").objectReferenceValue = place;
            so.FindProperty("m_MixedRealityRow").objectReferenceValue = mixedRealityRow;
            so.FindProperty("m_UnsnapRow").objectReferenceValue = unsnapRow;
            so.FindProperty("m_StatusText").objectReferenceValue = status.GetComponent<TMPro.TMP_Text>();
            so.FindProperty("m_ViscositySlider").objectReferenceValue = viscositySlider;
            so.FindProperty("m_ViscosityText").objectReferenceValue = viscosityText;
            so.FindProperty("m_RandomRow").objectReferenceValue = randomRow;
            so.FindProperty("m_BallisticRow").objectReferenceValue = ballisticRow;
            so.FindProperty("m_TemperatureSlider").objectReferenceValue = temperatureSlider;
            so.FindProperty("m_TemperatureText").objectReferenceValue = temperatureText;
            so.FindProperty("m_MovieRow").objectReferenceValue = movieRow;
            so.FindProperty("m_ClearRow").objectReferenceValue = clearRow;
            so.ApplyModifiedPropertiesWithoutUndo();

            var tunnelMenu = control.GetComponent<TunnelMenu>();
            var menuSo = new SerializedObject(tunnelMenu);
            menuSo.FindProperty("m_ContainersButton").objectReferenceValue = button;
            menuSo.FindProperty("m_ContainersLabel").objectReferenceValue = label;
            menuSo.FindProperty("m_Containers").objectReferenceValue = containerMenu;
            menuSo.FindProperty("m_DeleteButton").objectReferenceValue = delete;
            menuSo.FindProperty("m_DeleteLabel").objectReferenceValue = deleteLabel;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            bool saved = PrefabUtility.SaveAsPrefabAsset(root, k_SegmentPath) != null;
            return saved ? "TS Menu: Containers button and list added" : "TS Menu: FAILED to save";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
    /// <summary>
    /// The Containers list's thermometer, made from a copy of the Magnification slider: a vertical tube that fills red
    /// from a red bulb as the temperature rises (0 to 10, continuous), with its scale beside it and the reading (the
    /// setting, kelvin and °C) under the bulb. Laid out in the panel's own coordinates, around x.
    /// </summary>
    static Transform BuildThermometer(Transform group, float x, out Slider slider, out TMPro.TMP_Text reading)
    {
        group.name = "Temperature";
        var groupRect = (RectTransform)group;
        groupRect.anchorMin = groupRect.anchorMax = groupRect.pivot = new Vector2(0.5f, 0.5f);
        groupRect.anchoredPosition = Vector2.zero;
        groupRect.sizeDelta = Vector2.zero;
        groupRect.localScale = Vector3.one;

        RectTransform Place(Transform t, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)t;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        const float tubeTop = 160f, tubeBottom = -250f, tubeWidth = 34f;
        var red = new Color(0.86f, 0.16f, 0.12f);

        var title = group.Find("Magnification Text").GetComponent<TMPro.TMP_Text>();
        title.name = "Temperature Title";
        title.text = "Temperature";
        title.alignment = TMPro.TextAlignmentOptions.Center;
        Place(title.transform, new Vector2(x + 20f, 200f), new Vector2(190f, 36f));

        slider = group.GetComponentInChildren<Slider>(true);
        slider.name = "Thermometer";
        slider.onValueChanged = new Slider.SliderEvent();
        slider.direction = Slider.Direction.BottomToTop;
        slider.minValue = 0f;
        slider.maxValue = TunnelContainer.k_MaxTemperature;
        slider.wholeNumbers = false;
        Place(slider.transform, new Vector2(x, (tubeTop + tubeBottom) / 2f), new Vector2(tubeWidth, tubeTop - tubeBottom));
        foreach (string unused in new[] { "Value Text", "Type Text" })
        {
            var t = slider.transform.Find(unused);
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
        }

        // The fill and handle run up the tube (the slider sets their position along it, not across).
        var fill = slider.fillRect;
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(1f, 0f);
        fill.sizeDelta = Vector2.zero;
        fill.GetComponent<Image>().color = red;
        var handle = slider.handleRect;
        handle.anchorMin = new Vector2(0f, 0f);
        handle.anchorMax = new Vector2(1f, 0f);
        handle.sizeDelta = new Vector2(26f, 26f);
        slider.SetValueWithoutNotify(0f);

        // The bulb: a red disc over the tube's foot, in the handle's round shape.
        var bulbObject = new GameObject("Bulb", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bulbObject.layer = group.gameObject.layer;
        bulbObject.transform.SetParent(group, false);
        var bulb = bulbObject.GetComponent<Image>();
        bulb.sprite = handle.GetComponent<Image>().sprite;
        bulb.type = Image.Type.Simple;
        bulb.color = red;
        bulb.raycastTarget = false;
        Place(bulbObject.transform, new Vector2(x, tubeBottom - 18f), new Vector2(72f, 72f));

        // The scale in °C, absolute zero to 100 °C, beside the tube (the tube is linear in kelvin).
        var ticks = group.Find("Ticks");
        Place(ticks, Vector2.zero, Vector2.zero);
        var tickTemplate = ticks.GetChild(0).gameObject;
        for (int i = ticks.childCount - 1; i >= 1; i--)
            Object.DestroyImmediate(ticks.GetChild(i).gameObject);
        var celsius = new[] { -273.15f, -200f, -150f, -100f, -50f, 0f, 50f, 100f };
        for (int i = 0; i < celsius.Length; i++)
        {
            var tick = i == 0 ? tickTemplate : Object.Instantiate(tickTemplate, ticks, false);
            tick.name = $"Tick {celsius[i]:0} C";
            var text = tick.GetComponent<TMPro.TMP_Text>();
            text.text = i == 0 ? "-273 <size=70%>0 K</size>" : i == celsius.Length - 1 ? "100 °C" : $"{celsius[i]:0}";
            float up = (celsius[i] + 273.15f) / TunnelContainer.k_MaxKelvin;
            text.richText = true;
            text.alignment = TMPro.TextAlignmentOptions.Left;
            text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            var rect = Place(tick.transform, new Vector2(x + 30f + 50f, tubeBottom + up * (tubeTop - tubeBottom)), new Vector2(100f, 30f));
            rect.pivot = new Vector2(0.5f, 0.5f);
        }

        // The reading, under the bulb.
        var readingObject = Object.Instantiate(title.gameObject, group, false);
        readingObject.name = "Temperature Reading";
        reading = readingObject.GetComponent<TMPro.TMP_Text>();
        reading.richText = true;
        reading.text = "<b>-273 °C</b>\n<size=75%>0 K</size>";
        reading.alignment = TMPro.TextAlignmentOptions.Top;
        reading.enableAutoSizing = false;
        Place(readingObject.transform, new Vector2(x + 20f, -350f), new Vector2(190f, 100f));
        return group;
    }
}
