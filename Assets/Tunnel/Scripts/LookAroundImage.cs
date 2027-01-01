using System;
using System.IO;
using UnityEngine;

/// <summary>
/// A look-around image: pictures of one thing from evenly spaced angles around it (a turntable series), shown by the
/// Viewer so that, as you move in front of it, you see the thing from where you are, and each eye gets its own angle
/// for depth. Two people see it each from their own place: nothing about the angle is shared, only the image. One that
/// goes all the way round (360°) stands free and turns to face whoever looks at it; one over an arc hangs flat and
/// shows the arc's ends beyond it. Kept as a .lookaround file in the Viewer's Spatial Images (made by Tunnel > Viewer >
/// Make Look-around Image from the frames Docs/LookAround/make_frames.py writes).
///
/// Between two pictures it doesn't just fade (that shows both at once, each thing twice, which looks like a jump as you
/// move): each picture has a motion map saying where its pixels go in the next picture and in the one before
/// (Docs/LookAround/add_flows.py), and the shader moves both pictures part of the way toward each other along it, then
/// fades.
///
/// The file: "LKAR", then little-endian int version (2; 1 has no motion maps), width, height, frame count, mip count,
/// TextureFormat (a compressed one, ASTC on the headset), float step (degrees between pictures), float span (degrees
/// covered), int wrap (1 = all the way round); in version 2 also int motion map size (0 for none) and float motion
/// range; then each picture's raw texture data, every mip, all the same length; then each picture's motion map
/// (RGBA32, size x size: red and green the motion to the next picture, blue and alpha to the one before, across and up
/// in parts of the width, 0..255 for -range..+range).
/// </summary>
public class LookAroundImage
{
    public const string Extension = ".lookaround";
    const int k_Version = 2;

    public int width, height, frames, mips;
    public TextureFormat format;
    /// <summary>Degrees between one picture and the next.</summary>
    public float step;
    /// <summary>The arc the pictures cover: 360 when they go all the way round.</summary>
    public float span;
    /// <summary>All the way round: it stands free and can be walked round.</summary>
    public bool wraps;
    /// <summary>Each picture's raw data (every mip), in order.</summary>
    public byte[][] data;
    /// <summary>The motion maps' width and height (0: none, so pictures only fade into each other).</summary>
    public int flowSize;
    /// <summary>The largest motion a map holds, in parts of the picture's width.</summary>
    public float flowRange;
    /// <summary>Each picture's motion map (RGBA32), in order, when <see cref="flowSize"/> isn't 0.</summary>
    public byte[][] flows;

    /// <summary>Whether it has motion maps, so it slides between pictures rather than only fading.</summary>
    public bool hasFlows => flowSize > 0 && flows != null && flows.Length == frames;

    public static bool IsLookAround(string pathOrUrl) =>
        pathOrUrl != null && pathOrUrl.Split('?')[0].EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes the file.</summary>
    public void Write(string path)
    {
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write(new[] { (byte)'L', (byte)'K', (byte)'A', (byte)'R' });
        writer.Write(k_Version);
        writer.Write(width);
        writer.Write(height);
        writer.Write(frames);
        writer.Write(mips);
        writer.Write((int)format);
        writer.Write(step);
        writer.Write(span);
        writer.Write(wraps ? 1 : 0);
        writer.Write(hasFlows ? flowSize : 0);
        writer.Write(hasFlows ? flowRange : 0f);
        foreach (var picture in data)
            writer.Write(picture);
        if (hasFlows)
            foreach (var flow in flows)
                writer.Write(flow);
    }

    /// <summary>Reads a file's bytes; null (with the reason) if it isn't one.</summary>
    public static LookAroundImage Read(byte[] bytes, out string error)
    {
        error = null;
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            if (reader.ReadByte() != 'L' || reader.ReadByte() != 'K' || reader.ReadByte() != 'A' || reader.ReadByte() != 'R')
            {
                error = "it isn't a look-around image";
                return null;
            }
            int version = reader.ReadInt32();
            if (version < 1 || version > k_Version)
            {
                error = $"it's a newer kind of look-around image (version {version})";
                return null;
            }
            var image = new LookAroundImage
            {
                width = reader.ReadInt32(),
                height = reader.ReadInt32(),
                frames = reader.ReadInt32(),
                mips = reader.ReadInt32(),
                format = (TextureFormat)reader.ReadInt32(),
                step = reader.ReadSingle(),
                span = reader.ReadSingle(),
                wraps = reader.ReadInt32() != 0,
            };
            if (version >= 2)
            {
                image.flowSize = reader.ReadInt32();
                image.flowRange = reader.ReadSingle();
            }
            long flowBytes = (long)image.flowSize * image.flowSize * 4;
            long left = bytes.Length - reader.BaseStream.Position - flowBytes * Math.Max(image.frames, 0);
            if (image.frames < 1 || image.width < 1 || image.height < 1 || image.flowSize < 0 || left <= 0 || left % image.frames != 0)
            {
                error = "its pictures don't add up";
                return null;
            }
            int each = (int)(left / image.frames);
            image.data = new byte[image.frames][];
            for (int i = 0; i < image.frames; i++)
                image.data[i] = reader.ReadBytes(each);
            if (image.flowSize > 0)
            {
                image.flows = new byte[image.frames][];
                for (int i = 0; i < image.frames; i++)
                    image.flows[i] = reader.ReadBytes((int)flowBytes);
            }
            return image;
        }
        catch (Exception e)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>Bytes of one mip level of one picture (block-compressed formats by their blocks).</summary>
    public static int MipBytes(TextureFormat format, int width, int height)
    {
        var (bw, bh, bytes) = format switch
        {
            TextureFormat.ASTC_4x4 => (4, 4, 16),
            TextureFormat.ASTC_5x5 => (5, 5, 16),
            TextureFormat.ASTC_6x6 => (6, 6, 16),
            TextureFormat.ASTC_8x8 => (8, 8, 16),
            TextureFormat.ASTC_10x10 => (10, 10, 16),
            TextureFormat.ASTC_12x12 => (12, 12, 16),
            TextureFormat.DXT5 => (4, 4, 16),
            TextureFormat.ETC2_RGBA8 => (4, 4, 16),
            TextureFormat.RGBA32 => (1, 1, 4),
            _ => (1, 1, 4),
        };
        return ((width + bw - 1) / bw) * ((height + bh - 1) / bh) * bytes;
    }

    /// <summary>The pictures as one texture array for the look-around shader; null if this device can't show the format.</summary>
    public Texture2DArray MakeTexture(out string error)
    {
        error = null;
        if (!SystemInfo.SupportsTextureFormat(format))
        {
            error = $"this device can't show {format} pictures";
            return null;
        }
        var texture = new Texture2DArray(width, height, frames, format, mips, false) { name = "Look-around", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
        for (int i = 0; i < frames; i++)
        {
            int offset = 0, w = width, h = height;
            for (int m = 0; m < mips; m++)
            {
                int size = MipBytes(format, w, h);
                texture.SetPixelData(data[i], m, i, offset);
                offset += size;
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
            }
        }
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>The motion maps as one texture array (not colour, no mipmaps), or null if it has none.</summary>
    public Texture2DArray MakeFlowTexture()
    {
        if (!hasFlows)
            return null;
        var texture = new Texture2DArray(flowSize, flowSize, frames, TextureFormat.RGBA32, false, true) { name = "Look-around motion", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int i = 0; i < frames; i++)
            texture.SetPixelData(flows[i], 0, i);
        texture.Apply(false, true);
        return texture;
    }

    /// <summary>
    /// Which picture (fractional: between two, they blend) an eye at <paramref name="eye"/> sees, for an image centred
    /// at <paramref name="center"/> facing <paramref name="front"/>, with <paramref name="right"/> the right of someone
    /// looking at it. Moving left shows later pictures (the thing seems to turn right, as the movie's pictures do).
    /// Over an arc, out to the arc's ends; all the way round, wrapping. The look-around shader does the same sum.
    /// </summary>
    public static float SliceFor(Vector3 eye, Vector3 center, Vector3 front, Vector3 right, int frames, float step, float span, bool wraps)
    {
        var v = eye - center;
        float angle = Mathf.Atan2(Vector3.Dot(v, right), Vector3.Dot(v, front)) * Mathf.Rad2Deg;
        if (wraps)
        {
            float s = -angle / step;
            return Mathf.Repeat(s, frames);
        }
        return Mathf.Clamp((span * 0.5f - angle) / step, 0f, frames - 1);
    }
}
