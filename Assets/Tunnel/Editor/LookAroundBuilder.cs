using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tunnel > Viewer > Make Look-around Image: turns a folder of frames from Docs/LookAround/make_frames.py (frame_000.png
/// ..., and lookaround.json saying how many degrees apart they are and whether they go all the way round) into a
/// .lookaround file in the Viewer's Spatial Images (see <see cref="LookAroundImage"/>). Each frame is compressed with its
/// mipmaps to ASTC 6x6, which the Quest shows straight from memory: about 0.6 MB a 1024-pixel frame, against 5.6 MB
/// uncompressed. If Docs/LookAround/add_flows.py has been run on the folder, its motion maps (flow_000.png ...) go in
/// too, so the Viewer slides between pictures rather than only fading. Also makes the look-around material the Viewer uses (Resources/ViewerLookAround).
/// Media is kept out of git: the file exists on this Mac and in builds made here, or push it to a headset with
/// push-media.sh spatial-images.
/// </summary>
public static class LookAroundBuilder
{
    const string k_Material = "Assets/Tunnel/Resources/ViewerLookAround.mat";
    const TextureFormat k_Format = TextureFormat.ASTC_6x6;

    [System.Serializable]
    class Meta
    {
        public string name;
        public int frames;
        public float step;
        public float span;
        public bool wrap;
        public float flowRange;
    }

    [MenuItem("Tunnel/Viewer/Make Look-around Image...")]
    static void Choose()
    {
        string folder = EditorUtility.OpenFolderPanel("Frames from Docs/LookAround/make_frames.py", "", "");
        if (!string.IsNullOrEmpty(folder))
            Make(folder, null);
    }

    /// <summary>Makes the material the Viewer shows look-around images with, if it isn't there.</summary>
    public static void MakeMaterial()
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(k_Material) != null)
            return;
        var shader = Shader.Find("Tunnel/ViewerLookAround");
        if (shader == null)
        {
            Debug.LogError("[Viewer] the Tunnel/ViewerLookAround shader isn't compiled yet");
            return;
        }
        AssetDatabase.CreateAsset(new Material(shader) { name = "ViewerLookAround" }, k_Material);
        AssetDatabase.SaveAssets();
    }

    /// <summary>
    /// Writes the .lookaround file for a frames folder: to <paramref name="outPath"/>, or by its name into
    /// StreamingAssets/Viewer/Spatial Images. Returns the file's path, or null.
    /// </summary>
    public static string Make(string folder, string outPath)
    {
        MakeMaterial();
        var meta = JsonUtility.FromJson<Meta>(File.ReadAllText(Path.Combine(folder, "lookaround.json")));
        var files = Directory.GetFiles(folder, "frame_*.png").OrderBy(f => f).ToArray();
        if (files.Length == 0 || files.Length != meta.frames)
        {
            Debug.LogError($"[Viewer] {folder} has {files.Length} frames, its lookaround.json says {meta.frames}");
            return null;
        }
        string name = string.IsNullOrEmpty(meta.name) ? Path.GetFileName(folder) : meta.name;
        outPath ??= Path.Combine(Application.streamingAssetsPath, ViewerLibrary.FolderName, "Spatial Images", name + LookAroundImage.Extension);

        var image = new LookAroundImage { frames = files.Length, format = k_Format, step = meta.step, span = meta.span, wraps = meta.wrap };
        image.data = new byte[files.Length][];
        try
        {
            for (int i = 0; i < files.Length; i++)
            {
                if (EditorUtility.DisplayCancelableProgressBar("Look-around image", $"Compressing frame {i + 1} of {files.Length}", (float)i / files.Length))
                    return null;
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                texture.LoadImage(File.ReadAllBytes(files[i]), false);
                // The frames' clear parts already carry the edge's colour (make_frames.py), so mipmaps don't darken the edge.
                texture.Apply(true, false);
                EditorUtility.CompressTexture(texture, k_Format, TextureCompressionQuality.Best);
                if (i == 0)
                {
                    image.width = texture.width;
                    image.height = texture.height;
                    image.mips = texture.mipmapCount;
                }
                image.data[i] = texture.GetRawTextureData();
                Object.DestroyImmediate(texture);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        // Motion maps from Docs/LookAround/add_flows.py, if it has been run on the folder.
        var flowFiles = Directory.GetFiles(folder, "flow_*.png").OrderBy(f => f).ToArray();
        if (flowFiles.Length == files.Length && meta.flowRange > 0f)
        {
            image.flows = new byte[flowFiles.Length][];
            image.flowRange = meta.flowRange;
            for (int i = 0; i < flowFiles.Length; i++)
            {
                var flow = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                flow.LoadImage(File.ReadAllBytes(flowFiles[i]), false);
                if (i == 0)
                    image.flowSize = flow.width;
                if (flow.width != image.flowSize || flow.height != image.flowSize)
                {
                    Debug.LogError($"[Viewer] {flowFiles[i]} is {flow.width}x{flow.height}, not {image.flowSize} square");
                    return null;
                }
                // LoadImage makes a PNG ARGB32 whatever the texture was made as, so copy the colours over as R, G, B, A.
                var colours = flow.GetPixels32();
                var rgba = new byte[colours.Length * 4];
                for (int p = 0; p < colours.Length; p++)
                {
                    rgba[p * 4] = colours[p].r;
                    rgba[p * 4 + 1] = colours[p].g;
                    rgba[p * 4 + 2] = colours[p].b;
                    rgba[p * 4 + 3] = colours[p].a;
                }
                image.flows[i] = rgba;
                Object.DestroyImmediate(flow);
            }
        }
        else if (flowFiles.Length > 0)
            Debug.LogWarning($"[Viewer] {folder} has {flowFiles.Length} motion maps for {files.Length} frames (or no flowRange): leaving them out");

        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        image.Write(outPath);
        long bytes = new FileInfo(outPath).Length;
        Debug.Log($"[Viewer] look-around image {outPath}: {image.frames} frames {image.width}x{image.height} {image.format} with {image.mips} mips, " +
            $"{image.step:0.##}° apart over {(image.wraps ? "360° (all the way round)" : $"{image.span:0.##}°")}, " +
            $"{(image.hasFlows ? $"with {image.flowSize}x{image.flowSize} motion maps" : "no motion maps (pictures only fade)")}, {bytes / 1048576f:0.0} MB");
        AssetDatabase.Refresh();
        return outPath;
    }
}
