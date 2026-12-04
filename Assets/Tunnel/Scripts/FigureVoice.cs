using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Android;
using XRMultiplayer;

/// <summary>
/// Listens for spoken commands to the tunnel's figure, such as "figure high jump" or "figure broad jump", and has the
/// figure do the move for everyone (see <see cref="FigureMotionPlayer"/>). It listens silently and all the time while
/// there is a figure in the tunnel and the app is in front, with a small offline speech engine (Vosk, its English
/// model in StreamingAssets/Vosk/en-us) that only listens for the figure's commands. What is said never leaves the
/// headset, no network or account is needed, and nothing beeps. If the microphone isn't allowed or is switched off in
/// the headset's privacy settings, the TS Menu's Figure moves list (it opens with New figure) says so and its buttons
/// start the moves. Asks for the microphone permission when it first needs it (voice chat asks for the same one). In
/// the Editor nothing listens; tests pass words to <see cref="Heard"/> instead.
/// </summary>
public class FigureVoice : MonoBehaviour
{
#pragma warning disable 414 // (used only on the headset)
    [Tooltip("Folder of the speech model in StreamingAssets (it holds a uuid file; change the uuid when the model changes).")]
    [SerializeField] string m_ModelFolder = "Vosk/en-us";
#pragma warning restore 414

    const float k_SampleRate = 16000f;

    static FigureVoice s_Instance;

    /// <summary>The last thing heard (for tests and the log).</summary>
    public static string lastHeard { get; private set; } = "";

    /// <summary>Whether the speech engine is listening now.</summary>
    public static bool listening => s_Instance != null && s_Instance.m_Listening;

    /// <summary>Why it isn't listening, when it can't (no speech model, no microphone), or empty.</summary>
    public static string unavailable => s_Instance != null ? s_Instance.m_Unavailable : "";

    const string k_NoMicrophone = "no microphone permission";

    /// <summary>
    /// Whether the figure can't hear because the microphone isn't allowed or is switched off in the headset's privacy
    /// settings (Android then silences the recording).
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
    /// Words heard (from the speech engine, or a test): if they say "figure" and then one of a figure's moves, that
    /// move starts. Returns whether it was a command.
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
                    s_Instance.m_QuietUntil = Time.unscaledTime + 4f;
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

    /// <summary>
    /// The phrases the speech engine listens for, as a Vosk grammar: "figure" and each move's phrases that are made of
    /// ordinary words ("figure high jump", "figure broad jump"), plus "[unk]" for anything else, so other talk isn't
    /// forced into a command.
    /// </summary>
    public static string Grammar(IReadOnlyList<FigureMotion> motions)
    {
        var phrases = new List<string> { "figure" };
        if (motions != null)
            foreach (var motion in motions)
            {
                if (motion == null || motion.phrases == null)
                    continue;
                foreach (var phrase in motion.phrases)
                {
                    string p = Normalize(phrase);
                    if (p.Contains(" ") && !phrases.Contains("figure " + p))
                        phrases.Add("figure " + p);
                }
            }
        var sb = new StringBuilder("[");
        foreach (var p in phrases)
            sb.Append('"').Append(p).Append("\", ");
        sb.Append("\"[unk]\"]");
        return sb.ToString();
    }

    /// <summary>The words in one of Vosk's results, {"text" : "figure high jump"} or {"partial" : "figure high"}.</summary>
    public static string ResultWords(string json)
    {
        if (string.IsNullOrEmpty(json))
            return "";
        var m = Regex.Match(json, "\"(?:text|partial)\"\\s*:\\s*\"([^\"]*)\"");
        return m.Success ? m.Groups[1].Value.Replace("[unk]", "").Trim() : "";
    }

    float m_QuietUntil;
    bool m_Listening;
    bool m_Paused;
    string m_Unavailable = "";
    float m_NextTry;
    bool m_AskedPermission;

    // What the speech engine reports on Android's threads, handled here on Unity's.
    readonly ConcurrentQueue<(string kind, string text)> m_Events = new();

#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject m_Activity;
    volatile AndroidJavaObject m_LoadedModel; // set by the model's loader, on Android's main thread
    AndroidJavaObject m_Model;
    AndroidJavaObject m_Recognizer;
    AndroidJavaObject m_Service;
    Listener m_Listener;
    bool m_Loading;
    bool m_NoModel;
    float m_LoadStarted;
    float m_NextSilenceCheck;
#endif

    void Update()
    {
        while (m_Events.TryDequeue(out var e))
            OnEvent(e.kind, e.text);
#if UNITY_ANDROID && !UNITY_EDITOR
        bool wanted = !m_Paused && TunnelFigure.all.Count > 0 && !m_NoModel;
        if (!wanted)
        {
            if (m_Service != null)
                StopListening("no figure in the tunnel, or the app is in the background");
            return;
        }
        if (m_Service != null)
        {
            if (Time.unscaledTime >= m_NextSilenceCheck)
            {
                m_NextSilenceCheck = Time.unscaledTime + 2f;
                CheckSilenced();
            }
            return;
        }
        if (Time.unscaledTime < m_NextTry)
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
        if (m_Unavailable == k_NoMicrophone && m_AskedPermission)
            m_Unavailable = ""; // the permission was just given
        if (m_Model == null)
        {
            LoadModel();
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
        m_Model?.Call("close");
        m_Model = null;
#endif
        if (s_Instance == this)
            s_Instance = null;
    }

    void OnEvent(string kind, string text)
    {
        // What the speech engine sends after it has been stopped (its last words, or an error from closing) is ignored.
        if (!m_Listening && (kind == "partial" || kind == "result" || kind == "error"))
            return;
        switch (kind)
        {
            case "model":
#if UNITY_ANDROID && !UNITY_EDITOR
                m_Loading = false;
                m_Model = m_LoadedModel;
                Debug.Log($"[Voice] speech model ready in {Time.unscaledTime - m_LoadStarted:0.0} s");
#endif
                break;
            case "model failed":
#if UNITY_ANDROID && !UNITY_EDITOR
                m_Loading = false;
                m_NoModel = true;
#endif
                m_Unavailable = $"the speech model couldn't be loaded ({text})";
                Debug.LogWarning($"[Voice] can't listen: {m_Unavailable}. The TS Menu's Figure moves list (under New figure) starts the moves instead.");
                break;
            case "partial":
                Heard(ResultWords(text), "voice, partial");
                break;
            case "result":
            {
                string words = ResultWords(text);
                if (words.Length > 0 && !Heard(words, "voice"))
                    Debug.Log($"[Voice] heard \"{Normalize(words)}\" (not a command)");
                break;
            }
            case "error":
                Debug.LogWarning($"[Voice] the speech engine stopped: {text}; listening again in 5 s");
#if UNITY_ANDROID && !UNITY_EDITOR
                StopListening("an error");
                m_NextTry = Time.unscaledTime + 5f;
#endif
                break;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    void LoadModel()
    {
        if (m_Loading)
            return;
        m_Loading = true;
        m_LoadStarted = Time.unscaledTime;
        try
        {
            if (m_Activity == null)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                m_Activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            }
            Debug.Log($"[Voice] loading the speech model ({m_ModelFolder}; copied out of the app the first time)");
            using var storage = new AndroidJavaClass("org.vosk.android.StorageService");
            storage.CallStatic("unpack", m_Activity, m_ModelFolder, "vosk-model",
                new ModelCallback(this, false), new ModelCallback(this, true));
        }
        catch (System.Exception e)
        {
            m_Events.Enqueue(("model failed", e.Message));
        }
    }

    void StartListening()
    {
        try
        {
            string grammar = Grammar(FigureMotionPlayer.Chosen()?.motions);
            m_Recognizer = new AndroidJavaObject("org.vosk.Recognizer", m_Model, k_SampleRate, grammar);
            m_Service = new AndroidJavaObject("org.vosk.android.SpeechService", m_Recognizer, k_SampleRate);
            m_Listener ??= new Listener(m_Events);
            if (!m_Service.Call<bool>("startListening", m_Listener))
                throw new System.Exception("startListening said no");
            m_Listening = true;
            m_NextSilenceCheck = Time.unscaledTime + 1f;
            Debug.Log($"[Voice] listening silently for {grammar}");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Voice] couldn't start listening: {e.Message}; trying again in 10 s");
            StopListening("couldn't start");
            m_NextTry = Time.unscaledTime + 10f;
        }
    }

    /// <summary>
    /// Whether Android is silencing the recording (the microphone is switched off in the headset's privacy settings):
    /// then the Figure moves list says the microphone is off.
    /// </summary>
    void CheckSilenced()
    {
        try
        {
            using var recorder = m_Service.Get<AndroidJavaObject>("recorder");
            using var config = recorder?.Call<AndroidJavaObject>("getActiveRecordingConfiguration");
            bool silenced = config != null && config.Call<bool>("isClientSilenced");
            if (silenced && m_Unavailable != k_NoMicrophone)
            {
                m_Unavailable = k_NoMicrophone;
                Debug.Log("[Voice] the headset's microphone is off (the recording is silenced): the Figure moves list says so");
            }
            else if (!silenced && m_Unavailable == k_NoMicrophone)
            {
                m_Unavailable = "";
                Debug.Log("[Voice] the microphone is on again");
            }
        }
        catch (System.Exception e)
        {
            Debug.Log($"[Voice] couldn't check whether the microphone is silenced: {e.Message}");
            m_NextSilenceCheck = float.MaxValue;
        }
    }

    void StopListening(string why)
    {
        bool was = m_Service != null;
        m_Listening = false;
        // Stop Vosk's listening thread and wait for it to finish before releasing the microphone and the recognizer:
        // shutdown() alone only releases the microphone, and the thread still reading from it threw and closed the
        // app (removing the figure crashed it on the Quest 3 "yellow-dots" in 03.12.2026.3).
        try
        {
            m_Service?.Call<bool>("stop");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Voice] couldn't stop the listening thread: {e.Message}");
        }
        try
        {
            m_Service?.Call("shutdown");
        }
        catch (System.Exception) { }
        try
        {
            m_Recognizer?.Call("close");
        }
        catch (System.Exception) { }
        m_Service?.Dispose();
        m_Recognizer?.Dispose();
        m_Service = null;
        m_Recognizer = null;
        if (was)
            Debug.Log($"[Voice] stopped listening: {why}");
    }

    // Vosk's StorageService.Callback, called on Android's main thread when the model is loaded or couldn't be.
    class ModelCallback : AndroidJavaProxy
    {
        readonly FigureVoice m_Owner;
        readonly bool m_Failure;

        public ModelCallback(FigureVoice owner, bool failure) : base("org.vosk.android.StorageService$Callback")
        {
            m_Owner = owner;
            m_Failure = failure;
        }

        void onComplete(AndroidJavaObject result)
        {
            if (m_Failure)
            {
                string message = "";
                try
                {
                    message = result?.Call<string>("toString") ?? "";
                }
                catch (System.Exception) { }
                m_Owner.m_Events.Enqueue(("model failed", message));
                return;
            }
            m_Owner.m_LoadedModel = result;
            m_Owner.m_Events.Enqueue(("model", ""));
        }
    }

    // Vosk's RecognitionListener, called on Android's main thread: it only queues what it hears.
    class Listener : AndroidJavaProxy
    {
        readonly ConcurrentQueue<(string kind, string text)> m_Queue;

        public Listener(ConcurrentQueue<(string, string)> queue) : base("org.vosk.android.RecognitionListener") => m_Queue = queue;

        void onPartialResult(string hypothesis) => m_Queue.Enqueue(("partial", hypothesis));
        void onResult(string hypothesis) => m_Queue.Enqueue(("result", hypothesis));
        void onFinalResult(string hypothesis) => m_Queue.Enqueue(("result", hypothesis));
        void onTimeout() { }

        void onError(AndroidJavaObject exception)
        {
            string message = "";
            try
            {
                message = exception?.Call<string>("toString") ?? "";
            }
            catch (System.Exception) { }
            m_Queue.Enqueue(("error", message));
        }
    }
#endif
}
