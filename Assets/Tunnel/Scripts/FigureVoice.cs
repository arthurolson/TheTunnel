using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Android;
using XRMultiplayer;

/// <summary>
/// Listens for spoken commands to the tunnel's figure, such as "figure high jump" or "figure broad jump", and has the figure do the move
/// for everyone (see <see cref="FigureMotionPlayer"/>). It listens only while there is a figure in the tunnel and the
/// app is in front, and only with the headset's own on-device speech recognizer (Android's SpeechRecognizer made with
/// createOnDeviceSpeechRecognizer), so what is said never leaves the headset and no network or account is needed. If
/// the headset has no on-device recognizer, or its microphone is switched off, the TS Menu's Figure moves list (it opens
/// with New figure) says so and its buttons start the moves. Asks for the microphone permission when it first needs it (voice chat asks for the same
/// one). In the Editor nothing listens; tests pass words to <see cref="Heard"/> instead.
/// </summary>
public class FigureVoice : MonoBehaviour
{
#pragma warning disable 414 // (used only on the headset)
    [Tooltip("Use the headset's network speech recognizer when there is no on-device one (what is said then leaves the headset). Off by default.")]
    [SerializeField] bool m_AllowNetworkRecognizer;

    [Tooltip("Language of the recognizer.")]
    [SerializeField] string m_Language = "en-US";
#pragma warning restore 414

    static FigureVoice s_Instance;

    /// <summary>The last thing heard (for tests and the log).</summary>
    public static string lastHeard { get; private set; } = "";

    /// <summary>Whether the recognizer is listening now.</summary>
    public static bool listening => s_Instance != null && s_Instance.m_Listening;

    /// <summary>Why it isn't listening, when it can't (no recognizer, no permission), or empty.</summary>
    public static string unavailable => s_Instance != null ? s_Instance.m_Unavailable : "";

    const string k_NoMicrophone = "no microphone permission";

    /// <summary>
    /// Whether the figure can't hear because the microphone isn't allowed or is switched off in the headset's privacy
    /// settings (the recognizer then answers "no permission").
    /// </summary>
    public static bool microphoneOff => unavailable == k_NoMicrophone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (s_Instance != null)
            return;
        var go = new GameObject("Figure Voice");
        DontDestroyOnLoad(go);
        s_Instance = go.AddComponent<FigureVoice>();
    }

    /// <summary>
    /// Words heard (from the recognizer, or a test): if they say "figure" and then one of a figure's moves, that move
    /// starts. Returns whether it was a command.
    /// </summary>
    public static bool Heard(string words, string source = "voice")
    {
        string said = Normalize(words);
        if (said.Length == 0)
            return false;
        lastHeard = said;
        var figure = FigureMotionPlayer.Chosen();
        if (figure == null)
        {
            if (said.Contains("figure"))
                Debug.Log($"[Voice] heard \"{said}\" but there is no figure in the tunnel");
            return false;
        }
        foreach (var motion in figure.motions)
        {
            if (motion == null)
                continue;
            foreach (var phrase in motion.phrases)
            {
                string p = Normalize(phrase);
                // "figure high jump", "figure highjump", "figure, hi jump": the spaces in the phrase are optional.
                var pattern = @"\bfigures?\s+" + string.Join(@"\s*", p.Split(' ')) + @"\b";
                if (!Regex.IsMatch((" " + said + " ").Replace(" hi ", " high "), pattern))
                    continue;
                if (s_Instance != null && Time.unscaledTime < s_Instance.m_QuietUntil)
                    return true; // the same words again (a partial result, then the final one)
                if (s_Instance != null)
                    s_Instance.m_QuietUntil = Time.unscaledTime + 3f;
                Debug.Log($"[Voice] heard \"{said}\" ({source}): {motion.motionName}");
                string result = figure.Request(motion.motionName, $"said \"{said}\"");
                PlayerHudNotification.Instance?.ShowText(result, 2f);
                return true;
            }
        }
        return false;
    }

    static string Normalize(string words)
    {
        if (string.IsNullOrEmpty(words))
            return "";
        var sb = new StringBuilder(words.Length);
        foreach (char c in words.ToLowerInvariant())
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    float m_QuietUntil;
    float m_LastEvent;
    bool m_Listening;
    bool m_Paused;
    string m_Unavailable = "";
    float m_NextTry;
    int m_Failures;
    bool m_AskedPermission;

    // What the recognizer reports on Android's thread, handled here on Unity's.
    readonly ConcurrentQueue<(string kind, string text, int code)> m_Events = new();

#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject m_Activity;
    AndroidJavaObject m_Recognizer;
    AndroidJavaObject m_Intent;
    Listener m_Listener;
    bool m_NoRecognizer;
#endif

    void Update()
    {
        while (m_Events.TryDequeue(out var e))
            OnEvent(e.kind, e.text, e.code);
#if UNITY_ANDROID && !UNITY_EDITOR
        bool wanted = !m_Paused && TunnelFigure.all.Count > 0 && !m_NoRecognizer;
        if (!wanted)
        {
            if (m_Listening || m_Recognizer != null)
                StopListening("no figure in the tunnel, or the app is in the background");
            return;
        }
        // A session that went quiet without a result or an error: start another.
        if (m_Listening && Time.unscaledTime - m_LastEvent > 20f)
        {
            Debug.Log("[Voice] the recognizer went quiet; listening again");
            m_Listening = false;
        }
        if (m_Listening || Time.unscaledTime < m_NextTry)
            return;
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            if (!m_AskedPermission)
            {
                m_AskedPermission = true;
                m_Unavailable = k_NoMicrophone;
                Debug.Log("[Voice] asking for the microphone, to hear the figure's moves (\"figure high jump\")");
                Permission.RequestUserPermission(Permission.Microphone);
            }
            m_NextTry = Time.unscaledTime + 2f;
            return;
        }
        StartListening();
#endif
    }

    void OnApplicationPause(bool paused)
    {
        m_Paused = paused;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (paused)
            StopListening("the app went to the background");
#endif
    }

    void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        StopListening("closing");
#endif
        if (s_Instance == this)
            s_Instance = null;
    }

    void OnEvent(string kind, string text, int code)
    {
        m_LastEvent = Time.unscaledTime;
        switch (kind)
        {
            case "created":
                m_Unavailable = "";
                Debug.Log($"[Voice] listening for the figure's moves (\"figure high jump\") with the headset's {text} speech recognizer");
                break;
            case "unavailable":
                Debug.Log($"[Voice] can't listen: {text}. The TS Menu's Figure moves list (under New figure) starts the moves instead.");
                m_Listening = false;
                break;
            case "failed":
                Debug.LogWarning($"[Voice] the speech recognizer failed: {text}");
                Restart(10f);
                break;
            case "partial":
            case "result":
                if (!string.IsNullOrEmpty(text) && Heard(text, kind == "partial" ? "voice, partial" : "voice"))
                    m_Failures = 0;
                if (kind == "result")
                    Restart(0.2f);
                break;
            case "ready":
                m_Failures = 0;
                if (m_Unavailable == k_NoMicrophone)
                    Debug.Log("[Voice] the microphone is on again");
                m_Unavailable = ""; // hearing again (the microphone was switched back on)
                break;
            case "error":
                // 6 speech timeout and 7 no match are just silence or other talk: listen again.
                if (code == 6 || code == 7)
                {
                    Restart(0.2f);
                    break;
                }
                m_Failures++;
                Debug.Log($"[Voice] recognizer error {code} ({ErrorName(code)}), {m_Failures} in a row");
                if (code == 9)
                {
                    if (m_Unavailable != k_NoMicrophone)
                        Debug.Log("[Voice] the headset's microphone is off or not allowed: the Figure moves list says so");
                    m_Unavailable = k_NoMicrophone;
                    Restart(10f);
                }
                else
                    Restart(m_Failures > 5 ? 15f : 1f + m_Failures);
                break;
        }
    }

    static string ErrorName(int code) => code switch
    {
        1 => "network timeout", 2 => "network", 3 => "audio (the microphone may be busy)", 4 => "server", 5 => "client",
        6 => "speech timeout", 7 => "no match", 8 => "recognizer busy", 9 => "no permission", 10 => "too many requests",
        11 => "server disconnected", 12 => "language not supported", 13 => "language unavailable", 14 => "cannot check support",
        _ => "unknown",
    };

    void Restart(float after)
    {
        m_Listening = false;
        m_NextTry = Time.unscaledTime + after;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    void StartListening()
    {
        m_Listening = true;
        m_LastEvent = Time.unscaledTime;
        m_NextTry = Time.unscaledTime + 5f;
        try
        {
            if (m_Activity == null)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                m_Activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            }
            // The recognizer lives on Android's main thread.
            m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(StartOnUiThread));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Voice] couldn't start listening: {e.Message}");
            m_Listening = false;
            m_NextTry = Time.unscaledTime + 10f;
        }
    }

    void StartOnUiThread()
    {
        try
        {
            if (m_Recognizer == null)
            {
                using var recognizerClass = new AndroidJavaClass("android.speech.SpeechRecognizer");
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                int sdk = version.GetStatic<int>("SDK_INT");
                bool onDevice = sdk >= 31 && recognizerClass.CallStatic<bool>("isOnDeviceRecognitionAvailable", m_Activity);
                bool network = recognizerClass.CallStatic<bool>("isRecognitionAvailable", m_Activity);
                if (onDevice)
                    m_Recognizer = recognizerClass.CallStatic<AndroidJavaObject>("createOnDeviceSpeechRecognizer", m_Activity);
                else if (m_AllowNetworkRecognizer && network)
                    m_Recognizer = recognizerClass.CallStatic<AndroidJavaObject>("createSpeechRecognizer", m_Activity);
                if (m_Recognizer == null)
                {
                    m_NoRecognizer = true;
                    m_Unavailable = $"no on-device speech recognizer on this headset (Android {sdk}; a network one {(network ? "is there but not used" : "isn't there either")})";
                    m_Events.Enqueue(("unavailable", m_Unavailable, 0));
                    return;
                }
                m_Listener = new Listener(m_Events);
                m_Recognizer.Call("setRecognitionListener", m_Listener);
                m_Intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
                m_Intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form").Dispose();
                m_Intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE", m_Language).Dispose();
                m_Intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", true).Dispose();
                m_Intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PREFER_OFFLINE", true).Dispose();
                m_Intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 5).Dispose();
                m_Events.Enqueue(("created", onDevice ? "on-device" : "network", 0));
            }
            m_Recognizer.Call("startListening", m_Intent);
        }
        catch (System.Exception e)
        {
            m_Events.Enqueue(("failed", e.Message, 0));
        }
    }

    void StopListening(string why)
    {
        bool was = m_Listening || m_Recognizer != null;
        m_Listening = false;
        var recognizer = m_Recognizer;
        m_Recognizer = null;
        m_Intent?.Dispose();
        m_Intent = null;
        if (recognizer != null && m_Activity != null)
        {
            try
            {
                m_Activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        recognizer.Call("cancel");
                        recognizer.Call("destroy");
                    }
                    catch (System.Exception) { }
                    recognizer.Dispose();
                }));
            }
            catch (System.Exception) { }
        }
        if (was)
            Debug.Log($"[Voice] stopped listening: {why}");
    }

    // Android's RecognitionListener, called on Android's main thread: it only queues what it hears.
    class Listener : AndroidJavaProxy
    {
        readonly ConcurrentQueue<(string kind, string text, int code)> m_Queue;

        public Listener(ConcurrentQueue<(string, string, int)> queue) : base("android.speech.RecognitionListener") => m_Queue = queue;

        void onReadyForSpeech(AndroidJavaObject bundle) => m_Queue.Enqueue(("ready", "", 0));
        void onBeginningOfSpeech() { }
        void onRmsChanged(float db) { }
        void onBufferReceived(byte[] buffer) { }
        void onEndOfSpeech() { }
        void onError(int error) => m_Queue.Enqueue(("error", "", error));
        void onResults(AndroidJavaObject bundle) => m_Queue.Enqueue(("result", Words(bundle), 0));
        void onPartialResults(AndroidJavaObject bundle) => m_Queue.Enqueue(("partial", Words(bundle), 0));
        void onEvent(int type, AndroidJavaObject bundle) { }
        void onSegmentResults(AndroidJavaObject bundle) => m_Queue.Enqueue(("partial", Words(bundle), 0));
        void onEndOfSegmentedSession() { }
        void onLanguageDetection(AndroidJavaObject bundle) { }

        // Every guess the recognizer has, one after another, so the command is found in any of them.
        static string Words(AndroidJavaObject bundle)
        {
            if (bundle == null)
                return "";
            try
            {
                using var list = bundle.Call<AndroidJavaObject>("getStringArrayList", "results_recognition");
                if (list == null)
                    return "";
                int n = list.Call<int>("size");
                var sb = new StringBuilder();
                for (int i = 0; i < n; i++)
                    sb.Append(list.Call<string>("get", i)).Append(" . ");
                return sb.ToString();
            }
            catch (System.Exception)
            {
                return "";
            }
        }
    }
#endif
}
