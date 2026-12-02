using TLab.WebView;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Shares a browser panel between players. Every headset runs its own copy of the page; whatever one player does
/// (taps, drags, scrolling, typing, going back, opening a page) is applied to their copy at once and repeated on
/// everyone else's copy, so all players see the same thing.
/// The player who last used the panel is its "driver": their headset reports its page address and scroll position,
/// and the other copies catch up if they drift (a slow page load, a late joiner). The Sync button makes everyone
/// reload the driver's page straight away. The page's videos are kept playing together by
/// <see cref="BrowserVideoSync"/>, which follows the same driver. Works locally when not connected.
/// </summary>
public class BrowserSync : NetworkBehaviour
{
    const int k_ActionDown = 0;
    const int k_ActionUp = 1;
    const int k_ActionDrag = 2;
    const ulong k_NoDriver = ulong.MaxValue;

    [SerializeField]
    BrowserContainer m_Container;

    [SerializeField]
    [Tooltip("How often the driver reports its page, and the others check theirs (seconds).")]
    float m_CheckInterval = 0.5f;

    [SerializeField]
    [Tooltip("How long a copy may show a different page before it loads the driver's (seconds). Repeated clicks " +
        "usually navigate every copy by themselves, so this only catches the ones that didn't.")]
    float m_UrlCatchUpDelay = 2f;

    [SerializeField]
    [Tooltip("Scroll difference (page pixels) that a copy corrects to the driver's.")]
    int m_ScrollTolerance = 40;

    [SerializeField]
    [Tooltip("How long a copy may be scrolled differently before it is corrected (seconds).")]
    float m_ScrollCatchUpDelay = 1f;

    readonly NetworkVariable<ulong> m_Driver = new(k_NoDriver, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<FixedString4096Bytes> m_Url = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    readonly NetworkVariable<Vector2Int> m_Scroll = new(Vector2Int.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    long m_LocalDownTime;
    long m_RemoteDownTime;
    float m_NextCheck;
    string m_ReportedUrl;
    Vector2Int m_ReportedScroll;
    float m_UrlMismatchSince = -1f;
    float m_ScrollMismatchSince = -1f;

    float m_LastLocalInteraction = float.NegativeInfinity;

    Browser browser => m_Container != null ? m_Container.browser : null;

    /// <summary>
    /// This headset's page is the one the others follow: it was the last to use the panel (until someone uses it,
    /// the host's). Always true when not connected.
    /// </summary>
    public bool isDriver => !IsSpawned || IsDriverId(NetworkManager.LocalClientId);

    /// <summary>
    /// This player used the panel within the last <paramref name="seconds"/>, so they are, or are about to be, the
    /// driver (their claim may still be on its way to the host).
    /// </summary>
    public bool UsedRecently(float seconds) => Time.unscaledTime - m_LastLocalInteraction < seconds;

    /// <summary>
    /// The page the panel shows: this headset's copy's address, else the driver's last report, else the page it opened
    /// on (kept in a saved state, see <see cref="TunnelSavedState"/>).
    /// </summary>
    public string currentUrl
    {
        get
        {
            string url = browser != null ? browser.GetUrl() : null;
            if (!string.IsNullOrEmpty(url))
                return url;
            if (IsSpawned && m_Url.Value.Length > 0)
                return m_Url.Value.ToString();
            return browser != null ? browser.url : "";
        }
    }

    /// <summary>Whether the given player is the driver, as the host sees it.</summary>
    public bool IsDriverId(ulong clientId) =>
        m_Driver.Value == clientId || (m_Driver.Value == k_NoDriver && clientId == NetworkManager.ServerClientId);

    #region Local actions (applied here and repeated on the other copies)

    /// <summary>A touch at a page position given as fractions of the view (0-1, origin top-left).</summary>
    public void Touch(Vector2 normalized, int action)
    {
        MarkInteraction();
        ApplyTouch(normalized, action, ref m_LocalDownTime);
        if (IsSpawned)
            TouchRpc(normalized, action);
    }

    public void ScrollBy(int x, int y)
    {
        MarkInteraction();
        browser?.ScrollBy(x, y);
        if (IsSpawned)
            ScrollByRpc(x, y);
    }

    public void TypeCharacter(char character)
    {
        MarkInteraction();
        browser?.KeyEvent(character);
        if (IsSpawned)
            TypeCharacterRpc(character);
    }

    /// <summary>An Android key code, e.g. 67 for backspace.</summary>
    public void PressKey(int keyCode)
    {
        MarkInteraction();
        browser?.KeyEvent(keyCode);
        if (IsSpawned)
            PressKeyRpc(keyCode);
    }

    /// <summary>
    /// The last address opened on this panel through <see cref="LoadUrl"/>, by this player or another (for the logs
    /// and the Editor tests, where the page itself doesn't load).
    /// </summary>
    public string lastLoadedUrl { get; private set; }

    /// <summary>
    /// Opens an address on this panel for every player (just here when not connected). With
    /// <paramref name="replace"/>, the new page takes the place of the ones before it: once it has loaded, Back has
    /// nothing earlier to go to, on every headset (a QR code opens its page like this, so a run of codes doesn't pile up
    /// behind each other).
    /// </summary>
    public void LoadUrl(string url, bool replace = false)
    {
        if (string.IsNullOrEmpty(url))
            return;
        MarkInteraction();
        Open(url, replace);
        if (IsSpawned)
            LoadUrlRpc(url, replace);
    }

    /// <summary>
    /// Waiting to forget the pages before this one, once it has loaded (see <see cref="LoadUrl"/>); null when not.
    /// </summary>
    public string replacing => m_Replacing;

    /// <summary>How many times the panel's earlier pages have been forgotten this way, on this headset (for the tests).</summary>
    public int historyCleared { get; private set; }

    string m_Replacing;
    string m_ReplacingFrom;
    float m_ReplacingUntil;
    Browser m_ListeningTo;

    void Open(string url, bool replace)
    {
        lastLoadedUrl = url;
        if (replace)
        {
            Listen();
            m_Replacing = url;
            m_ReplacingFrom = browser != null ? browser.GetUrl() : null;
            m_ReplacingUntil = Time.unscaledTime + 30f;
        }
        else
            m_Replacing = null;
        browser?.LoadUrl(url);
    }

    void Listen()
    {
        var b = browser;
        if (b == null || b == m_ListeningTo || b.eventCallback == null || b.eventCallback.onPageFinish == null)
            return;
        b.eventCallback.onPageFinish.AddListener(OnPageFinished);
        m_ListeningTo = b;
    }

    /// <summary>
    /// A page finished loading: if it's the one that replaces the pages before it, they are forgotten now (Android's
    /// WebView keeps the page that is showing and drops the rest; doing it before the new page arrives would keep the
    /// old one). A late finish of the page that was showing before doesn't count.
    /// </summary>
    internal void OnPageFinished(string url)
    {
        if (m_Replacing == null || string.IsNullOrEmpty(url) || url.StartsWith("about:") || url.StartsWith("data:"))
            return;
        if (Time.unscaledTime > m_ReplacingUntil)
        {
            Debug.Log($"[BrowserSync] {name}: {m_Replacing} didn't finish loading in time; the earlier pages are kept");
            m_Replacing = null;
            return;
        }
        if (!SameUrl(url, m_Replacing) && !string.IsNullOrEmpty(m_ReplacingFrom) && SameUrl(url, m_ReplacingFrom))
            return; // the old page finishing late
        Debug.Log($"[BrowserSync] {name}: {url} loaded; forgetting the pages before it (Back has nothing earlier)");
        m_Replacing = null;
        historyCleared++;
        // The panel's browser is Android's WebView (only it can forget pages), and only on the headset is it real.
        if (Application.platform == RuntimePlatform.Android && browser is WebView webView)
            webView.ClearHistory();
    }

    public void GoBack()
    {
        MarkInteraction();
        browser?.GoBack();
        if (IsSpawned)
            GoBackRpc();
    }

    /// <summary>Everyone reloads the driver's page now (for when a page's state has drifted apart).</summary>
    public void SyncNow()
    {
        if (IsSpawned)
            SyncNowRpc();
    }

    /// <summary>
    /// This player is using the panel, so their page is the one the others follow. Called by every local action,
    /// and by things that change the page without going through here (typing an address, tapping the address bar).
    /// </summary>
    public void MarkInteraction()
    {
        m_LastLocalInteraction = Time.unscaledTime;
        if (IsSpawned && m_Driver.Value != NetworkManager.LocalClientId)
            ClaimDriverRpc();
    }

    #endregion

    #region Repeating actions on the other copies

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void TouchRpc(Vector2 normalized, int action) => ApplyTouch(normalized, action, ref m_RemoteDownTime);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void ScrollByRpc(int x, int y) => browser?.ScrollBy(x, y);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void TypeCharacterRpc(char character) => browser?.KeyEvent(character);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void PressKeyRpc(int keyCode) => browser?.KeyEvent(keyCode);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void LoadUrlRpc(string url, bool replace) => Open(url, replace);

    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    void GoBackRpc() => browser?.GoBack();

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void SyncNowRpc()
    {
        if (isDriver || browser == null)
            return;
        string url = m_Url.Value.ToString();
        if (!string.IsNullOrEmpty(url))
            browser.LoadUrl(url);
        m_UrlMismatchSince = m_ScrollMismatchSince = -1f;
    }

    void ApplyTouch(Vector2 normalized, int action, ref long downTime)
    {
        if (browser == null)
            return;
        Vector2Int view = browser.viewSize;
        int x = Mathf.RoundToInt(Mathf.Clamp01(normalized.x) * view.x);
        int y = Mathf.RoundToInt(Mathf.Clamp01(normalized.y) * view.y);
        long result = browser.TouchEvent(x, y, action, downTime);
        if (action == k_ActionDown)
            downTime = result;
    }

    #endregion

    #region Keeping the copies on the same page

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ClaimDriverRpc(RpcParams rpcParams = default) => m_Driver.Value = rpcParams.Receive.SenderClientId;

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ReportUrlRpc(string url, RpcParams rpcParams = default)
    {
        if (IsDriverId(rpcParams.Receive.SenderClientId))
            m_Url.Value = new FixedString4096Bytes(url);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void ReportScrollRpc(Vector2Int scroll, RpcParams rpcParams = default)
    {
        if (IsDriverId(rpcParams.Receive.SenderClientId))
            m_Scroll.Value = scroll;
    }

    void Update()
    {
        if (!IsSpawned || browser == null || Time.unscaledTime < m_NextCheck)
            return;
        m_NextCheck = Time.unscaledTime + m_CheckInterval;

        string url = browser.GetUrl();
        if (string.IsNullOrEmpty(url))
            return; // still starting up or loading

        var scroll = new Vector2Int(browser.GetScrollX(), browser.GetScrollY());
        if (isDriver)
            Report(url, scroll);
        else
            CatchUp(url, scroll);
    }

    void Report(string url, Vector2Int scroll)
    {
        if (url != m_ReportedUrl && System.Text.Encoding.UTF8.GetByteCount(url) <= FixedString4096Bytes.UTF8MaxLengthInBytes)
        {
            m_ReportedUrl = url;
            ReportUrlRpc(url);
        }

        if ((scroll - m_ReportedScroll).sqrMagnitude > 16)
        {
            m_ReportedScroll = scroll;
            ReportScrollRpc(scroll);
        }
    }

    void CatchUp(string url, Vector2Int scroll)
    {
        m_ReportedUrl = null; // report afresh if this player becomes the driver
        string target = m_Url.Value.ToString();
        if (string.IsNullOrEmpty(target))
            return;

        if (!SameUrl(url, target))
        {
            m_ScrollMismatchSince = -1f;
            if (m_UrlMismatchSince < 0f)
                m_UrlMismatchSince = Time.unscaledTime;
            else if (Time.unscaledTime - m_UrlMismatchSince >= m_UrlCatchUpDelay)
            {
                Debug.Log($"[BrowserSync] {name}: catching up to {target}");
                browser.LoadUrl(target);
                m_UrlMismatchSince = -1f;
            }

            return;
        }

        m_UrlMismatchSince = -1f;
        Vector2Int targetScroll = m_Scroll.Value;
        if (Mathf.Abs(scroll.x - targetScroll.x) <= m_ScrollTolerance && Mathf.Abs(scroll.y - targetScroll.y) <= m_ScrollTolerance)
        {
            m_ScrollMismatchSince = -1f;
            return;
        }

        if (m_ScrollMismatchSince < 0f)
            m_ScrollMismatchSince = Time.unscaledTime;
        else if (Time.unscaledTime - m_ScrollMismatchSince >= m_ScrollCatchUpDelay)
        {
            browser.ScrollTo(targetScroll.x, targetScroll.y);
            m_ScrollMismatchSince = -1f;
        }
    }

    static bool SameUrl(string a, string b) => a.TrimEnd('/') == b.TrimEnd('/');

    public override void OnDestroy()
    {
        if (m_ListeningTo != null && m_ListeningTo.eventCallback != null && m_ListeningTo.eventCallback.onPageFinish != null)
            m_ListeningTo.eventCallback.onPageFinish.RemoveListener(OnPageFinished);
        base.OnDestroy();
    }

    #endregion
}
