using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// A move the tunnel's figure can perform once, such as Muybridge's high jump: a list of key poses in time, each a
/// set of joint angles in degrees, plus where the body is (how far it has gone, how high the hips are, which way it
/// faces). <see cref="FigureMotionPlayer"/> plays it on the figure, easing smoothly from one key pose to the next.
/// Edit the numbers in the Inspector (they take effect at once, even in Play mode) or in the .asset file.
///
/// How the angles are measured (0 everywhere is standing straight with the arms hanging down):
/// - The pelvis frame (lean, roll) and the chest frame (spine) come first; legs are measured from the pelvis, arms
///   and head from the chest.
/// - Hip and shoulder flex: + swings the thigh or arm forward (90 points it straight ahead, 180 straight up), − back.
/// - Hip and shoulder out: + lifts it out to the side.
/// - Knee and elbow: + bends.
/// - Ankle: + points the toes, − pulls them up.
/// - Lean and spine bend: + bends forward. Roll and spine side: + tilts to the right. Spine twist and turn: + to the
///   right (clockwise seen from above). Neck: + nods down.
/// Distances and heights are in the figure's own heights, so a small figure jumps like a person, only smaller.
/// </summary>
[CreateAssetMenu(menuName = "Tunnel/Figure Motion", fileName = "FigureMotion")]
public class FigureMotion : ScriptableObject
{
    [Serializable]
    public class Key
    {
        [Tooltip("Which photograph (or in-between) this pose comes from, and what the body is doing.")]
        public string photo;

        [Tooltip("When, in seconds from the start.")]
        public float time;

        [Header("Where the body is")]
        [Tooltip("0: a foot is on the ground (the lower foot is kept on it). 1: in the air, the hips at the height below.")]
        [Range(0f, 1f)] public float airborne;
        [Tooltip("Height of the hips above the ground while in the air, in the figure's heights (standing is about 0.53).")]
        public float hips = 0.53f;
        [Tooltip("How far the figure has gone forward from where it started, in its heights.")]
        public float forward;
        [Tooltip("How far it has turned, degrees (+ to the right, clockwise seen from above).")]
        public float turn;

        [Header("Pelvis and spine")]
        public float lean;
        public float roll;
        public float spineBend;
        public float spineSide;
        public float spineTwist;
        public float neck;

        [Header("Left leg")]
        public float hipFlexL;
        public float hipOutL;
        public float kneeL;
        public float ankleL;

        [Header("Right leg")]
        public float hipFlexR;
        public float hipOutR;
        public float kneeR;
        public float ankleR;

        [Header("Left arm")]
        public float shoulderFlexL;
        public float shoulderOutL;
        public float elbowL;

        [Header("Right arm")]
        public float shoulderFlexR;
        public float shoulderOutR;
        public float elbowR;
    }

    [Tooltip("What players say after \"figure\" to start it (e.g. \"high jump\"), and the first one is its name.")]
    public string[] phrases = { "high jump" };

    [Tooltip("Seconds to ease from what the figure was doing into the first key pose.")]
    public float blendIn = 0.2f;

    [Tooltip("Seconds to ease from the last key pose back to the figure's own standing pose.")]
    public float blendOut = 0.35f;

    [Header("The bar it jumps over (0 height: no bar)")]
    [Tooltip("Height of the crossbar, in the figure's heights.")]
    public float barHeight = 0.72f;
    [Tooltip("How far ahead of the start the bar stands, in the figure's heights.")]
    public float barForward = 2.1f;
    [Tooltip("Width between the two standards, in the figure's heights.")]
    public float barWidth = 1.4f;

    [Tooltip("The key poses, in time order.")]
    public List<Key> keys = new();

    /// <summary>The name used to ask for it (its first phrase without spaces, e.g. "highjump").</summary>
    public string motionName => phrases != null && phrases.Length > 0 ? phrases[0].Replace(" ", "").ToLowerInvariant() : name;

    /// <summary>Seconds until the last key pose (the ease back to standing comes after).</summary>
    public float lastKeyTime => keys.Count > 0 ? keys[^1].time : 0f;

    /// <summary>The whole move, from the start to standing again.</summary>
    public float duration => lastKeyTime + blendOut;

    /// <summary>How strongly the move holds the body at a time: easing in from 0, 1 through the keys, easing out to 0.</summary>
    public float Weight(float t)
    {
        float into = blendIn > 0f ? Mathf.SmoothStep(0f, 1f, t / blendIn) : 1f;
        float outOf = blendOut > 0f ? 1f - Mathf.SmoothStep(0f, 1f, (t - lastKeyTime) / blendOut) : (t < lastKeyTime ? 1f : 0f);
        return Mathf.Clamp01(Mathf.Min(into, outOf));
    }

    // Every number of a key, found once by reflection, then read into a table: values[key][channel].
    static FieldInfo[] s_Channels;
    float[][] m_Values;
    float[][] m_Slopes;

    static FieldInfo[] Channels => s_Channels ??= Array.FindAll(typeof(Key).GetFields(), f => f.FieldType == typeof(float) && f.Name != nameof(Key.time));

    void OnValidate() => m_Values = null;
    void OnEnable() => m_Values = null;

    /// <summary>The pose at a time, eased between key poses (each number on a smooth curve that never overshoots).</summary>
    public void Sample(float t, Key into)
    {
        var channels = Channels;
        if (keys.Count == 0)
            return;
        if (m_Values == null || m_Values.Length != keys.Count)
            Prepare();
        int n = keys.Count;
        if (n == 1 || t <= keys[0].time)
        {
            Set(into, 0, channels);
            return;
        }
        if (t >= keys[n - 1].time)
        {
            Set(into, n - 1, channels);
            return;
        }
        int k = 0;
        while (k < n - 2 && t > keys[k + 1].time)
            k++;
        float t0 = keys[k].time, t1 = keys[k + 1].time, span = Mathf.Max(1e-5f, t1 - t0);
        float s = (t - t0) / span, s2 = s * s, s3 = s2 * s;
        float h00 = 2f * s3 - 3f * s2 + 1f, h10 = s3 - 2f * s2 + s, h01 = -2f * s3 + 3f * s2, h11 = s3 - s2;
        for (int c = 0; c < channels.Length; c++)
        {
            float v = h00 * m_Values[k][c] + h10 * span * m_Slopes[k][c] + h01 * m_Values[k + 1][c] + h11 * span * m_Slopes[k + 1][c];
            channels[c].SetValue(into, v);
        }
        into.time = t;
        into.photo = s < 0.5f ? keys[k].photo : keys[k + 1].photo;
    }

    void Set(Key into, int k, FieldInfo[] channels)
    {
        if (m_Values == null)
            Prepare();
        for (int c = 0; c < channels.Length; c++)
            channels[c].SetValue(into, m_Values[k][c]);
        into.photo = keys[k].photo;
        into.time = keys[k].time;
    }

    // Monotone cubic slopes (Fritsch–Carlson): smooth through every key, still at the first and last.
    void Prepare()
    {
        var channels = Channels;
        int n = keys.Count;
        m_Values = new float[n][];
        m_Slopes = new float[n][];
        for (int k = 0; k < n; k++)
        {
            m_Values[k] = new float[channels.Length];
            m_Slopes[k] = new float[channels.Length];
            for (int c = 0; c < channels.Length; c++)
                m_Values[k][c] = (float)channels[c].GetValue(keys[k]);
        }
        for (int c = 0; c < channels.Length; c++)
        {
            var d = new float[Mathf.Max(0, n - 1)];
            for (int k = 0; k < n - 1; k++)
                d[k] = (m_Values[k + 1][c] - m_Values[k][c]) / Mathf.Max(1e-5f, keys[k + 1].time - keys[k].time);
            for (int k = 1; k < n - 1; k++)
                m_Slopes[k][c] = d[k - 1] * d[k] <= 0f ? 0f : (d[k - 1] + d[k]) * 0.5f;
            for (int k = 0; k < n - 1; k++)
            {
                if (Mathf.Abs(d[k]) < 1e-6f)
                {
                    m_Slopes[k][c] = m_Slopes[k + 1][c] = 0f;
                    continue;
                }
                float a = m_Slopes[k][c] / d[k], b = m_Slopes[k + 1][c] / d[k], sum = a * a + b * b;
                if (sum > 9f)
                {
                    float tau = 3f / Mathf.Sqrt(sum);
                    m_Slopes[k][c] = tau * a * d[k];
                    m_Slopes[k + 1][c] = tau * b * d[k];
                }
            }
        }
    }
}
