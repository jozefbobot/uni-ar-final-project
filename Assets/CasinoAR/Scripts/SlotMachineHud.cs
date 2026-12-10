using System;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>Physical controls on the cabinet deck and a status strip under the reels.</summary>
    public sealed class SlotMachineHud : IDisposable
    {
        public static readonly Vector3 DeckCenter = new(0f, 1.038f, .357f);

        static readonly Color Ink = new Color32(17, 18, 29, 255);
        static readonly Color Frame = new Color32(161, 123, 68, 255);
        static readonly Color Gold = new Color32(246, 208, 124, 255);
        static readonly Color Ivory = new Color32(255, 244, 224, 255);
        static readonly Color Teal = new Color32(35, 101, 98, 255);
        static readonly Color Red = new Color32(164, 36, 63, 255);
        static readonly Color Green = new Color32(172, 240, 179, 255);
        static readonly Color HandMint = new Color32(132, 255, 228, 255);

        readonly TMP_FontAsset m_Font;
        readonly Canvas m_Deck;
        readonly Canvas m_Display;
        readonly Canvas m_HandControl;
        readonly UnityEngine.UI.Button m_LowerStake;
        readonly UnityEngine.UI.Button m_RaiseStake;
        readonly UnityEngine.UI.Button m_Spin;
        readonly UnityEngine.UI.Image m_SpinRim;
        readonly GameObject m_HandTargetGlow;
        readonly TMP_Text m_StakeValue;
        readonly TMP_Text m_SpinCaption;
        readonly TMP_Text m_Status;
        readonly TMP_Text m_HandModeCaption;
        HandCursor m_HandCursor;
        bool m_HandModeEnabled;

        public event Action<int> StakeRequested;
        public event Action SpinRequested;
        public event Action HandModeRequested;

        public UnityEngine.UI.Button SpinButton => m_Spin;

        public SlotMachineHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            m_Deck = CreateCanvas("SlotDeck", parent, DeckCenter, Quaternion.Euler(74f, 180f, 0f), 602, 128);
            var deck = (RectTransform)m_Deck.transform;
            m_Deck.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Image(deck, Frame);
            Image(Rect("DeckSurface", deck, 0, 0, 596, 122), Ink);

            m_LowerStake = Button(deck, "DecreaseStake", "−", -243, 94, 67, Teal, () => StakeRequested?.Invoke(-1), out _);
            m_RaiseStake = Button(deck, "IncreaseStake", "+", 4, 90, 67, Teal, () => StakeRequested?.Invoke(1), out _);
            m_Spin = Button(deck, "Spin", "TOČIŤ", 169, 226, 51, Red, () => SpinRequested?.Invoke(), out m_SpinCaption);
            m_SpinRim = m_Spin.GetComponent<UnityEngine.UI.Image>();
            var glow = Image(Rect("HandTargetGlow", m_Spin.transform, 0, 0, 238, 118), HandMint);
            glow.transform.SetAsFirstSibling();
            m_HandTargetGlow = glow.gameObject;
            m_HandTargetGlow.SetActive(false);
            Label("StakeLabel", deck, "STÁVKA", -120, 28, 142, 32, 27, Gold);
            m_StakeValue = Label("StakeValue", deck, string.Empty, -120, -14, 142, 59, 50, Ivory);

            m_Display = CreateCanvas("SlotStatus", parent, new Vector3(0f, 1.075f, .316f),
                Quaternion.Euler(0f, 180f, 0f), 512, 40);
            var display = (RectTransform)m_Display.transform;
            Image(display, Ink);
            m_Status = Label("Status", display, string.Empty, 0, 0, 488, 38, 31, Gold);

            m_HandControl = CreateCanvas("SlotHandMode", parent, new Vector3(0f, .941f, .454f),
                Quaternion.Euler(0f, 180f, 0f), 234, 64);
            m_HandControl.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Button((RectTransform)m_HandControl.transform, "HandMode", "RUKA: VYP", 0, 234, 28, Teal,
                () => HandModeRequested?.Invoke(), out m_HandModeCaption, 64);
            m_HandControl.gameObject.SetActive(false);
        }

        public void SetCamera(Camera camera)
        {
            m_Deck.worldCamera = camera;
            m_HandControl.worldCamera = camera;
        }

        public void SetHandMode(bool available, bool enabled)
        {
            if (m_HandControl.gameObject.activeSelf != available)
                m_HandControl.gameObject.SetActive(available);
            m_HandModeCaption.text = enabled ? "RUKA: ZAP" : "RUKA: VYP";

            bool showCursor = available && enabled;
            if (m_HandModeEnabled == showCursor)
                return;

            m_HandModeEnabled = showCursor;
            if (showCursor)
                m_HandCursor ??= new HandCursor(this);
            m_HandCursor?.SetEnabled(showCursor);
            if (!showCursor)
                ShowHandTarget(false);
        }

        public void ShowHandTarget(bool highlighted)
        {
            bool show = highlighted && m_Spin.interactable;
            m_SpinRim.color = show ? HandMint : Frame;
            if (m_HandTargetGlow.activeSelf != show)
                m_HandTargetGlow.SetActive(show);
        }

        public void ShowHandCursor(Vector2 screenPosition, bool visible, bool overSpinButton) =>
            m_HandCursor?.Show(screenPosition, visible, overSpinButton);

        public void Refresh(SlotMachineGame game, bool near)
        {
            m_StakeValue.text = game.Stake.ToString();
            m_LowerStake.interactable = near && game.CanDecreaseStake;
            m_RaiseStake.interactable = near && game.CanIncreaseStake;
            m_Spin.interactable = near && game.CanSpin;
            if (!m_Spin.interactable)
                ShowHandTarget(false);
            m_SpinCaption.text = game.IsSpinning ? "TOČÍ SA" : "TOČIŤ";

            m_Status.color = Gold;
            if (game.IsSpinning)
                m_Status.text = "Valce sa točia…";
            else if (!near)
                m_Status.text = "Príď bližšie k automatu.";
            else if (game.LastPayout > 0)
            {
                m_Status.text = game.Message;
                m_Status.color = Green;
            }
            else if (game.Credits < game.Stake)
                m_Status.text = "Zníž stávku alebo dobi kredity.";
            else
                m_Status.text = game.Message;
        }

        public void Dispose()
        {
            StakeRequested = null;
            SpinRequested = null;
            HandModeRequested = null;
            m_HandCursor?.Dispose();
            ReleaseCanvas(m_Deck);
            ReleaseCanvas(m_Display);
            ReleaseCanvas(m_HandControl);
        }

        static Canvas CreateCanvas(string name, Transform parent, Vector3 position, Quaternion rotation, float width, float height)
        {
            var rect = Rect(name, parent, 0, 0, width, height);
            rect.SetLocalPositionAndRotation(position, rotation);
            rect.localScale = Vector3.one * .001f;
            var canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 2;
            return canvas;
        }

        UnityEngine.UI.Button Button(RectTransform parent, string name, string text, float x, float width, float size,
            Color color, Action onClick, out TMP_Text caption, float height = 108)
        {
            var rect = Rect(name, parent, x, 0, width, height);
            var edge = Image(rect, Frame);
            edge.raycastTarget = true;
            var face = Image(Rect("Face", rect, 0, 0, width - 6, height - 6), Color.white);
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.colors = new UnityEngine.UI.ColorBlock
            {
                normalColor = color, highlightedColor = Color.Lerp(color, Ivory, .16f),
                pressedColor = Color.Lerp(color, Ink, .26f), selectedColor = color,
                disabledColor = Color.Lerp(color, Ink, .64f), colorMultiplier = 1f, fadeDuration = .12f
            };
            button.onClick.AddListener(() => onClick());
            caption = Label("Caption", rect, text, 0, 0, width - 16, height - 12, size, Ivory);
            return button;
        }

        TMP_Text Label(string name, Transform parent, string text, float x, float y, float width, float height, float size, Color color)
        {
            var rect = Rect(name, parent, x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = m_Font;
            label.text = text;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .68f;
            label.enableAutoSizing = true;
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.color = color;
            return label;
        }

        static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void ReleaseCanvas(Canvas canvas)
        {
            if (!canvas)
                return;

            canvas.gameObject.SetActive(false);
            Release(canvas.gameObject);
        }

        static void Release(UnityEngine.Object target)
        {
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(target);
            else
                UnityEngine.Object.DestroyImmediate(target);
        }

        sealed class HandCursor : IDisposable
        {
            readonly Canvas m_Canvas;
            readonly RectTransform m_Root;
            readonly RectTransform m_Cursor;
            readonly UnityEngine.UI.Image m_Ring;
            readonly RectTransform m_SafeArea;
            readonly GameObject m_Instructions;
            readonly Texture2D m_RingTexture;
            readonly Sprite m_RingSprite;
            Rect m_LastSafeArea;
            Vector2Int m_LastScreenSize;
            bool m_Enabled;

            public HandCursor(SlotMachineHud hud)
            {
                m_Root = Rect("FruitClubHandOverlay", null, 0, 0, 0, 0);
                m_Canvas = m_Root.gameObject.AddComponent<Canvas>();
                m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                m_Canvas.sortingOrder = 90;
                var scaler = m_Root.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(660f, 600f);
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

                m_Cursor = Rect("HandCursor", m_Root, 0, 0, 36, 36);
                m_Cursor.anchorMin = m_Cursor.anchorMax = m_Cursor.pivot = new Vector2(.5f, .5f);
                m_Ring = Image(m_Cursor, Ivory);
                m_RingTexture = MakeRingTexture();
                m_RingSprite = Sprite.Create(m_RingTexture, new Rect(0, 0, m_RingTexture.width, m_RingTexture.height),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                m_Ring.sprite = m_RingSprite;

                m_SafeArea = Rect("SafeArea", m_Root, 0, 0, 0, 0);
                var panel = Rect("HandInstructions", m_SafeArea, 0, 0, 302, 43);
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, .22f);
                Image(panel, Frame);
                Image(Rect("Panel", panel, 0, 0, 298, 39), Ink);
                hud.Label("Caption", panel, "Ukáž ukazovák kamere", 0, 0, 281, 37, 22, Ivory);
                m_Instructions = panel.gameObject;
                m_Cursor.gameObject.SetActive(false);
                m_Root.gameObject.SetActive(false);
            }

            public void SetEnabled(bool enabled)
            {
                m_Enabled = enabled;
                Show(Vector2.zero, false, false);
            }

            public void Show(Vector2 screenPosition, bool visible, bool overSpinButton)
            {
                bool showOverlay = m_Enabled && !CasinoWalletHud.IsTopUpOpen;
                SetVisible(m_Root.gameObject, showOverlay);
                if (!showOverlay)
                    return;

                SyncSafeArea();
                bool showCursor = visible && IsOnScreen(screenPosition) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Root, screenPosition, null, out screenPosition);
                if (showCursor)
                {
                    m_Cursor.anchoredPosition = screenPosition;
                    m_Ring.color = overSpinButton ? HandMint : Ivory;
                }

                SetVisible(m_Cursor.gameObject, showCursor);
                SetVisible(m_Instructions, !showCursor);
            }

            void SyncSafeArea()
            {
                var screen = new Vector2Int(Screen.width, Screen.height);
                Rect safe = Screen.safeArea;
                if (screen.x <= 0 || screen.y <= 0 || (screen == m_LastScreenSize && safe == m_LastSafeArea))
                    return;

                m_LastScreenSize = screen;
                m_LastSafeArea = safe;
                if (safe.width <= 0 || safe.height <= 0)
                    safe = new Rect(0, 0, screen.x, screen.y);

                m_SafeArea.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
                m_SafeArea.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
                m_SafeArea.offsetMin = m_SafeArea.offsetMax = Vector2.zero;
            }

            static bool IsOnScreen(Vector2 point) =>
                point.x >= 0 && point.x <= Screen.width && point.y >= 0 && point.y <= Screen.height;

            static void SetVisible(GameObject target, bool visible)
            {
                if (target.activeSelf != visible)
                    target.SetActive(visible);
            }

            static Texture2D MakeRingTexture()
            {
                const int size = 72;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float radius = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                        float outerRing = Mathf.Abs(radius - 28.5f);
                        float centerDot = radius + 1.4f;
                        float distance = Mathf.Min(outerRing, centerDot);
                        byte opacity = (byte)(255f * Mathf.Clamp01(5f - distance));
                        byte shade = (byte)Mathf.Lerp(22f, 255f, Mathf.Clamp01(3.2f - distance));
                        pixels[y * size + x] = new Color32(shade, shade, shade, opacity);
                    }
                }

                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Fruit Club hand cursor",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return texture;
            }

            public void Dispose()
            {
                ReleaseCanvas(m_Canvas);
                Release(m_RingSprite);
                Release(m_RingTexture);
            }
        }
    }
}
