using System;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>World-space betting and results console attached to the race track.</summary>
    public sealed class GreyhoundRaceHud : IDisposable
    {
        public static readonly Vector3 ConsoleCenter = new(0f, .17f, 1.02f);

        static readonly Color Shell = new Color32(91, 108, 105, 255);
        static readonly Color Surface = new Color32(14, 35, 42, 255);
        static readonly Color Card = new Color32(29, 53, 61, 255);
        static readonly Color Highlight = new Color32(45, 78, 84, 255);
        static readonly Color Gold = new Color32(240, 199, 116, 255);
        static readonly Color Ivory = new Color32(248, 246, 230, 255);
        static readonly Color Soft = new Color32(187, 210, 209, 255);
        static readonly Color Ink = new Color32(19, 33, 34, 255);
        static readonly Color Disabled = new Color32(26, 43, 49, 255);
        static readonly Color Win = new Color32(150, 230, 180, 255);
        static readonly Color LowBalance = new Color32(255, 184, 155, 255);
        static readonly CultureInfo CreditCulture = CultureInfo.GetCultureInfo("sk-SK");

        readonly RectTransform m_Root;
        readonly Canvas m_Canvas;
        readonly UnityEngine.UI.GraphicRaycaster m_Raycaster;
        readonly TMP_FontAsset m_Font;
        readonly Control[] m_Runners;
        readonly Control[] m_Stakes;
        readonly Control m_Start;
        readonly Control m_Refill;
        readonly TMP_Text m_Status;
        readonly TMP_Text m_Order;

        GreyhoundRace m_Game;
        bool m_Available;

        public event Action<int> RunnerRequested;
        public event Action<int> StakeRequested;
        public event Action StartRequested;
        public event Action CreditsRequested;

        public GreyhoundRaceHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            m_Root = Rect("GreyhoundControls", parent, 0f, 0f, 1260f, 580f);
            m_Root.SetLocalPositionAndRotation(ConsoleCenter, Quaternion.Euler(58f, 180f, 0f));
            m_Root.localScale = Vector3.one * .001f;
            m_Canvas = m_Root.gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.sortingOrder = 2;
            m_Raycaster = m_Root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            m_Raycaster.enabled = false;

            Image(m_Root, Shell);
            Image(Rect("Surface", m_Root, 0f, 0f, 1252f, 572f), Surface);
            Label("Title", m_Root, -219f, 241f, 752f, 72f,
                "Preteky chrtov", 61f, Gold, TextAlignmentOptions.MidlineLeft);
            m_Refill = CreateControl("OpenTopUp", 465f, 241f, 262f, 67f, "Dobiť kredity", 37f,
                () => CreditsRequested?.Invoke());
            m_Status = Label("RaceStatus", m_Root, 0f, 176f, 1200f, 56f, "Príď bližšie k dráhe.", 41f, Soft,
                TextAlignmentOptions.MidlineLeft);

            m_Runners = new Control[GreyhoundRace.Runners.Count];
            for (int i = 0; i < m_Runners.Length; i++)
            {
                var runner = GreyhoundRace.Runners[i];
                int number = runner.Number;
                var control = CreateControl("Runner" + number, (i % 3 - 1) * 404f, 101f - i / 3 * 102f,
                    386f, 92f, string.Empty, 0f, () => RunnerRequested?.Invoke(number));
                var card = (RectTransform)control.Button.transform;
                var badge = Rect("LaneBadge", card, -142f, 0f, 72f, 66f);
                Color laneColor = GreyhoundTrackVisuals.GetRunnerColor(number);
                Image(badge, laneColor);
                Color digitColor = laneColor.grayscale > .56f ? Ink : Ivory;
                Label("LaneNumber", badge, 0f, 0f, 68f, 62f, number.ToString(), 50f, digitColor);
                Label("RunnerName", card, -13f, 0f, 166f, 72f, runner.Name, 48f, Ivory,
                    TextAlignmentOptions.MidlineLeft);
                string odds = runner.DecimalOdds.ToString("0.0", CreditCulture) + "×";
                Label("RunnerOdds", card, 124f, 0f, 108f, 72f, odds, 40f, Gold, TextAlignmentOptions.MidlineRight);
                m_Runners[i] = control;
            }

            Label("StakeLabel", m_Root, -511f, -109f, 175f, 72f, "Stávka", 44f, Ivory,
                TextAlignmentOptions.MidlineLeft);
            m_Stakes = new Control[GreyhoundRace.Stakes.Count];
            for (int i = 0; i < m_Stakes.Length; i++)
            {
                int amount = GreyhoundRace.Stakes[i];
                m_Stakes[i] = CreateControl("Stake" + amount, -333f + 204f * i, -109f, 186f, 72f,
                    amount.ToString(), 45f, () => StakeRequested?.Invoke(amount));
            }

            m_Order = Label("FinishOrder", m_Root, 0f, -172f, 1200f, 45f, string.Empty, 39f, Soft,
                TextAlignmentOptions.MidlineLeft);
            m_Start = CreateControl("StartRace", 0f, -241f, 1198f, 76f, "Spustiť preteky", 51f,
                () => StartRequested?.Invoke());
        }

        public void SetCamera(Camera camera) => m_Canvas.worldCamera = camera;

        public void SetAvailable(bool available)
        {
            if (m_Available == available)
                return;

            m_Available = available;
            Render();
        }

        public void Refresh(GreyhoundRace game)
        {
            m_Game = game;
            Render();
        }

        public void Dispose()
        {
            if (!m_Root)
                return;

            m_Root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(m_Root.gameObject);
        }

        void Render()
        {
            if (m_Game == null)
                return;

            bool racing = m_Game.IsRacing;
            bool canEdit = m_Available && !racing;
            bool hasResult = m_Game.FinishOrder.Count > 0;
            int? selected = m_Game.SelectedNumber;
            m_Raycaster.enabled = canEdit;

            for (int i = 0; i < m_Runners.Length; i++)
            {
                int runnerNumber = GreyhoundRace.Runners[i].Number;
                bool picked = selected == runnerNumber;
                SetControlState(m_Runners[i], canEdit, picked ? Highlight : Card, picked);
                if (hasResult && m_Game.FinishOrder[0] == runnerNumber)
                    m_Runners[i].Edge.color = Win;
            }
            for (int i = 0; i < m_Stakes.Length; i++)
            {
                bool picked = m_Game.Stake == GreyhoundRace.Stakes[i];
                SetControlState(m_Stakes[i], canEdit, picked ? Highlight : Card, picked);
            }

            SetControlState(m_Refill, canEdit, Card, false);
            SetControlState(m_Start, canEdit && m_Game.CanStart, Gold, false);
            m_Start.Label.color = m_Start.Button.interactable ? Ink : Ivory;
            m_Start.Label.text = racing ? "Preteky bežia…" : hasResult ? "Spustiť ďalšie preteky" : "Spustiť preteky";

            m_Order.text = hasResult
                ? BuildFinishSummary()
                : selected is int number ? BuildBetSummary(number, racing) : string.Empty;
            UpdateStatus(racing, hasResult, selected);
            m_Root.gameObject.SetActive(!racing);
        }

        string BuildBetSummary(int number, bool racing)
        {
            string runner = GreyhoundRace.Runners[number - 1].Name;
            string stake = FormatCredits(m_Game.Stake);
            if (racing || m_Game.PotentialPayout == 0)
                return $"Stávka na {runner}: {stake} kreditov";

            return $"{runner}   ·   Stávka {stake}   ·   Výplata pri výhre {FormatCredits(m_Game.PotentialPayout)}";
        }

        string BuildFinishSummary()
        {
            var finish = new StringBuilder("Cieľ: ");
            for (int i = 0; i < m_Game.FinishOrder.Count; i++)
            {
                if (i > 0)
                    finish.Append("   ·   ");

                int number = m_Game.FinishOrder[i];
                finish.Append(i + 1).Append(". ").Append(GreyhoundRace.Runners[number - 1].Name);
            }
            return finish.ToString();
        }

        void UpdateStatus(bool racing, bool hasResult, int? selected)
        {
            m_Status.color = Soft;
            if (racing)
                m_Status.text = "Stávky sú uzavreté";
            else if (hasResult)
            {
                var winner = GreyhoundRace.Runners[m_Game.FinishOrder[0] - 1];
                m_Status.text = m_Game.LastPayout > 0
                    ? $"Vyhral {winner.Name}   ·   Vyplatené {FormatCredits(m_Game.LastPayout)} kreditov"
                    : $"Vyhral {winner.Name}   ·   Stávka nevyšla";
                if (m_Game.LastPayout > 0)
                    m_Status.color = Win;
            }
            else if (!m_Available)
                m_Status.text = "Príď bližšie k dráhe.";
            else if (m_Game.Credits < m_Game.Stake)
            {
                m_Status.text = "Zníž stávku alebo dobi kredity.";
                m_Status.color = LowBalance;
            }
            else
                m_Status.text = selected.HasValue ? "Stávku potvrdíš štartom pretekov." : "Vyber chrta a výšku stávky.";
        }

        static string FormatCredits(int amount) => amount.ToString("N0", CreditCulture);

        Control CreateControl(string name, float x, float y, float width, float height, string caption, float fontSize,
            Action onClick)
        {
            var rect = Rect(name, m_Root, x, y, width, height);
            var edge = Image(rect, Shell, true);
            var faceRect = Rect("Face", rect, 0f, 0f, width - 8f, height - 8f);
            var face = Image(faceRect, Color.white);
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
            var label = string.IsNullOrEmpty(caption)
                ? null
                : Label("Caption", rect, 0f, 0f, width - 24f, height - 12f, caption, fontSize, Ivory);
            var control = new Control(button, edge, label);
            SetControlState(control, false, Card, false);
            return control;
        }

        static void SetControlState(Control control, bool enabled, Color tone, bool selected)
        {
            control.Edge.color = selected ? Gold : Shell;
            control.Button.interactable = enabled;
            control.Button.colors = new UnityEngine.UI.ColorBlock
            {
                normalColor = tone,
                highlightedColor = Color.Lerp(tone, Ivory, .18f),
                pressedColor = Color.Lerp(tone, Ink, .3f),
                selectedColor = tone,
                disabledColor = selected ? Highlight : Disabled,
                colorMultiplier = 1f,
                fadeDuration = .12f
            };
        }

        TMP_Text Label(string name, RectTransform parent, float x, float y, float width, float height, string content,
            float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rect = Rect(name, parent, x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;
            label.text = content;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.alignment = alignment;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .67f;
            label.fontSizeMax = size;
            label.fontSize = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = false;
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

        static UnityEngine.UI.Image Image(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        readonly struct Control
        {
            public UnityEngine.UI.Button Button { get; }
            public UnityEngine.UI.Image Edge { get; }
            public TMP_Text Label { get; }

            public Control(UnityEngine.UI.Button button, UnityEngine.UI.Image edge, TMP_Text label)
            {
                Button = button;
                Edge = edge;
                Label = label;
            }
        }
    }
}
