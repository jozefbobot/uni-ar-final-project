using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>European roulette betting controls, fixed to the felt of one table.</summary>
    public sealed class RouletteHud : IDisposable
    {
        const float CellWidth = 88f;
        const float CellHeight = 90f;
        const float ZeroX = -598f;
        const float NumberRowY = 95f;
        const float RowStep = 96f;
        static readonly Color Gold = new Color32(231, 192, 113, 255);
        static readonly Color Ivory = new Color32(249, 241, 218, 255);
        static readonly Color Ink = new Color32(20, 27, 25, 255);
        static readonly Color Felt = new Color32(12, 45, 35, 255);
        static readonly Color Control = new Color32(30, 79, 63, 255);
        static readonly Color Red = new Color32(162, 41, 54, 255);
        static readonly Color Green = new Color32(29, 100, 73, 255);
        static readonly Color Border = new Color32(69, 107, 87, 255);
        static readonly int[] ChipValues = { 10, 20, 50, 100, 200 };
        static readonly (RouletteBetKind kind, string name, int size, string instruction)[] InsideModes =
        {
            (RouletteBetKind.Straight, "Číslo", 1, "Klepni na číslo"),
            (RouletteBetKind.Split, "Dvojica", 2, "Vyber 2 susedné čísla"),
            (RouletteBetKind.Street, "Trojica", 3, "Vyber trojicu v rade alebo pri 0"),
            (RouletteBetKind.Corner, "Štvorica", 4, "Vyber 4 čísla v rohu alebo pri 0"),
            (RouletteBetKind.SixLine, "Šestica", 6, "Vyber 2 susedné rady po 3")
        };

        readonly RectTransform m_Root;
        readonly Canvas m_Canvas;
        readonly UnityEngine.UI.GraphicRaycaster m_Raycaster;
        readonly TMP_FontAsset m_Font;
        readonly RectTransform m_ChipLayer;
        readonly BetCell[] m_NumberCells = new BetCell[37];
        readonly List<BetCell> m_OutsideCells = new();
        readonly Dictionary<string, BetCell> m_CellsByBet = new();
        readonly ButtonView[] m_ChipButtons = new ButtonView[ChipValues.Length];
        readonly List<int> m_Selection = new(6);
        readonly Dictionary<string, (RouletteBet bet, int amount)> m_Amounts = new();
        readonly Dictionary<string, StakeMarker> m_Markers = new();
        readonly TMP_Text m_Result;
        readonly TMP_Text m_Book;
        readonly TMP_Text m_Hint;
        readonly TMP_Text m_ComboHint;
        readonly ButtonView m_Refill;
        readonly ButtonView m_Mode;
        readonly ButtonView m_Confirm;
        readonly ButtonView m_Undo;
        readonly ButtonView m_Clear;
        readonly ButtonView m_Spin;

        RouletteGame m_Game;
        RouletteBet m_Combo;
        bool m_Available;
        int m_ChipValue = ChipValues[0];
        int m_ModeIndex;

        public event Action<RouletteBet, int> BetRequested;
        public event Action UndoRequested;
        public event Action ClearRequested;
        public event Action SpinRequested;
        public event Action CreditsRequested;

        public RouletteHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            m_Root = Rect("RouletteControls", parent, Vector2.zero, new Vector2(1350f, 1000f));
            m_Root.SetLocalPositionAndRotation(new Vector3(.45f, .955f, 0f),
                Quaternion.LookRotation(Vector3.down, Vector3.back));
            m_Root.localScale = Vector3.one * .001f;
            m_Canvas = m_Root.gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.sortingOrder = 2;
            m_Raycaster = m_Root.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            m_Raycaster.enabled = false;

            Image(m_Root, Border);
            var felt = Rect("Felt", m_Root, Vector2.zero, Vector2.zero);
            Stretch(felt, 4f);
            Image(felt, Felt);

            m_Result = Label("Result", m_Root, new Vector2(0f, 430f), new Vector2(1280f, 79f), "", 54f, Gold);
            m_Book = Label("TotalStake", m_Root, new Vector2(-462f, 361f), new Vector2(348f, 56f), "", 35f, Ivory);
            m_Hint = Label("Feedback", m_Root, new Vector2(180f, 361f), new Vector2(920f, 56f), "", 34f, Ivory);

            for (int number = 0; number <= 36; number++)
            {
                int selected = number;
                var bet = CreateBet(RouletteBetKind.Straight, number);
                var size = new Vector2(CellWidth, number == 0 ? CellHeight + 2f * RowStep : CellHeight);
                m_NumberCells[number] = CreateCell("Number" + number, bet, NumberPosition(number), size,
                    number.ToString(), 55f, NumberColor(number), () => PickNumber(selected));
            }

            for (int i = 1; i <= 3; i++)
            {
                CreateOutsideCell("Column" + i, CreateBet(RouletteBetKind.Column, i),
                    new Vector2(598f, NumberRowY + RowStep * (i - 1)), new Vector2(88f, 90f),
                    "2 : 1", 36f, Control);
                CreateOutsideCell("Dozen" + i, CreateBet(RouletteBetKind.Dozen, i),
                    new Vector2(431f * (i - 2), -4f), new Vector2(420f, 98f),
                    $"{i}. TUCET", 46f, Control);
            }

            var outside = new (RouletteBetKind kind, string label, Color color)[]
            {
                (RouletteBetKind.Low, "1–18", Control),
                (RouletteBetKind.Even, "PÁRNE", Control),
                (RouletteBetKind.Red, "ČERVENÁ", Red),
                (RouletteBetKind.Black, "ČIERNA", Ink),
                (RouletteBetKind.Odd, "NEPÁRNE", Control),
                (RouletteBetKind.High, "19–36", Control)
            };
            for (int i = 0; i < outside.Length; i++)
            {
                var (kind, label, color) = outside[i];
                CreateOutsideCell(kind.ToString(), CreateBet(kind), new Vector2(216f * (i - 2.5f), -103f),
                    new Vector2(208f, 90f), label, 43f, color);
            }

            Label("ChipLabel", m_Root, new Vector2(-561f, -212f), new Vector2(155f, 94f), "Žetón", 43f, Gold);
            for (int i = 0; i < ChipValues.Length; i++)
            {
                int amount = ChipValues[i];
                m_ChipButtons[i] = CreateButton("Chip" + amount, new Vector2(-412f + 145f * i, -212f),
                    new Vector2(138f, 94f), amount.ToString(), 48f, Control, () =>
                    {
                        m_ChipValue = amount;
                        Render();
                    });
            }

            m_Refill = CreateButton("AddCredits", new Vector2(452f, -212f), new Vector2(377f, 94f),
                "Dobiť kredity", 43f, Control, () => CreditsRequested?.Invoke());
            m_Mode = CreateButton("BetMode", new Vector2(-452f, -323f), new Vector2(377f, 96f),
                "", 45f, Control, NextMode);
            m_ComboHint = Label("Combination", m_Root, new Vector2(-14f, -323f), new Vector2(483f, 96f), "", 39f, Ivory);
            m_ComboHint.textWrappingMode = TextWrappingModes.Normal;
            m_Confirm = CreateButton("ConfirmCombination", new Vector2(462f, -323f), new Vector2(357f, 96f),
                "Pridať stávku", 42f, Gold, ConfirmCombination);

            m_Undo = CreateButton("UndoBet", new Vector2(-466f, -432f), new Vector2(350f, 107f),
                "Krok späť", 44f, Control, () => UndoRequested?.Invoke());
            m_Clear = CreateButton("ClearBets", new Vector2(-106f, -432f), new Vector2(351f, 107f),
                "Zmazať stávky", 42f, Control, Clear);
            m_Spin = CreateButton("Spin", new Vector2(355f, -432f), new Vector2(569f, 107f),
                "ROZTOČIŤ", 54f, Gold, () => SpinRequested?.Invoke());

            m_ChipLayer = Rect("PlacedChips", m_Root, Vector2.zero, Vector2.zero);
            Stretch(m_ChipLayer, 0f);
            UpdateModeDisplay();
        }

        public void SetCamera(Camera camera) => m_Canvas.worldCamera = camera;

        public void SetAvailable(bool available)
        {
            if (m_Available == available)
                return;

            m_Available = available;
            Render();
        }

        public void Refresh(RouletteGame game)
        {
            m_Game = game;
            Render();
        }

        public void Dispose()
        {
            if (m_Root)
            {
                m_Root.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(m_Root.gameObject);
            }
        }

        void NextMode()
        {
            m_ModeIndex = (m_ModeIndex + 1) % InsideModes.Length;
            m_Selection.Clear();
            Render();
        }

        void PickNumber(int number)
        {
            if (m_ModeIndex == 0)
            {
                PlaceBet(m_NumberCells[number].Bet);
                return;
            }

            if (!m_Selection.Remove(number) && m_Selection.Count < InsideModes[m_ModeIndex].size)
            {
                m_Selection.Add(number);
                m_Selection.Sort();
            }
            Render();
        }

        void PlaceBet(RouletteBet bet)
        {
            if (m_Available && m_Game != null && !m_Game.IsSpinning)
                BetRequested?.Invoke(bet, m_ChipValue);
        }

        void ConfirmCombination()
        {
            if (m_Combo == null)
                return;

            int totalBefore = m_Game.TotalStake;
            PlaceBet(m_Combo);
            if (m_Game.TotalStake > totalBefore)
            {
                m_Selection.Clear();
                Render();
            }
        }

        void Clear()
        {
            m_Selection.Clear();
            if (m_Game.CanClear)
                ClearRequested?.Invoke();
            Render();
        }

        void Render()
        {
            if (m_Game == null)
                return;

            bool spinning = m_Game.IsSpinning;
            bool canAdjust = m_Available && !spinning;
            bool sufficientCredits = m_ChipValue <= m_Game.Credits;
            bool canBet = canAdjust && sufficientCredits;
            m_Raycaster.enabled = canAdjust;
            if (spinning)
                m_Selection.Clear();

            var mode = InsideModes[m_ModeIndex];
            bool combination = m_ModeIndex != 0;
            m_Combo = null;
            string invalidSelection = null;
            if (combination && m_Selection.Count == mode.size)
                RouletteBet.TryCreate(mode.kind, m_Selection, out m_Combo, out invalidSelection);

            UpdateModeDisplay();
            m_Mode.Button.interactable = canAdjust;
            m_Confirm.Button.interactable = canBet && m_Combo != null;
            m_Refill.Button.interactable = canAdjust;
            m_Undo.Button.interactable = canAdjust && m_Game.CanUndo;
            m_Clear.Button.interactable = canAdjust && (m_Game.CanClear || m_Selection.Count > 0);
            m_Spin.Button.interactable = canAdjust && m_Game.CanSpin;
            m_Spin.Label.text = spinning ? "TOČÍ SA" : "ROZTOČIŤ";
            for (int i = 0; i < ChipValues.Length; i++)
            {
                var button = m_ChipButtons[i];
                button.Button.interactable = canAdjust;
                button.SetTone(ChipValues[i] == m_ChipValue ? Gold : Control);
            }

            for (int number = 0; number <= 36; number++)
            {
                bool selected = m_Selection.Contains(number);
                bool winning = !spinning && m_Game.WinningNumber == number;
                var button = m_NumberCells[number].View;
                button.Button.interactable = combination ? canAdjust : canBet;
                button.Trim.color = selected ? Ivory : winning ? Gold : Border;
            }

            foreach (var cell in m_OutsideCells)
                cell.View.Button.interactable = canBet;

            m_Book.text = $"Stávky  {m_Game.TotalStake}";
            if (spinning)
            {
                m_Result.text = "Koleso sa točí";
                m_Result.color = Gold;
            }
            else if (m_Game.WinningNumber is int winner)
            {
                string color = winner == 0 ? "ZELENÁ" : RouletteGame.IsRed(winner) ? "ČERVENÁ" : "ČIERNA";
                m_Result.color = winner == 0 ? new Color32(160, 227, 179, 255)
                    : RouletteGame.IsRed(winner) ? new Color32(255, 171, 169, 255) : Ivory;
                m_Result.text = $"{winner}  {color}  |  Výplata  {m_Game.LastPayout}";
            }
            else
            {
                m_Result.text = "EURÓPSKA RULETA";
                m_Result.color = Gold;
            }

            if (!m_Available)
                m_Hint.text = "Príď bližšie k stolu.";
            else if (spinning)
                m_Hint.text = "Čakaj na výsledok.";
            else if (!sufficientCredits)
                m_Hint.text = "Zníž žetón alebo doplň kredity.";
            else if (!string.IsNullOrEmpty(invalidSelection))
                m_Hint.text = invalidSelection;
            else if (m_Combo != null)
                m_Hint.text = $"{m_Combo.Label}  |  Výhra {m_Combo.NetOdds} : 1";
            else
                m_Hint.text = m_Game.Message;

            RenderStakes();
        }

        void UpdateModeDisplay()
        {
            var mode = InsideModes[m_ModeIndex];
            m_Mode.Label.text = $"Typ: {mode.name}";
            m_Confirm.Trim.gameObject.SetActive(m_ModeIndex != 0);
            m_ComboHint.text = m_Selection.Count == 0 ? mode.instruction
                : $"{m_Selection.Count}/{mode.size}   {string.Join(", ", m_Selection)}";
        }

        void RenderStakes()
        {
            m_Amounts.Clear();
            foreach (var stake in m_Game.Bets)
            {
                m_Amounts.TryGetValue(stake.Bet.Key, out var current);
                m_Amounts[stake.Bet.Key] = (stake.Bet, current.amount + stake.Amount);
            }

            foreach (var marker in m_Markers)
                marker.Value.Root.gameObject.SetActive(m_Amounts.ContainsKey(marker.Key));

            foreach (var entry in m_Amounts)
            {
                if (!m_Markers.TryGetValue(entry.Key, out var marker))
                {
                    var rect = Rect("PlacedChip", m_ChipLayer, StakePosition(entry.Value.bet), new Vector2(68f, 34f));
                    Image(rect, Gold);
                    var text = Label("Amount", rect, Vector2.zero, Vector2.zero, "", 28f, Ink);
                    Stretch(text.rectTransform, 2f);
                    marker = new StakeMarker(rect, text);
                    m_Markers.Add(entry.Key, marker);
                }

                marker.Label.text = entry.Value.amount.ToString();
                marker.Root.sizeDelta = new Vector2(Mathf.Max(55f, 24f + 15f * marker.Label.text.Length), 34f);
            }
        }

        Vector2 StakePosition(RouletteBet bet)
        {
            if (m_CellsByBet.TryGetValue(bet.Key, out var cell))
                return cell.Position + new Vector2(cell.Size.x * .24f, -Mathf.Min(31f, cell.Size.y * .33f));

            var center = Vector2.zero;
            float bottom = float.PositiveInfinity;
            foreach (int number in bet.Numbers)
            {
                var position = NumberPosition(number);
                center += position;
                bottom = Mathf.Min(bottom, position.y - CellHeight * .5f);
            }
            center /= bet.Numbers.Count;

            switch (bet.Kind)
            {
                case RouletteBetKind.Street:
                case RouletteBetKind.SixLine:
                    center.y = bottom;
                    break;
                case RouletteBetKind.FirstFour:
                    center = new Vector2(ZeroX + CellWidth * .5f, bottom);
                    break;
                case RouletteBetKind.Trio:
                    center.x = ZeroX + CellWidth * .5f;
                    break;
                case RouletteBetKind.Split when bet.Numbers[0] == 0:
                    center = new Vector2(ZeroX + CellWidth * .5f, NumberPosition(bet.Numbers[1]).y);
                    break;
            }
            return center;
        }

        void CreateOutsideCell(string name, RouletteBet bet, Vector2 position, Vector2 size, string caption,
            float fontSize, Color color)
        {
            m_OutsideCells.Add(CreateCell(name, bet, position, size, caption, fontSize, color, () => PlaceBet(bet)));
        }

        BetCell CreateCell(string name, RouletteBet bet, Vector2 position, Vector2 size, string caption,
            float fontSize, Color color, Action action)
        {
            var view = CreateButton(name, position, size, caption, fontSize, color, action);
            var cell = new BetCell(bet, view, position, size);
            m_CellsByBet.Add(bet.Key, cell);
            return cell;
        }

        ButtonView CreateButton(string name, Vector2 position, Vector2 size, string caption, float fontSize,
            Color color, Action action)
        {
            var frame = Rect(name, m_Root, position, size);
            var trim = Image(frame, Border);
            var face = Rect("TouchTarget", frame, Vector2.zero, Vector2.zero);
            Stretch(face, 3f);
            var graphic = Image(face, Color.white);
            graphic.raycastTarget = true;
            var button = face.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = graphic;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            var label = Label("Caption", face, Vector2.zero, Vector2.zero, caption, fontSize, Ivory);
            Stretch(label.rectTransform, 5f);
            var view = new ButtonView(button, label, trim);
            view.SetTone(color);
            return view;
        }

        TMP_Text Label(string name, Transform parent, Vector2 position, Vector2 size, string value, float fontSize, Color color)
        {
            var rect = Rect(name, parent, position, size);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;
            label.text = value;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = fontSize;
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * .72f;
            label.fontSizeMax = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        static Vector2 NumberPosition(int number) => number == 0
            ? new Vector2(ZeroX, NumberRowY + RowStep)
            : new Vector2(-506f + 92f * ((number - 1) / 3), NumberRowY + RowStep * ((number - 1) % 3));

        static Color NumberColor(int number) => number == 0 ? Green : RouletteGame.IsRed(number) ? Red : Ink;

        static RouletteBet CreateBet(RouletteBetKind kind, params int[] selection)
        {
            if (!RouletteBet.TryCreate(kind, selection, out var bet, out var error))
                throw new InvalidOperationException(error);
            return bet;
        }

        readonly struct BetCell
        {
            public readonly RouletteBet Bet;
            public readonly ButtonView View;
            public readonly Vector2 Position;
            public readonly Vector2 Size;

            public BetCell(RouletteBet bet, ButtonView view, Vector2 position, Vector2 size)
            {
                Bet = bet;
                View = view;
                Position = position;
                Size = size;
            }
        }

        readonly struct StakeMarker
        {
            public readonly RectTransform Root;
            public readonly TMP_Text Label;

            public StakeMarker(RectTransform root, TMP_Text label)
            {
                Root = root;
                Label = label;
            }
        }

        readonly struct ButtonView
        {
            public readonly UnityEngine.UI.Button Button;
            public readonly TMP_Text Label;
            public readonly UnityEngine.UI.Image Trim;

            public ButtonView(UnityEngine.UI.Button button, TMP_Text label, UnityEngine.UI.Image trim)
            {
                Button = button;
                Label = label;
                Trim = trim;
            }

            public void SetTone(Color tone)
            {
                var colors = Button.colors;
                colors.normalColor = tone;
                colors.highlightedColor = Color.Lerp(tone, Ivory, .18f);
                colors.pressedColor = Color.Lerp(tone, Ink, .29f);
                colors.selectedColor = tone;
                colors.disabledColor = Color.Lerp(tone, Felt, .45f);
                colors.fadeDuration = .075f;
                Button.colors = colors;
                Label.color = tone == Gold ? Ink : Ivory;
            }
        }
    }
}
