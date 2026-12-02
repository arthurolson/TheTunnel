using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TLab.WebView;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The browser panel's "Read QR code" button. The player presses it and looks at a QR code, printed on paper or shown
/// on a phone; the headset reads it through its passthrough cameras and, when the code holds a web address, the
/// browser goes there for everyone (the same shared path as choosing a saved page, see <see cref="BrowserSync"/>), in
/// place of what it showed: once the code's page has loaded, Back has nothing earlier to go to, so a run of codes shows
/// one page at a time. A line above the bar says what is happening ("Looking for a QR code..."); pressing the button again cancels, and
/// it gives up after a short while. A code that isn't a web address is shown and not opened. Only http and https
/// addresses are opened; a bare address such as "www.rcsb.org" or "rcsb.org/structure/1HSG" gets https:// in front.
/// The scan runs only on the headset of the player who pressed the button. It borrows the cameras and the QR decoder
/// the floor QR alignment uses (<see cref="StereoPassthroughCamera"/>, <see cref="QrFloorScanner.DecodeImage"/>):
/// AR marker tracking pauses meanwhile and resumes after; while the real marker or the floor alignment has the
/// cameras, it says so and doesn't scan. Logs are tagged [QR].
/// </summary>
public class BrowserQrButton : MonoBehaviour
{
    const string k_Owner = "browser's QR reader";
    const string k_ButtonText = "Read QR code";
    const string k_CancelText = "Cancel QR";
    const int k_MaxUrlLength = 2048;

    [SerializeField]
    [Tooltip("Opens the address for every player.")]
    BrowserSync m_Sync;

    [SerializeField]
    [Tooltip("Used to open the address when there's no BrowserSync.")]
    BrowserContainer m_Container;

    [SerializeField]
    Button m_Button;

    [SerializeField]
    TMP_Text m_Label;

    [SerializeField]
    [Tooltip("The line above the bar that says what the reader is doing (shown only while it has something to say).")]
    GameObject m_StatusPanel;

    [SerializeField]
    TMP_Text m_StatusText;

    [SerializeField]
    [Tooltip("Give up looking after this many seconds.")]
    float m_Timeout = 20f;

    [SerializeField]
    [Tooltip("How long a result stays on the status line (seconds).")]
    float m_MessageTime = 8f;

    // An address: optional www., dotted names, a top-level domain of letters, an optional port and path.
    static readonly Regex k_BareAddress = new(
        @"^(www\.)?([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,24}(:\d{1,5})?([/?#]\S*)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// For the Editor, which has no passthrough cameras: when set, a scan "sees" a QR code holding this text after a
    /// second, so the button, its status line and the navigation can be tried without a headset. Unused on Android.
    /// </summary>
    public static string editorCode;

    Coroutine m_Scan;
    bool m_Scanning;
    bool m_Cancel;
    bool m_ResumeTracking;
    bool m_CameraOpen;
    float m_HideStatusAt = float.PositiveInfinity;

    /// <summary>The reader is looking for a code right now.</summary>
    public bool isScanning => m_Scanning;

    /// <summary>What the status line says (empty when it's hidden).</summary>
    public string status { get; private set; } = "";

    /// <summary>The web address the last code was read as (null if it held something else).</summary>
    public string lastAddress { get; private set; }

    void Awake()
    {
        if (m_Button != null)
            m_Button.onClick.AddListener(Press);
        SetLabel(k_ButtonText);
        SetStatus("");
    }

    void OnDisable()
    {
        // The panel was closed or hidden mid-scan: the cameras go back and AR marker tracking resumes.
        if (m_Scanning)
        {
            if (m_Scan != null)
                StopCoroutine(m_Scan);
            m_Scan = null;
            m_Scanning = false;
            ReleaseCameras();
            Log("scan stopped: the panel was closed");
        }
        SetLabel(k_ButtonText);
        SetStatus("");
    }

    void Update()
    {
        if (!m_Scanning && Time.unscaledTime >= m_HideStatusAt)
            SetStatus("");
    }

    /// <summary>The button: starts looking for a QR code, or cancels the look that's going on.</summary>
    public void Press()
    {
        if (m_Scanning)
        {
            m_Cancel = true;
            Log("cancel pressed");
            return;
        }

        m_Cancel = false;
        m_Scanning = true;
        var scan = StartCoroutine(Scan());
        m_Scan = m_Scanning ? scan : null; // it may already have finished (no cameras)
    }

    /// <summary>
    /// What a code read means for the browser: opens its web address for everyone, or shows what it says when it isn't
    /// one. Called when the cameras read a code (and by the Editor tests).
    /// </summary>
    public void OnCodeRead(string text)
    {
        if (TryGetWebAddress(text, out string url))
        {
            lastAddress = url;
            Log($"code read: opening {url} ({(m_Sync != null && m_Sync.IsSpawned ? "for everyone" : "not connected")})");
            ShowResult("Opening " + Shorten(url, 90));
            if (m_Sync != null)
                m_Sync.LoadUrl(url, replace: true);
            else if (m_Container != null && m_Container.browser != null)
                m_Container.browser.LoadUrl(url);
        }
        else
        {
            lastAddress = null;
            Log($"code read, not a web address: \"{text}\"");
            ShowResult($"The code says \"{Shorten(OneLine(text), 70)}\": not a web address, so not opened.");
        }
    }

    /// <summary>
    /// The web address a QR code's text stands for, if it is one: an http or https address as it is, or a bare
    /// address ("www.rcsb.org", "rcsb.org/structure/1HSG") with https:// in front. Anything else (mailto:, tel:, Wi-Fi
    /// codes, plain text, other kinds of link) isn't.
    /// </summary>
    public static bool TryGetWebAddress(string text, out string url)
    {
        url = null;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        string t = text.Trim();
        if (t.Length > k_MaxUrlLength)
            return false;
        foreach (char c in t)
            if (char.IsWhiteSpace(c) || char.IsControl(c))
                return false;

        if (t.IndexOf("://", StringComparison.Ordinal) < 0 && k_BareAddress.IsMatch(t))
            t = "https://" + t;

        if (!Uri.TryCreate(t, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;
        url = t;
        return true;
    }

    IEnumerator Scan()
    {
        SetLabel(k_CancelText);
        SetStatus("Looking for a QR code... hold it about 30 cm in front of you.");
        Log("scan started");
        string failure = null;
        string found = null;

        if (Application.platform != RuntimePlatform.Android)
        {
            // The Editor: a pretend code, or say why there's nothing to see.
            if (editorCode == null)
                failure = "Reading QR codes needs the headset's cameras.";
            else
            {
                float seen = Time.unscaledTime + 1f;
                while (!m_Cancel && Time.unscaledTime < seen)
                    yield return null;
                if (!m_Cancel)
                    found = editorCode;
            }
            Finish(found, failure);
            yield break;
        }

        // Who else might have the cameras.
        var floor = FindAnyObjectByType<QrFloorScanner>();
        var realMarker = RealMarkerTracker.instance;
        if (floor != null && floor.isScanning)
            failure = "The cameras are busy aligning to the floor QR code; try again when that's done.";
        else if (realMarker != null && realMarker.stage != RealMarkerTracker.Stage.Off)
            failure = "The cameras are in use by the real marker; turn it off first.";
        if (failure != null)
        {
            Finish(null, failure);
            yield break;
        }

        // AR marker tracking gives the cameras up while the code is read, and gets them back after.
        var tracker = ArMarkerTracker.instance;
        m_ResumeTracking = tracker != null && tracker.active;
        if (m_ResumeTracking)
        {
            Log("pausing AR marker tracking while reading a QR code");
            tracker.End();
        }

        var camera = StereoPassthroughCamera.Get();
        float wait = Time.unscaledTime + 3f;
        while (camera.owner != null && Time.unscaledTime < wait && !m_Cancel)
            yield return null;
        if (!m_Cancel)
        {
            m_CameraOpen = true;
            yield return camera.Open(k_Owner, s => SetStatus(s), Log);
        }
        if (m_Cancel)
        {
            Finish(null, null);
            yield break;
        }
        if (!camera.isOpen)
        {
            Log("cameras didn't open: " + camera.error);
            Finish(null, camera.error ?? "The cameras didn't start.");
            yield break;
        }

        SetStatus("Looking for a QR code... hold it about 30 cm in front of you.");
        var left = new byte[camera.leftModel.width * camera.leftModel.height];
        var right = new byte[camera.rightModel.width * camera.rightModel.height];
        float deadline = Time.unscaledTime + m_Timeout;
        int pairs = 0;
        while (!m_Cancel && found == null && Time.unscaledTime < deadline)
        {
            if (camera.TryAcquire(true, left, right, out _) != StereoPassthroughCamera.Result.New)
            {
                yield return null;
                continue;
            }
            pairs++;
            var lm = camera.leftModel;
            var rm = camera.rightModel;
            var taskL = Task.Run(() => QrFloorScanner.DecodeImage(left, lm.width, lm.height, out string text, out _) ? text : null);
            var taskR = Task.Run(() => QrFloorScanner.DecodeImage(right, rm.width, rm.height, out string text, out _) ? text : null);
            while (!taskL.IsCompleted || !taskR.IsCompleted)
                yield return null;
            found = taskL.Result ?? taskR.Result;
            if (pairs == 1 || pairs % 30 == 0)
                Log($"pair {pairs} ({lm.width}x{lm.height}): {(found != null ? "code" : "no code yet")}");
        }
        Log($"looked at {pairs} image pairs: {(found != null ? "found a code" : m_Cancel ? "cancelled" : "no code")}");
        Finish(found, found == null && !m_Cancel ? "No QR code seen. Hold it closer and steady, in good light, and try again." : null);
    }

    void Finish(string found, string failure)
    {
        ReleaseCameras();
        m_Scan = null;
        m_Scanning = false;
        SetLabel(k_ButtonText);
        if (found != null)
            OnCodeRead(found);
        else if (failure != null)
        {
            Log("scan failed: " + failure);
            ShowResult(failure);
        }
        else
        {
            Log("scan cancelled");
            ShowResult("Stopped looking for a QR code.");
        }
    }

    void ReleaseCameras()
    {
        if (m_CameraOpen)
        {
            StereoPassthroughCamera.Get().Close(k_Owner);
            m_CameraOpen = false;
        }
        if (m_ResumeTracking)
        {
            m_ResumeTracking = false;
            Log("resuming AR marker tracking");
            ArMarkerTracker.Get().Begin();
        }
    }

    void ShowResult(string text)
    {
        SetStatus(text);
        m_HideStatusAt = Time.unscaledTime + m_MessageTime;
    }

    void SetStatus(string text)
    {
        status = text ?? "";
        m_HideStatusAt = float.PositiveInfinity;
        if (m_StatusText != null)
            m_StatusText.text = status;
        if (m_StatusPanel != null)
            m_StatusPanel.SetActive(status.Length > 0);
    }

    void SetLabel(string text)
    {
        if (m_Label != null)
            m_Label.text = text;
    }

    static string OneLine(string text) => text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');

    static string Shorten(string text, int max) => text.Length > max ? text.Substring(0, max - 3) + "..." : text;

    static void Log(string message) => Debug.Log("[QR] browser: " + message);
}
