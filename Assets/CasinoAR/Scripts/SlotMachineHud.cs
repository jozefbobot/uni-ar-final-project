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

        readonly TMP_FontAsset m_Font;
        readonly Canvas m_Deck;
        readonly Canvas m_Display;
        readonly UnityEngine.UI.Button m_LowerStake;
        readonly UnityEngine.UI.Button m_RaiseStake;
        readonly UnityEngine.UI.Button m_Spin;
        readonly TMP_Text m_StakeValue;
        readonly TMP_Text m_SpinCaption;
        readonly TMP_Text m_Status;

        public event Action<int> StakeRequested;
        public event Action SpinRequested;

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
            Label("StakeLabel", deck, "STÁVKA", -120, 28, 142, 32, 27, Gold);
            m_StakeValue = Label("StakeValue", deck, string.Empty, -120, -14, 142, 59, 50, Ivory);

            m_Display = CreateCanvas("SlotStatus", parent, new Vector3(0f, 1.075f, .316f),
                Quaternion.Euler(0f, 180f, 0f), 512, 40);
            var display = (RectTransform)m_Display.transform;
            Image(display, Ink);
            m_Status = Label("Status", display, string.Empty, 0, 0, 488, 38, 31, Gold);
        }

        public void SetCamera(Camera camera) => m_Deck.worldCamera = camera;

        public void Refresh(SlotMachineGame game, bool near)
        {
            m_StakeValue.text = game.Stake.ToString();
            m_LowerStake.interactable = near && game.CanDecreaseStake;
            m_RaiseStake.interactable = near && game.CanIncreaseStake;
            m_Spin.interactable = near && game.CanSpin;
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
            if (m_Deck)
                UnityEngine.Object.Destroy(m_Deck.gameObject);
            if (m_Display)
                UnityEngine.Object.Destroy(m_Display.gameObject);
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
            Color color, Action onClick, out TMP_Text caption)
        {
            var rect = Rect(name, parent, x, 0, width, 108);
            var edge = Image(rect, Frame);
            edge.raycastTarget = true;
            var face = Image(Rect("Face", rect, 0, 0, width - 6, 102), Color.white);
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
            caption = Label("Caption", rect, text, 0, 0, width - 16, 96, size, Ivory);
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
    }
}
