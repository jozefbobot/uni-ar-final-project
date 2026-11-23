using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>A simulated credit top-up on the wallet's existing screen canvas.</summary>
    public sealed class CasinoCreditTopUp
    {
        static readonly Color Scrim = new Color32(4, 13, 11, 199);
        static readonly Color Felt = new Color32(13, 42, 34, 255);
        static readonly Color Ink = new Color32(8, 28, 23, 255);
        static readonly Color Control = new Color32(37, 77, 62, 255);
        static readonly Color Gold = new Color32(232, 195, 120, 255);
        static readonly Color Ivory = new Color32(251, 244, 224, 255);
        static readonly Color Muted = new Color32(163, 191, 176, 255);
        static readonly Color ErrorText = new Color32(255, 187, 164, 255);
        static readonly (string name, string caption)[] Methods =
        {
            ("ChooseApplePay", "Apple Pay"),
            ("ChooseGooglePay", "Google Pay"),
            ("ChoosePayPal", "PayPal"),
            ("ChooseCreditCard", "Kreditná karta")
        };
        static readonly int[] Presets = { 100, 500, 1000 };

        readonly RectTransform m_SafeArea;
        readonly RectTransform m_Scrim;
        readonly RectTransform m_DialogHost;
        readonly UnityEngine.UI.AspectRatioFitter m_DialogFit;
        readonly RectTransform m_MethodPage;
        readonly RectTransform m_AmountPage;
        readonly RectTransform m_AmountSurface;
        readonly RectTransform m_PresetRow;
        readonly RectTransform m_Keypad;
        readonly RectTransform m_Footer;
        readonly TMP_FontAsset m_Font;
        readonly TMP_Text m_Method;
        readonly TMP_Text m_Amount;
        readonly TMP_Text m_Error;
        readonly UnityEngine.UI.Button m_Backspace;
        readonly UnityEngine.UI.Button m_Reset;
        readonly UnityEngine.UI.Button m_Pay;
        readonly CasinoWallet m_Wallet;

        string m_Digits = string.Empty;
        bool m_IsSubmitting;
        bool m_ListeningForCredits;
        bool m_LayoutInitialized;
        bool m_IsWide;

        public bool IsOpen => m_Scrim && m_Scrim.gameObject.activeInHierarchy;

        public CasinoCreditTopUp(RectTransform canvas, RectTransform safeArea, TMP_FontAsset font, CasinoWallet wallet)
        {
            m_SafeArea = safeArea;
            m_Font = font;
            m_Wallet = wallet;

            m_Scrim = MakeRect("CasinoTopUpScrim", canvas);
            Stretch(m_Scrim);
            Image(m_Scrim, Scrim, raycast: true);
            m_DialogHost = MakeRect("TopUpSafeArea", m_Scrim);

            var dialog = MakeRect("CasinoTopUpDialog", m_DialogHost);
            m_DialogFit = dialog.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            m_DialogFit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            Image(dialog, Gold);
            var felt = MakeRect("DialogSurface", dialog);
            Stretch(felt, 2f);
            Image(felt, Felt);

            var title = Label("Title", dialog, "Simulované dobitie", 45f, Gold, TextAlignmentOptions.MidlineLeft);
            Place(title.rectTransform, .06f, .875f, .68f, .102f);
            var close = Button("Close", dialog, "Zavrieť", 30f, Close);
            Place((RectTransform)close.transform, .755f, .875f, .192f, .094f);

            var rule = MakeRect("HeaderRule", dialog);
            Place(rule, .06f, .855f, .88f, .003f);
            Image(rule, Control);

            m_MethodPage = MakeRect("ChooseMethod", dialog);
            Stretch(m_MethodPage);
            var prompt = Label("MethodPrompt", m_MethodPage, "Vyber spôsob dobitia", 41f, Ivory);
            Place(prompt.rectTransform, .06f, .686f, .88f, .133f);
            for (int i = 0; i < Methods.Length; i++)
            {
                var method = Methods[i];
                var option = Button(method.name, m_MethodPage, method.caption, 38f, () => Choose(method.caption));
                Place((RectTransform)option.transform, i % 2 == 0 ? .06f : .512f, .497f - .186f * (i / 2), .428f, .157f);
            }

            m_AmountPage = MakeRect("EnterAmount", dialog);
            Stretch(m_AmountPage);
            m_Method = Label("SelectedMethod", m_AmountPage, "", 40f, Gold, TextAlignmentOptions.MidlineLeft);

            m_AmountSurface = MakeRect("AmountSurface", m_AmountPage);
            Image(m_AmountSurface, Ink);
            var units = Label("AmountUnits", m_AmountSurface, "KREDITY", 29f, Muted,
                TextAlignmentOptions.MidlineLeft);
            Place(units.rectTransform, .044f, .12f, .44f, .76f);
            m_Amount = Label("Amount", m_AmountSurface, "", 53f, Ivory, TextAlignmentOptions.MidlineRight);
            m_Amount.fontSizeMin = 24f;
            Place(m_Amount.rectTransform, .51f, .09f, .445f, .82f);
            m_Error = Label("Error", m_AmountPage, "", 27f, ErrorText, TextAlignmentOptions.MidlineLeft);

            m_PresetRow = MakeRect("PresetAmounts", m_AmountPage);
            for (int i = 0; i < Presets.Length; i++)
            {
                int amount = Presets[i];
                var preset = Button("Preset" + amount, m_PresetRow, Format(amount), 37f,
                    () => SetAmount(amount.ToString(CultureInfo.InvariantCulture)));
                Place((RectTransform)preset.transform, .341f * i, 0f, .318f, 1f);
            }

            m_Keypad = MakeRect("Keypad", m_AmountPage);
            for (int digit = 1; digit <= 9; digit++)
            {
                int number = digit;
                MakeKey("Digit" + number, number.ToString(), (number - 1) % 3, (number - 1) / 3,
                    47f, () => AppendDigit(number));
            }
            m_Reset = MakeKey("ResetAmount", "Zmaž", 0, 3, 31f, () => SetAmount(string.Empty));
            MakeKey("Digit0", "0", 1, 3, 47f, () => AppendDigit(0));
            m_Backspace = MakeKey("Backspace", "←", 2, 3, 40f, EraseDigit);

            m_Footer = MakeRect("AmountActions", m_AmountPage);
            var back = Button("Back", m_Footer, "Späť", 35f, ShowMethods);
            Place((RectTransform)back.transform, 0f, 0f, .31f, 1f);
            m_Pay = Button("Pay", m_Footer, "Zaplatiť", 40f, Pay, primary: true);
            Place((RectTransform)m_Pay.transform, .337f, 0f, .663f, 1f);

            ShowMethods();
            m_Scrim.gameObject.SetActive(false);
            SyncSafeArea();
        }

        public void Open()
        {
            if (IsOpen)
                return;

            m_IsSubmitting = false;
            m_Digits = string.Empty;
            ShowMethods();
            SyncSafeArea();
            m_Scrim.SetAsLastSibling();
            m_Scrim.gameObject.SetActive(true);
            if (!m_ListeningForCredits)
            {
                m_Wallet.CreditsChanged += RefreshCredits;
                m_ListeningForCredits = true;
            }
        }

        public void Close()
        {
            if (m_ListeningForCredits)
            {
                m_Wallet.CreditsChanged -= RefreshCredits;
                m_ListeningForCredits = false;
            }
            if (m_Scrim)
                m_Scrim.gameObject.SetActive(false);
        }

        public void SyncSafeArea()
        {
            m_DialogHost.anchorMin = m_SafeArea.anchorMin;
            m_DialogHost.anchorMax = m_SafeArea.anchorMax;
            m_DialogHost.offsetMin = m_SafeArea.offsetMin + new Vector2(16f, 13f);
            m_DialogHost.offsetMax = m_SafeArea.offsetMax - new Vector2(16f, 13f);

            bool wide = Screen.width > Screen.height;
            if (m_LayoutInitialized && m_IsWide == wide)
                return;

            m_LayoutInitialized = true;
            m_IsWide = wide;
            m_DialogFit.aspectRatio = wide ? 1000f / 540f : 630f / 900f;

            if (wide)
            {
                Place(m_Method.rectTransform, .06f, .706f, .425f, .124f);
                Place(m_AmountSurface, .06f, .536f, .425f, .155f);
                Place(m_Error.rectTransform, .06f, .457f, .425f, .069f);
                Place(m_PresetRow, .06f, .297f, .425f, .141f);
                Place(m_Keypad, .525f, .078f, .415f, .736f);
                Place(m_Footer, .06f, .084f, .425f, .158f);
            }
            else
            {
                Place(m_Method.rectTransform, .06f, .775f, .88f, .071f);
                Place(m_AmountSurface, .06f, .654f, .88f, .116f);
                Place(m_Error.rectTransform, .06f, .6f, .88f, .051f);
                Place(m_PresetRow, .06f, .51f, .88f, .087f);
                Place(m_Keypad, .06f, .139f, .88f, .362f);
                Place(m_Footer, .06f, .035f, .88f, .09f);
            }
        }

        void Choose(string method)
        {
            if (!IsOpen || !m_MethodPage.gameObject.activeSelf)
                return;

            m_Method.text = method;
            m_MethodPage.gameObject.SetActive(false);
            m_AmountPage.gameObject.SetActive(true);
            RefreshAmount();
        }

        void ShowMethods()
        {
            m_MethodPage.gameObject.SetActive(true);
            m_AmountPage.gameObject.SetActive(false);
        }

        bool CanEditAmount => IsOpen && m_AmountPage.gameObject.activeSelf && !m_IsSubmitting;

        void AppendDigit(int digit)
        {
            if (!CanEditAmount || m_Digits.Length >= 10)
                return;

            string prefix = m_Digits == "0" ? string.Empty : m_Digits;
            SetAmount(prefix + digit.ToString(CultureInfo.InvariantCulture));
        }

        void EraseDigit()
        {
            if (CanEditAmount && m_Digits.Length != 0)
                SetAmount(m_Digits.Substring(0, m_Digits.Length - 1));
        }

        void SetAmount(string digits)
        {
            if (!CanEditAmount)
                return;

            m_Digits = digits;
            RefreshAmount();
        }

        void Pay()
        {
            if (!CanEditAmount || !TryGetAmount(out int amount))
                return;

            m_IsSubmitting = true;
            m_Pay.interactable = false;
            m_Wallet.AddCredits(amount);
            Close();
        }

        bool TryGetAmount(out int amount) =>
            int.TryParse(m_Digits, NumberStyles.None, CultureInfo.InvariantCulture, out amount) &&
            amount > 0 && amount <= int.MaxValue - m_Wallet.Credits;

        void RefreshCredits(int _) => RefreshAmount();

        void RefreshAmount()
        {
            long.TryParse(m_Digits, NumberStyles.None, CultureInfo.InvariantCulture, out long displayAmount);
            m_Amount.text = Format(displayAmount);
            m_Pay.interactable = !m_IsSubmitting && TryGetAmount(out _);
            m_Reset.interactable = m_Backspace.interactable = m_Digits.Length > 0 && !m_IsSubmitting;

            int capacity = int.MaxValue - m_Wallet.Credits;
            if (capacity == 0)
                m_Error.text = "Peňaženka je plná.";
            else if (displayAmount > capacity)
                m_Error.text = "Najviac môžeš dobiť " + Format(capacity) + ".";
            else if (m_Digits.Length > 0 && displayAmount == 0)
                m_Error.text = "Zadaj viac než 0 kreditov.";
            else
                m_Error.text = "";
        }

        UnityEngine.UI.Button MakeKey(string name, string caption, int column, int row, float size, Action onClick)
        {
            var key = Button(name, m_Keypad, caption, size, onClick);
            Place((RectTransform)key.transform, .341f * column, .253f * (3 - row), .318f, .241f);
            return key;
        }

        UnityEngine.UI.Button Button(string name, RectTransform parent, string caption, float size, Action onClick,
            bool primary = false)
        {
            var rect = MakeRect(name, parent);
            var image = Image(rect, Color.white, raycast: true);
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            var color = primary ? Gold : Control;
            button.colors = new UnityEngine.UI.ColorBlock
            {
                normalColor = color,
                selectedColor = color,
                highlightedColor = Color.Lerp(color, Ivory, .14f),
                pressedColor = Color.Lerp(color, Ink, .24f),
                disabledColor = primary ? Muted : Color.Lerp(color, Felt, .6f),
                colorMultiplier = 1f,
                fadeDuration = .08f
            };
            button.onClick.AddListener(() => onClick());

            var label = Label("Caption", rect, caption, size, primary ? Ink : Ivory);
            Stretch(label.rectTransform, 7f);
            return button;
        }

        TMP_Text Label(string name, RectTransform parent, string value, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = MakeRect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;

            label.text = value;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .66f;
            label.fontSizeMax = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            return label;
        }

        static string Format(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');

        static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static UnityEngine.UI.Image Image(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(x + width, y + height);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
