using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Templates.MRTTabletopAssets;

/// <summary>
/// Checks the browser's Read QR code button (see <see cref="BrowserQrButton"/>) in the open scene, without a camera:
/// which codes count as web addresses; then, on a new browser panel, pressing the button with a pretend code
/// (<see cref="BrowserQrButton.editorCode"/>) shows "Looking for a QR code", and when the code is "seen" the panel opens
/// its address through the shared navigation (<see cref="BrowserSync.LoadUrl"/>; when hosting, this player becomes
/// the panel's driver) in place of the pages before it (forgotten once it has loaded, unlike a page opened another
/// way); a code that isn't an address is shown and not opened; pressing again cancels; with no code
/// the Editor says the headset's cameras are needed. Runs from Tunnel > Browser > Test Read QR code (in Play mode,
/// SampleScene; not connected, or with this Editor hosting a session) and logs PASS or FAIL with the tag [QR].
/// </summary>
static class BrowserQrEditorTests
{
    const BindingFlags k_Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>The last result, for whoever ran it from a script.</summary>
    public static string lastReport { get; private set; } = "";

    public static bool running { get; private set; }

    [MenuItem("Tunnel/Browser/Test Read QR code (in Play mode)")]
    public static string Test()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[QR] enter Play mode in SampleScene first, then run Tunnel > Browser > Test Read QR code");
            return "needs Play mode";
        }
        if (running)
            return "already running";
        running = true;
        lastReport = "running";
        TunnelSaveState.Run(Run());
        return "started: watch the log for [QR] PASS or FAIL";
    }

    static IEnumerator Run()
    {
        bool shared = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
        var report = new StringBuilder($"[QR] browser Read QR code test ({(shared ? "shared: this Editor is the host" : "not connected")})\n");
        int failures = 0;
        void Check(bool ok, string what)
        {
            report.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok)
                failures++;
        }

        GameObject panel = null;
        string previousCode = BrowserQrButton.editorCode;
        var body = Body(Check, shared, go => panel = go);
        while (true)
        {
            bool more;
            try
            {
                more = body.MoveNext();
            }
            catch (System.Exception e)
            {
                Check(false, $"the test stopped: {e}");
                more = false;
            }
            if (!more)
                break;
            yield return body.Current;
        }
        BrowserQrButton.editorCode = previousCode;
        if (panel != null)
        {
            if (panel.TryGetComponent(out Unity.Netcode.NetworkObject networkObject) && networkObject.IsSpawned)
                networkObject.Despawn(true);
            else
                Object.Destroy(panel);
        }
        report.Insert(0, failures == 0 ? "PASS " : $"FAIL ({failures}) ");
        lastReport = report.ToString();
        if (failures == 0)
            Debug.Log(lastReport);
        else
            Debug.LogError(lastReport);
        running = false;
    }

    static IEnumerator Body(System.Action<bool, string> Check, bool shared, System.Action<GameObject> made)
    {
        // Which codes are web addresses.
        (string code, string url)[] cases =
        {
            ("https://www.rcsb.org/structure/1HSG", "https://www.rcsb.org/structure/1HSG"),
            ("  http://example.com/a?b=1#c \n", "http://example.com/a?b=1#c"),
            ("HTTPS://SCRIPPS.EDU", "HTTPS://SCRIPPS.EDU"),
            ("www.rcsb.org", "https://www.rcsb.org"),
            ("rcsb.org/structure/1HSG", "https://rcsb.org/structure/1HSG"),
            ("localhost:8080/page", null),
            ("mailto:someone@example.com", null),
            ("tel:+18585551234", null),
            ("javascript:alert(1)", null),
            ("file:///sdcard/a.html", null),
            ("ftp://example.com/x", null),
            ("WIFI:S:Lab;T:WPA;P:secret;;", null),
            ("TheTunnel floor code", null),
            ("just some words", null),
            ("", null),
        };
        foreach (var (code, url) in cases)
        {
            bool ok = BrowserQrButton.TryGetWebAddress(code, out string got);
            Check(ok == (url != null) && got == url, $"\"{code.Trim()}\" -> {(ok ? got : "not a web address")}");
        }

        // A new browser panel in the first segment.
        var segments = TunnelSaveState.Segments();
        var segment = segments.Count > 0 ? segments[0].GetComponentInParent<TunnelSegmentLink>().GetComponentInChildren<TunnelSegmentActions>(true) : null;
        Check(segment != null, "the scene has a tunnel segment");
        if (segment == null)
            yield break;
        var before = Object.FindObjectsByType<BrowserPanel>(FindObjectsSortMode.None).ToList();
        var head = segments[0].transform;
        typeof(TunnelSegmentActions).GetMethod("SpawnPanel", k_Flags).Invoke(segment, new object[] { false, head.position + Vector3.up * 1.6f, head.right });
        var browserPanel = Object.FindObjectsByType<BrowserPanel>(FindObjectsSortMode.None).FirstOrDefault(p => !before.Contains(p));
        Check(browserPanel != null, "a new browser panel");
        if (browserPanel == null)
            yield break;
        made(browserPanel.gameObject);
        yield return null;
        yield return null;

        var reader = browserPanel.GetComponentInChildren<BrowserQrButton>(true);
        var sync = browserPanel.GetComponentInChildren<BrowserSync>(true);
        Check(reader != null && sync != null, "the panel has a Read QR code button and shared navigation");
        if (reader == null || sync == null)
            yield break;
        var button = reader.GetComponent<Button>();
        var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
        var statusText = (TMPro.TMP_Text)typeof(BrowserQrButton).GetField("m_StatusText", k_Flags).GetValue(reader);
        var statusPanel = (GameObject)typeof(BrowserQrButton).GetField("m_StatusPanel", k_Flags).GetValue(reader);
        Check(button.transform.parent.name == "Address Bar" && label.text == "Read QR code", $"the button is on the browser's bar, labelled \"{label.text}\"");
        Check(sync.IsSpawned == shared, $"the panel is {(sync.IsSpawned ? "shared" : "local")}");

        // A web address: looking, then opened through the shared navigation.
        const string address = "https://www.rcsb.org/structure/1HSG";
        BrowserQrButton.editorCode = address;
        button.onClick.Invoke();
        Check(reader.isScanning && reader.status.StartsWith("Looking for a QR code") && statusPanel.activeSelf && statusText.text == reader.status,
            $"pressed: scanning, the status line says \"{reader.status}\", the button says \"{label.text}\"");
        Check(label.text == "Cancel QR", "the button now cancels");
        float until = Time.unscaledTime + 5f;
        while (reader.isScanning && Time.unscaledTime < until)
            yield return null;
        Check(!reader.isScanning && sync.lastLoadedUrl == address, $"found the code and opened {sync.lastLoadedUrl}");
        Check(reader.status.StartsWith("Opening") && label.text == "Read QR code", $"status \"{reader.status}\", button back to \"{label.text}\"");

        // The code's page replaces the ones before it: once it has loaded, the earlier pages are forgotten.
        Check(sync.replacing == address, $"waiting for {sync.replacing} to load, to forget the pages before it");
        int cleared = sync.historyCleared;
        var finished = typeof(BrowserSync).GetMethod("OnPageFinished", k_Flags);
        finished.Invoke(sync, new object[] { address });
        Check(sync.replacing == null && sync.historyCleared == cleared + 1, "the code's page loaded: the pages before it are forgotten");
        finished.Invoke(sync, new object[] { "https://www.rcsb.org/" });
        Check(sync.historyCleared == cleared + 1, "a later page (a link followed) doesn't forget anything");
        sync.LoadUrl("https://www.rcsb.org/");
        Check(sync.replacing == null, "a page opened another way (address bar, saved pages) keeps the pages before it");
        sync.LoadUrl(address);
        if (shared)
        {
            yield return null;
            yield return null;
            Check(sync.isDriver, "this player is the panel's driver, so the others follow its page");
        }

        // Not a web address: shown, not opened.
        BrowserQrButton.editorCode = "Lab 3 Wi-Fi: ask at the desk";
        button.onClick.Invoke();
        until = Time.unscaledTime + 5f;
        while (reader.isScanning && Time.unscaledTime < until)
            yield return null;
        Check(sync.lastLoadedUrl == address && reader.lastAddress == null && reader.status.Contains("Lab 3 Wi-Fi: ask at the desk") && reader.status.Contains("not a web address"),
            $"a code with plain text is shown, not opened: \"{reader.status}\"");

        // Cancel: pressing again stops looking, nothing opened.
        BrowserQrButton.editorCode = "https://example.com/should-not-open";
        button.onClick.Invoke();
        yield return null;
        button.onClick.Invoke();
        until = Time.unscaledTime + 3f;
        while (reader.isScanning && Time.unscaledTime < until)
            yield return null;
        Check(!reader.isScanning && sync.lastLoadedUrl == address && reader.status.StartsWith("Stopped"), $"cancelled: \"{reader.status}\", still on {sync.lastLoadedUrl}");

        // No pretend code: the Editor has no cameras.
        BrowserQrButton.editorCode = null;
        button.onClick.Invoke();
        yield return null;
        Check(!reader.isScanning && reader.status.Contains("headset's cameras") && label.text == "Read QR code", $"no cameras in the Editor: \"{reader.status}\"");
    }
}
