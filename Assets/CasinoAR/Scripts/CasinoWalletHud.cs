using System.Globalization;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>The persistent balance and simulated top-up entry point for the casino.</summary>
    [DisallowMultipleComponent]
    public sealed class CasinoWalletHud : MonoBehaviour
    {
        static readonly Color Felt = new Color32(13, 39, 31, 245);
        static readonly Color Gold = new Color32(226, 191, 120, 255);
        static CasinoWalletHud s_Instance;

        CasinoWallet m_Wallet;
        RectTransform m_SafeArea;
        TextMeshProUGUI m_Balance;
        CasinoCreditTopUp m_TopUp;
        Rect m_LastSafeArea;
        Vector2Int m_LastScreenSize;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap() => EnsureExists();

        public static bool IsTopUpOpen => s_Instance && s_Instance.m_TopUp?.IsOpen == true;

        public static void OpenTopUp() => EnsureExists().m_TopUp.Open();

        public static CasinoWalletHud EnsureExists()
        {
            if (s_Instance)
                return s_Instance;

            var root = new GameObject("CasinoWalletHud", typeof(RectTransform), typeof(CasinoWalletHud));
            return root.GetComponent<CasinoWalletHud>();
        }

        void Awake()
        {
            if (s_Instance && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
            m_Wallet = CasinoWallet.Shared;
            BuildUi();
            UpdateSafeArea();
        }

        void OnEnable()
        {
            if (s_Instance != this)
                return;

            m_Wallet.CreditsChanged += RefreshBalance;
            RefreshBalance(m_Wallet.Credits);
        }

        void OnDisable()
        {
            if (m_Wallet != null)
                m_Wallet.CreditsChanged -= RefreshBalance;
            m_TopUp?.Close();
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        void Update()
        {
            if (m_LastScreenSize.x != Screen.width || m_LastScreenSize.y != Screen.height ||
                m_LastSafeArea != Screen.safeArea)
                UpdateSafeArea();
        }

        void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(660f, 600f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            m_SafeArea = Rect("SafeArea", transform);
            m_SafeArea.offsetMin = m_SafeArea.offsetMax = Vector2.zero;

            // The template's controls are at the top right and along the bottom edge.
            var panel = Rect("BalancePanel", m_SafeArea);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(16f, -16f);
            panel.sizeDelta = new Vector2(260f, 68f);
            var background = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
            background.color = Felt;
            var button = panel.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = background;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(OpenTopUp);
            var outline = panel.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, .65f);
            outline.effectDistance = new Vector2(1f, 1f);

            var textRect = Rect("Credits", panel);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 5f);
            textRect.offsetMax = new Vector2(-60f, -5f);
            m_Balance = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null)
                font = TMP_Settings.defaultFontAsset;
            if (font != null)
                m_Balance.font = font;
            m_Balance.color = Gold;
            m_Balance.fontSize = 28f;
            m_Balance.enableAutoSizing = true;
            m_Balance.fontSizeMin = 22f;
            m_Balance.fontSizeMax = 28f;
            m_Balance.alignment = TextAlignmentOptions.MidlineLeft;
            m_Balance.textWrappingMode = TextWrappingModes.NoWrap;
            m_Balance.overflowMode = TextOverflowModes.Ellipsis;
            m_Balance.raycastTarget = false;
            m_Balance.richText = true;

            var addRect = Rect("TopUpMark", panel);
            addRect.anchorMin = addRect.anchorMax = new Vector2(1f, .5f);
            addRect.anchoredPosition = new Vector2(-29f, 0f);
            addRect.sizeDelta = new Vector2(40f, 44f);
            var mark = addRect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font)
                mark.font = font;
            mark.text = "+";
            mark.color = Gold;
            mark.fontStyle = FontStyles.Bold;
            mark.fontSize = 36f;
            mark.alignment = TextAlignmentOptions.Center;
            mark.raycastTarget = false;

            m_TopUp = new CasinoCreditTopUp((RectTransform)transform, m_SafeArea, font, m_Wallet);
        }

        void RefreshBalance(int credits)
        {
            if (m_Balance != null)
            {
                string amount = credits.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
                m_Balance.text = "<size=60%>KREDITY</size>\n<b>" + amount + "</b>";
            }
        }

        void UpdateSafeArea()
        {
            if (m_SafeArea == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect safe = Screen.safeArea;
            m_LastSafeArea = safe;
            m_LastScreenSize = new Vector2Int(Screen.width, Screen.height);
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0f, 0f, Screen.width, Screen.height);

            m_SafeArea.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            m_SafeArea.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            m_SafeArea.offsetMin = m_SafeArea.offsetMax = Vector2.zero;
            m_TopUp?.SyncSafeArea();
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
