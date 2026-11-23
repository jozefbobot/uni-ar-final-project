using System;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>Scores, round status, and secondary controls on the blackjack table's felt.</summary>
    public sealed class BlackjackHud : IDisposable
    {
        const float PanelWidth = 1080f;
        const float PanelHeight = 214f;
        const float CompactHeight = 106f;
        static readonly int[] Stakes = { 10, 20, 50, 100, 200 };
        static readonly Color Gold = new Color32(226, 191, 120, 255);
        static readonly Color Brass = new Color32(155, 133, 79, 255);
        static readonly Color Felt = new Color32(13, 42, 33, 255);
        static readonly Color Control = new Color32(40, 77, 62, 255);
        static readonly Color Ivory = new Color32(249, 241, 218, 255);
        static readonly Color Muted = new Color32(167, 191, 176, 255);
        static readonly Color Ink = new Color32(27, 41, 34, 255);

        readonly Canvas m_Canvas;
        readonly TMP_FontAsset m_Font;
        readonly RectTransform m_Frame;
        readonly TMP_Text m_Scores;
        readonly TMP_Text m_Status;
        readonly GameObject m_StakeRow;
        readonly GameObject m_ActionRow;
        readonly ButtonView[] m_Stakes = new ButtonView[Stakes.Length];
        readonly ButtonView m_Refill;
        readonly ButtonView m_Double;
        readonly ButtonView m_Split;
        BlackjackGame m_Game;
        int m_Amount;

        public event Action CreditsRequested;
        public event Action DoubleRequested;
        public event Action SplitRequested;
        public event Action<int> BetSelected;

        public bool IsOpen => m_Canvas && m_Canvas.gameObject.activeSelf;
        public bool ShowBets { get; private set; }

        public BlackjackHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            var root = Rect("BlackjackControls", parent, PanelWidth, PanelHeight);
            root.localPosition = new Vector3(0f, .970f, -.030f);
            root.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
            root.localScale = Vector3.one * .001f;
            m_Canvas = root.gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.sortingOrder = 2;
            root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            m_Frame = Rect("BrassBorder", root, PanelWidth, PanelHeight);
            AddImage(m_Frame, Brass);
            var face = Rect("FeltPanel", m_Frame, 0f, 0f);
            Stretch(face, 3f);
            AddImage(face, Felt);

            m_Scores = Label("Scores", root, "", 44f, Gold, bold: true);
            m_Scores.rectTransform.sizeDelta = new Vector2(PanelWidth - 48f, 44f);
            m_Scores.rectTransform.anchoredPosition = new Vector2(0f, 76f);
            m_Status = Label("RoundStatus", root, "", 38f, Ivory);
            m_Status.rectTransform.sizeDelta = new Vector2(PanelWidth - 48f, 48f);

            var stakes = Row("BetOptions", root);
            m_StakeRow = stakes.gameObject;
            for (int i = 0; i < Stakes.Length; i++)
            {
                int amount = Stakes[i];
                m_Stakes[i] = CreateButton("Bet" + amount, stakes, amount.ToString(), 143f, 44f,
                    () =>
                    {
                        ShowBets = false;
                        BetSelected?.Invoke(amount);
                        Render();
                    });
            }
            CreateButton("AddCredits", stakes, "Dobiť kredity", 241f, 36f, () => CreditsRequested?.Invoke());

            var actions = Row("Actions", root);
            m_ActionRow = actions.gameObject;
            m_Double = CreateButton("Double", actions, "Zdvojnásobiť", 305f, 41f, () => DoubleRequested?.Invoke());
            m_Split = CreateButton("Split", actions, "Rozdeliť", 305f, 41f, () => SplitRequested?.Invoke());

            m_Refill = CreateButton("RefillCredits", root, "Dobiť kredity", 290f, 40f, () => CreditsRequested?.Invoke());
            m_Refill.Button.transform.localPosition = new Vector3(0f, -52f, 0f);

            root.gameObject.SetActive(false);
        }

        public void SetCamera(Camera camera) => m_Canvas.worldCamera = camera;

        public void Open(bool showBets)
        {
            ShowBets = showBets;
            m_Canvas.gameObject.SetActive(true);
            Render();
        }

        public void Close()
        {
            ShowBets = false;
            if (m_Canvas)
                m_Canvas.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Close();
            if (m_Canvas)
                UnityEngine.Object.Destroy(m_Canvas.gameObject);
        }

        public void Refresh(BlackjackGame game, int bet)
        {
            m_Game = game;
            m_Amount = bet;
            if (IsOpen)
                Render();
        }

        void Render()
        {
            if (m_Game == null)
                return;

            bool playing = m_Game.IsRoundActive;
            if (playing)
                ShowBets = false;

            bool canDouble = m_Game.CanDouble;
            bool canSplit = m_Game.CanSplit;
            bool needCredits = !playing && m_Game.Credits < m_Amount;
            bool showRefill = needCredits && !ShowBets;
            m_StakeRow.SetActive(ShowBets);
            m_ActionRow.SetActive(canDouble || canSplit);
            m_Double.Button.gameObject.SetActive(canDouble);
            m_Split.Button.gameObject.SetActive(canSplit);
            m_Refill.Button.gameObject.SetActive(showRefill);
            if (ShowBets)
            {
                for (int i = 0; i < m_Stakes.Length; i++)
                {
                    m_Stakes[i].Button.interactable = m_Game.Credits >= Stakes[i];
                    ApplyButtonColor(m_Stakes[i], Stakes[i] == m_Amount);
                }
            }

            bool hasCards = m_Game.Hands.Count > 0;
            m_Scores.gameObject.SetActive(hasCards);
            if (hasCards)
                m_Scores.text = Scores(playing);
            m_Status.rectTransform.anchoredPosition = new Vector2(0f, hasCards ? 27f : 55f);
            if (ShowBets)
                m_Status.text = "Vyber výšku stávky.";
            else if (needCredits && !hasCards)
                m_Status.text = "Zníž stávku alebo doplň kredity.";
            else
                m_Status.text = m_Game.Message;

            float height = ShowBets || canDouble || canSplit || showRefill ? PanelHeight : CompactHeight;
            m_Frame.sizeDelta = new Vector2(PanelWidth, height);
            m_Frame.anchoredPosition = new Vector2(0f, (PanelHeight - height) * .5f);
        }

        string Scores(bool playing)
        {
            string dealerScore = m_Game.DealerScore.ToString();
            if (!m_Game.RevealDealer)
            {
                int rank = m_Game.DealerCards[0].Rank;
                int visibleScore = rank == 1 ? 11 : Mathf.Min(rank, 10);
                dealerScore = $"{visibleScore} + ?";
            }

            if (m_Game.Hands.Count == 1)
                return $"Krupiér  {dealerScore}     |     Ty  {m_Game.Hands[0].Score}";

            string first = $"Ruka 1  {m_Game.Hands[0].Score}";
            string second = $"Ruka 2  {m_Game.Hands[1].Score}";
            if (playing && m_Game.ActiveHandIndex == 0)
                first += " (hrá)";
            if (playing && m_Game.ActiveHandIndex == 1)
                second += " (hrá)";
            return $"Krupiér  {dealerScore}     |     {first}     |     {second}";
        }

        TMP_Text Label(string name, Transform parent, string caption, float size, Color color, bool bold = false)
        {
            var rect = Rect(name, parent, 0f, 0f);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;
            label.text = caption;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .76f;
            label.fontSizeMax = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        ButtonView CreateButton(string name, RectTransform parent, string caption, float width, float fontSize, Action onClick)
        {
            var rect = Rect(name, parent, width, 88f);
            var background = AddImage(rect, Color.white);
            background.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = background;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
            var label = Label("Caption", rect, caption, fontSize, Ivory, bold: true);
            Stretch(label.rectTransform, 8f);
            var view = new ButtonView(button, label);
            ApplyButtonColor(view, false);
            return view;
        }

        static void ApplyButtonColor(ButtonView view, bool primary)
        {
            Color background = primary ? Gold : Control;
            var colors = view.Button.colors;
            colors.normalColor = background;
            colors.highlightedColor = Color.Lerp(background, Ivory, .18f);
            colors.pressedColor = Color.Lerp(background, Ink, .3f);
            colors.selectedColor = colors.normalColor;
            colors.disabledColor = new Color32(30, 60, 48, 255);
            colors.fadeDuration = .08f;
            view.Button.colors = colors;
            view.Label.color = !view.Button.interactable ? Muted : primary ? Ink : Ivory;
        }

        static RectTransform Rect(string name, Transform parent, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = -Vector2.one * inset;
        }

        static UnityEngine.UI.Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static RectTransform Row(string name, RectTransform parent)
        {
            var row = Rect(name, parent, PanelWidth - 24f, 88f);
            row.anchoredPosition = new Vector2(0f, -52f);
            var layout = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return row;
        }

        readonly struct ButtonView
        {
            public UnityEngine.UI.Button Button { get; }
            public TMP_Text Label { get; }

            public ButtonView(UnityEngine.UI.Button button, TMP_Text label)
            {
                Button = button;
                Label = label;
            }
        }
    }
}
