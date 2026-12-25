using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Lets what is set on or into the tunnel's walls go with the tunnel when someone moves it (by its handle, or its
/// height): mixed reality boxes (and the molecules inside), signs, palettes, painting copies and a movie menu laid on
/// a wall. Signs,
/// palettes and painting copies each keep a <see cref="Rider"/>, which holds them to their place on the wall; boxes and
/// menus ask, once a frame, whether the segment they're on moved since the last frame and by how much, and move
/// themselves by the same amount. The browser and Viewer panels keep to their wall their own way (BrowserPanel).
/// </summary>
public static class TunnelWallRide
{
    static readonly Dictionary<TunnelSegmentGeometry, (Vector3 position, Quaternion rotation)> s_Last = new();
    static readonly Dictionary<TunnelSegmentGeometry, Matrix4x4> s_Moves = new();
    static int s_Frame = -1;

    /// <summary>
    /// Whether this segment moved since the last frame; if so, <paramref name="move"/> takes a point where it was on
    /// the segment to where it is now (<c>move.MultiplyPoint3x4</c>) and a rotation likewise (<c>move.rotation *</c>).
    /// </summary>
    public static bool Moved(TunnelSegmentGeometry segment, out Matrix4x4 move)
    {
        Refresh();
        move = Matrix4x4.identity;
        return segment != null && s_Moves.TryGetValue(segment, out move);
    }

    /// <summary>A segment's pose in the world, without scale.</summary>
    public static Matrix4x4 PoseOf(TunnelSegmentGeometry segment) =>
        Matrix4x4.TRS(segment.transform.position, segment.transform.rotation, Vector3.one);

    /// <summary>Moves a transform (and its body, if it has one) the way a segment moved.</summary>
    public static void Apply(Matrix4x4 move, Transform target, Rigidbody body = null)
    {
        // From the body when it has one: an interpolated body's transform lags a frame behind where it was put.
        var position = move.MultiplyPoint3x4(body != null ? body.position : target.position);
        var rotation = move.rotation * (body != null ? body.rotation : target.rotation);
        target.SetPositionAndRotation(position, rotation);
        if (body != null)
        {
            body.position = position;
            body.rotation = rotation;
        }
    }

    /// <summary>
    /// Keeps something that lies flat on a wall (its forward into the wall) in its place there while the tunnel is
    /// moved: a sign, a palette, a painting copy. It remembers the exact place on the wall, so however the tunnel goes,
    /// slowly, fast or in starts and stops, the thing is where it was on the wall.
    /// </summary>
    public class Rider
    {
        TunnelSegmentGeometry m_Wall;
        Matrix4x4 m_OnWall;       // its pose in the segment's frame
        Vector3 m_Position;       // where it was last seen or put
        Quaternion m_Rotation;

        /// <summary>
        /// Called once a frame on the headset that moves it; <paramref name="free"/> is false while it's in a hand.
        /// <paramref name="gap"/> is how far its transform sits in from the wall's surface.
        /// </summary>
        public void Ride(Transform target, Rigidbody body, float gap, bool free)
        {
            if (!free)
            {
                m_Wall = null;
                return;
            }
            // From the body when it has one: an interpolated body's transform lags behind where it was put, by enough
            // far down a turning tunnel to look off the wall.
            var position = body != null ? body.position : target.position;
            var rotation = body != null ? body.rotation : target.rotation;
            if (m_Wall != null && !Differs(position, rotation, m_Position, m_Rotation, 1e-4f))
            {
                var now = PoseOf(m_Wall) * m_OnWall;
                var nowRotation = now.rotation;
                if (Differs(now.GetPosition(), nowRotation, m_Position, m_Rotation, k_Still))
                {
                    m_Position = now.GetPosition();
                    m_Rotation = nowRotation;
                    target.SetPositionAndRotation(m_Position, m_Rotation);
                    if (body != null)
                    {
                        body.position = m_Position;
                        body.rotation = m_Rotation;
                    }
                }
                else if (!LiesOn(m_Wall, position, rotation, gap))
                {
                    m_Wall = null; // the wall itself changed
                }
                return;
            }

            // New here, or put somewhere else since: which wall is it on now, and where?
            m_Wall = WallUnder(position, rotation, gap);
            if (m_Wall == null)
                return;
            m_Position = position;
            m_Rotation = rotation;
            m_OnWall = PoseOf(m_Wall).inverse * Matrix4x4.TRS(position, rotation, Vector3.one);
        }
    }

    /// <summary>The flat tunnel wall something lies flat on (forward into it, <paramref name="gap"/> in from it), or null.</summary>
    public static TunnelSegmentGeometry WallUnder(Vector3 position, Quaternion rotation, float gap)
    {
        foreach (var segment in TunnelSegmentGeometry.all)
        {
            if (segment != null && segment.isActiveAndEnabled && LiesOn(segment, position, rotation, gap))
                return segment;
        }
        return null;
    }

    static bool LiesOn(TunnelSegmentGeometry segment, Vector3 position, Quaternion rotation, float gap)
    {
        var frame = segment.transform;
        var p = frame.InverseTransformPoint(position);
        if (Mathf.Abs(p.z) > segment.length * 0.5f + 0.01f || p.y < 0f || p.y > segment.wallHeight)
            return false;
        int side = p.x < 0f ? -1 : 1;
        float off = Mathf.Abs(segment.width * 0.5f - side * p.x - gap);
        return off < 0.01f && Vector3.Angle(rotation * Vector3.forward, frame.TransformDirection(Vector3.right * side)) < 2f;
    }

    const float k_Still = 1e-5f; // meters, and about as much in a quaternion's parts (a thousandth of a degree)

    // Quaternion.Angle calls anything under about 0.16 degrees no turn at all, which a slow hand turns the tunnel by
    // every frame, so the parts are compared instead (q and -q are the same turn).
    static bool Differs(Vector3 position, Quaternion rotation, Vector3 otherPosition, Quaternion otherRotation, float by)
    {
        if ((position - otherPosition).sqrMagnitude > by * by)
            return true;
        var a = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w);
        var b = new Vector4(otherRotation.x, otherRotation.y, otherRotation.z, otherRotation.w);
        return Mathf.Min((a - b).sqrMagnitude, (a + b).sqrMagnitude) > by * by;
    }

    // Once a frame, the first time anyone asks: how each segment moved since the frame before. A move too small to tell
    // is not forgotten but adds up until it can be told.
    static void Refresh()
    {
        if (s_Frame == Time.frameCount)
            return;
        // Nobody asked last frame: the poses kept are old, so this frame only catches up (no move is reported).
        bool lastFrame = s_Frame == Time.frameCount - 1;
        s_Frame = Time.frameCount;
        s_Moves.Clear();
        foreach (var segment in TunnelSegmentGeometry.all)
        {
            if (segment == null)
                continue;
            var t = segment.transform;
            var position = t.position;
            var rotation = t.rotation;
            if (lastFrame && s_Last.TryGetValue(segment, out var last))
            {
                if (!Differs(position, rotation, last.position, last.rotation, k_Still))
                    continue;
                s_Moves[segment] = Matrix4x4.TRS(position, rotation, Vector3.one) * Matrix4x4.TRS(last.position, last.rotation, Vector3.one).inverse;
            }
            s_Last[segment] = (position, rotation);
        }
    }
}
