using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes what the closed capsids' snakes are drawn with (see <see cref="SnakeSkins"/>): one texture array, a slice for each
/// of 24 loops by length (longest first), in that loop's colour (see <see cref="PolioCapsid.LoopColour"/>) with one of 16
/// kinds of markings, holding a piece of the snake's body that repeats along it (across: along the body; up: once round
/// the tube from the middle of the back), then 24 more slices with their heads (across: from the neck to the snout); the
/// two materials; and the set in Resources that the Tunnel finds them by. The markings are the standalone Capsid Assembly
/// game's. Runs from Tunnel > Movie > Build Snake Skins; log tag [Movie].
/// </summary>
public static class SnakeSkinBuilder
{
    const string k_Folder = "Assets/Tunnel/Movie/Snakes";
    const string k_TexturePath = k_Folder + "/Snake Skins.png";
    const string k_SetPath = "Assets/Tunnel/Resources/Snake Skins.asset";
    const int k_Width = 256, k_Height = 128;

    static readonly Color s_Cream = new(1f, 0.95f, 0.78f), s_Ink = new(0.06f, 0.05f, 0.05f);

    [MenuItem("Tunnel/Movie/Build Snake Skins")]
    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder(k_Folder))
            AssetDatabase.CreateFolder("Assets/Tunnel/Movie", "Snakes");
        // The slices one under another, the first at the top, as Unity cuts a sheet into an array.
        int slices = 2 * SnakeSkins.k_Ranks;
        var sheet = new Texture2D(k_Width, k_Height * slices, TextureFormat.RGB24, false);
        for (int slice = 0; slice < slices; slice++)
            sheet.SetPixels(0, (slices - 1 - slice) * k_Height, k_Width, k_Height,
                slice < SnakeSkins.k_Ranks ? Body(slice) : Face(slice - SnakeSkins.k_Ranks));
        sheet.Apply();
        File.WriteAllBytes(k_TexturePath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        AssetDatabase.ImportAsset(k_TexturePath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(k_TexturePath);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.textureType = TextureImporterType.Default;
        settings.textureShape = TextureImporterShape.Texture2DArray;
        settings.flipbookColumns = 1;
        settings.flipbookRows = slices;
        settings.sRGBTexture = true;
        settings.mipmapEnabled = true;
        settings.wrapMode = TextureWrapMode.Repeat;
        settings.filterMode = FilterMode.Trilinear;
        settings.aniso = 4;
        settings.npotScale = TextureImporterNPOTScale.None;
        importer.SetTextureSettings(settings);
        importer.maxTextureSize = 8192;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android",
            overridden = true,
            maxTextureSize = 8192,
            format = TextureImporterFormat.ASTC_4x4,
        });
        importer.SaveAndReimport();
        var skins = AssetDatabase.LoadAssetAtPath<Texture2DArray>(k_TexturePath);
        var shader = Shader.Find("Tunnel/Snake Tube");
        if (skins == null || shader == null)
        {
            Debug.LogError($"[Movie] snake skins: {(skins == null ? "the texture array" : "the shader Tunnel/Snake Tube")} is missing");
            return "failed";
        }

        Material Make(string name, bool simple)
        {
            var material = new Material(shader) { name = name };
            material.SetTexture("_Skins", skins);
            material.SetFloat("_Simple", simple ? 1f : 0f);
            if (simple)
                material.EnableKeyword("_SNAKE_SIMPLE");
            return PentamerBuilder.SaveMaterial(material, $"{k_Folder}/{name}.mat");
        }
        var full = Make("Snake Tube", false);
        var far = Make("Snake Tube Simple", true);
        var set = AssetDatabase.LoadAssetAtPath<SnakeSkins>(k_SetPath);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<SnakeSkins>();
            AssetDatabase.CreateAsset(set, k_SetPath);
        }
        set.Configure(full, far);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        string log = $"[Movie] snake skins: {skins.width} × {skins.height} × {skins.depth} ({SnakeSkins.k_Ranks} bodies of {SnakeSkins.k_Kinds} kinds, and their heads), {skins.format}";
        Debug.Log(log);
        return log;
    }

    // The piece of body that repeats, for the loop with this place by length.
    static Color[] Body(int rank)
    {
        int kind = SnakeSkins.Kind(rank);
        var main = PolioCapsid.LoopColour(rank);
        float piece = SnakeSkins.Piece(kind), net = piece / Mathf.Round(piece / 5f);
        return Paint((x, w) =>
        {
            float along = x * piece;
            return Skin(main, Markings(kind, main, Dark(main), Pale(main), main * 0.6f, along, w, Mathf.Abs(w)), along, w, net);
        });
    }

    // Its head, from just behind the neck to the snout.
    static Color[] Face(int rank)
    {
        var main = PolioCapsid.LoopColour(rank);
        return Paint((x, w) =>
        {
            float head = (1f - x) * SnakeSkins.k_Head;
            return Head(Skin(main, main, head, w, 5f), Dark(main), Pale(main), head, w, Mathf.Abs(w));
        });
    }

    // Each pixel from how far along the slice it is (0 to 1) and how far round from the middle of the back (the snake's
    // own lengths, to one side or the other).
    static Color[] Paint(System.Func<float, float, Color> colour)
    {
        var pixels = new Color[k_Width * k_Height];
        for (int y = 0; y < k_Height; y++)
        {
            float round = (y + 0.5f) / k_Height;
            float w = (round > 0.5f ? round - 1f : round) * 2f * Mathf.PI * 10f;
            for (int x = 0; x < k_Width; x++)
            {
                var c = colour((x + 0.5f) / k_Width, w);
                c.a = 1f;
                pixels[y * k_Width + x] = c;
            }
        }
        return pixels;
    }

    static Color Dark(Color main) => Color.Lerp(main * 0.22f, s_Ink, 0.35f);

    static Color Pale(Color main) => Color.Lerp(main, s_Cream, 0.8f);

    // Paler underneath, and scales: a faint net of diamonds.
    static Color Skin(Color main, Color marked, float along, float w, float net)
    {
        var c = Over(marked, Pale(main), 0.85f * Smooth(21f, 27f, Mathf.Abs(w)));
        float s1 = Mathf.Abs(Repeat(along + w, net)), s2 = Mathf.Abs(Repeat(along - w, net));
        return c * (1f - 0.16f * Mathf.Max(In(s1 - 0.1f), In(s2 - 0.1f)));
    }

    static float Smooth(float from, float to, float x)
    {
        float t = Mathf.Clamp01((x - from) / (to - from));
        return t * t * (3f - 2f * t);
    }

    // 1 inside (d below 0), 0 outside, with a soft edge.
    static float In(float d) => Mathf.Clamp01(0.5f - d);

    static Color Over(Color under, Color ink, float amount) => Color.Lerp(under, ink, amount);

    // How far x is from the middle of its repeat.
    static float Repeat(float x, float period) => Mathf.Repeat(x + 0.5f * period, period) - 0.5f * period;

    static float Hash(int a, int b)
    {
        unchecked
        {
            uint h = (uint)(a * 374761393 + b * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    static Color Head(Color c, Color dark, Color pale, float head, float w, float aw)
    {
        // A dark arrow on the crown, a stripe back from each eye, the line of the mouth, nostrils.
        c = Over(c, dark, 0.85f * In(Mathf.Abs(aw - 0.38f * (head - 12f)) - 1.3f) * In(12f - head) * In(head - 30f));
        c = Over(c, dark, In(Mathf.Abs(aw - 13f) - 1.8f) * In(12f - head) * In(head - 31f));
        c = Over(c, dark, In(Mathf.Abs(aw - 20f) - 0.8f) * In(head - 19f));
        c = Over(c, s_Ink, In(new Vector2(head - 3.2f, aw - 4f).magnitude - 0.9f));
        // The eyes: gold, rimmed dark, with an upright slit and a glint.
        float eye = new Vector2(head - 11.5f, aw - 10.5f).magnitude;
        c = Over(c, s_Ink, In(eye - 4.3f));
        c = Over(c, new Color(1f, 0.85f, 0.2f), In(eye - 3.3f));
        c = Over(c, s_Ink, In(Mathf.Abs(head - 11.5f) / 1.1f + Mathf.Abs(aw - 10.5f) / 2.8f - 1f));
        c = Over(c, Color.white, In(new Vector2(head - 10.2f, aw - 9.2f).magnitude - 0.6f));
        return c;
    }

    static Color Markings(int kind, Color main, Color dark, Color pale, Color mid, float s, float w, float aw)
    {
        float x, d;
        var c = main;
        switch (kind)
        {
            case 0: // diamondback: dark diamonds edged pale
                x = Mathf.Abs(Repeat(s, 28f));
                d = (x / 13f + aw / 15f - 1f) * 9.8f;
                c = Over(c, pale, In(d - 1.6f));
                c = Over(c, dark, In(d));
                return Over(c, main, In(d + 4.5f));
            case 1: // adder: a dark zigzag down the back
                x = Mathf.Abs(Repeat(s, 26f)) / 13f;
                return Over(c, dark, In((Mathf.Abs(w - (x * 2f - 1f) * 8f) - 4.6f) * 0.7f));
            case 2: // coral snake: broad dark rings between pale ones
                x = Mathf.Abs(Repeat(s, 42f));
                c = Over(c, pale, In(x - 11f));
                return Over(c, dark, In(x - 6.5f));
            case 3: // garter snake: pale stripes with dark between
                c = Over(c, dark, In(Mathf.Abs(aw - 7.5f) - 3.2f));
                c = Over(c, pale, In(aw - 2.4f));
                return Over(c, pale, In(Mathf.Abs(aw - 15f) - 1.8f));
            case 4: // corn snake: saddles across the back, spots on the sides
                x = Repeat(s, 30f);
                d = (new Vector2(x / 9.5f, w / 14f).magnitude - 1f) * 11f;
                c = Over(Over(c, dark, In(d)), mid, In(d + 2.4f));
                return Over(c, dark, In(new Vector2(Repeat(s + 15f, 30f), aw - 17f).magnitude - 3.2f));
            case 5: // reticulated python: a dark net, a pale spot in each mesh
                float n1 = Repeat(s + w, 22f), n2 = Repeat(s - w, 22f);
                c = Over(c, pale, In(Mathf.Max(Mathf.Abs(Repeat(s + w + 11f, 22f)), Mathf.Abs(Repeat(s - w + 11f, 22f))) - 3.6f));
                return Over(c, dark, In((Mathf.Min(Mathf.Abs(n1), Mathf.Abs(n2)) - 2.4f) * 0.7f));
            case 6: // checkered
                x = Mathf.Max(Mathf.Abs(Repeat(s, 16f)), Mathf.Abs(Repeat(w, 16f))) - 4f;
                d = Mathf.Max(Mathf.Abs(Repeat(s + 8f, 16f)), Mathf.Abs(Repeat(w + 8f, 16f))) - 4f;
                return Over(c, dark, In(Mathf.Min(x, d)));
            case 7: // king snake: thin pale rings edged dark
                x = Mathf.Abs(Repeat(s, 18f));
                return Over(Over(c, dark, In(x - 4.4f)), pale, In(x - 1.8f));
            case 8: // copperhead: hourglasses, narrow on the back
                x = Mathf.Abs(Repeat(s, 34f));
                d = x - (3.5f + 9f * Mathf.Pow(Mathf.Min(aw, 22f) / 22f, 1.4f));
                return Over(Over(c, dark, In(d)), mid, In(d + 2f));
            case 9: // Russell's viper: three rows of ringed ovals
                d = new Vector2(Repeat(s, 24f) / 1.3f, w).magnitude - 6.2f;
                d = Mathf.Min(d, new Vector2(Repeat(s + 12f, 24f) / 1.2f, aw - 15f).magnitude - 5f);
                return Over(Over(Over(c, pale, In(d - 1.3f)), dark, In(d)), mid, In(d + 2.2f));
            case 10: // speckled king snake: pale and dark flecks
                int cell = Mathf.FloorToInt(s / 6f), i = cell % 24, j = Mathf.FloorToInt((w + 33f) / 6f);
                float hx = Hash(i, j), hy = Hash(j + 57, i);
                d = new Vector2(s - (cell + 0.3f + 0.4f * hx) * 6f, w + 33f - (j + 0.3f + 0.4f * hy) * 6f).magnitude - (1.2f + hx);
                return Over(c, Hash(i + 11, j + 5) > 0.45f ? dark : pale, In(d));
            case 11: // night adder: dark arrows pointing to the head
                return Over(c, dark, In((Mathf.Abs(Repeat(s + 0.9f * aw, 20f)) - 3.4f) * 0.75f) * In(aw - 20f));
            case 12: // ladder snake: two dark lines and their rungs
                c = Over(c, dark, In(Mathf.Abs(Repeat(s, 16f)) - 1.9f) * In(aw - 9f));
                return Over(c, dark, In(Mathf.Abs(aw - 9f) - 1.7f));
            case 13: // rows of dashes
                c = Over(c, pale, In(Mathf.Max(Mathf.Abs(Repeat(s, 16f)) - 4.8f, aw - 2.2f)));
                c = Over(c, dark, In(Mathf.Max(Mathf.Abs(Repeat(s + 8f, 16f)) - 4.8f, Mathf.Abs(aw - 8f) - 2f)));
                return Over(c, pale, In(Mathf.Max(Mathf.Abs(Repeat(s, 16f)) - 4.8f, Mathf.Abs(aw - 16f) - 2f)));
            case 14: // gaboon viper: pale blocks down the back joined by dark bow ties
                x = Mathf.Abs(Repeat(s, 40f));
                c = Over(c, dark, In((aw - (4f + 0.9f * x)) * 0.75f) * In(aw - 19f));
                return Over(c, pale, In(Mathf.Max(x - 8f, aw - 6f)));
            default: // two dark waves with pale beads between them
                float wave = 10f + 4.5f * Mathf.Sin(s * 2f * Mathf.PI / 24f);
                c = Over(c, dark, In(Mathf.Abs(aw - wave) - 2.2f));
                return Over(c, pale, In(new Vector2(Repeat(s - 6f, 24f), w).magnitude - 3.6f));
        }
    }
}
