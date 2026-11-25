using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>Cabinet-mounted controls and the animated symbol chamber.</summary>
    public sealed class DrainGateHud : IDisposable
    {
        const int CellCount = DrainGateGame.Columns * DrainGateGame.Rows;
        const float ColumnPitch = 176f;
        const float RowPitch = 130f;

        static readonly Color Ink = new Color32(18, 13, 32, 255);
        static readonly Color Brass = new Color32(130, 87, 52, 255);
        static readonly Color Gold = new Color32(245, 202, 126, 255);
        static readonly Color Ivory = new Color32(255, 245, 217, 255);
        static readonly Color Mint = new Color32(143, 252, 226, 255);
        static readonly Color Violet = new Color32(219, 175, 255, 255);
        static readonly Color DeepViolet = new Color32(79, 56, 122, 234);
        static readonly Color CellRim = new Color32(94, 68, 118, 255);
        static readonly Color CellWell = new Color32(35, 24, 54, 255);
        static readonly Color CellEdge = new Color32(94, 68, 118, 145);
        static readonly Color CellGlass = new Color32(17, 10, 33, 115);

        readonly TMP_FontAsset m_Font;
        readonly Canvas m_Canvas;
        readonly UnityEngine.UI.Button m_DecreaseStake;
        readonly UnityEngine.UI.Button m_IncreaseStake;
        readonly UnityEngine.UI.Button m_Spin;
        readonly TMP_Text m_StakeValue;
        readonly TMP_Text m_SpinCaption;
        readonly TMP_Text m_Result;
        readonly TMP_Text m_PressureValue;
        readonly TMP_Text m_FreeTurns;
        readonly UnityEngine.UI.Image[] m_Meter = new UnityEngine.UI.Image[DrainGateGame.CoreTarget];
        readonly UnityEngine.UI.Image[] m_CellRims = new UnityEngine.UI.Image[CellCount];
        readonly UnityEngine.UI.Image[] m_CellWells = new UnityEngine.UI.Image[CellCount];
        readonly RectTransform[] m_Glyphs = new RectTransform[CellCount];
        readonly UnityEngine.UI.Image[] m_SymbolImages = new UnityEngine.UI.Image[CellCount];
        readonly TMP_Text[] m_MultiplierLabels = new TMP_Text[CellCount];
        readonly Vector2[] m_StartPositions = new Vector2[CellCount];
        readonly Texture2D m_Atlas;
        readonly Sprite[] m_Sprites;
        readonly Sprite m_Mist;

        IReadOnlyList<DrainGateSymbol> m_DisplayedBoard;
        bool m_IsAnimating;
        int m_AnimationVersion;

        public event Action<int> StakeRequested;
        public event Action SpinRequested;

        public DrainGateHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            var panel = Rect("DrainGatePanel", parent, 0, 0, 950, 820);
            panel.SetLocalPositionAndRotation(new Vector3(0f, 1.30f, .47f), Quaternion.Euler(0, 180f, 0));
            panel.localScale = Vector3.one * .001f;
            m_Canvas = panel.gameObject.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.WorldSpace;
            m_Canvas.sortingOrder = 2;
            panel.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            Plate("OuterFrame", panel, 0, 0, 950, 820, Brass);
            Plate("GiltBorder", panel, 0, 0, 938, 808, Gold);
            Plate("InnerFrame", panel, 0, 0, 930, 800, Ink);
            for (int side = -1; side <= 1; side += 2)
            {
                Plate("InlaidRail", panel, side * 454, 0, 6, 776, Brass);
                for (int end = -1; end <= 1; end += 2)
                {
                    Plate("CornerInlay", panel, side * 454, end * 373, 11, 22, Gold);
                    Plate("CornerGem", panel, side * 454, end * 373, 5, 13, Violet);
                }
            }

            Plate("PressurePlate", panel, -207, 350, 465, 82, CellRim);
            Plate("PressureInset", panel, -207, 350, 459, 76, CellWell);
            Label("PressureLabel", panel, "TLAKOVÉ JADRÁ", -270, 368, 256, 28, 26, Mint);
            m_PressureValue = Label("PressureValue", panel, string.Empty, -68, 352, 122, 62, 38, Ivory);

            for (int i = 0; i < m_Meter.Length; i++)
            {
                float x = -394f + i * 73f;
                Plate("MeterRim", panel, x, 332, 64, 18, Brass);
                m_Meter[i] = Plate("MeterSegment", panel, x, 332, 58, 12, CellRim);
            }

            Plate("BonusPlate", panel, 233, 350, 413, 82, CellRim);
            Plate("BonusInset", panel, 233, 350, 407, 76, CellWell);
            Label("BonusLabel", panel, "TOČENIA ZDARMA", 233, 369, 359, 26, 26, Violet);
            m_FreeTurns = Label("FreeTurns", panel, string.Empty, 233, 335, 359, 39, 37, Ivory);

            var chamber = Rect("SymbolChamber", panel, 0, 38, 892, 528);
            Plate("ChamberRim", chamber, 0, 0, 892, 528, Brass);
            m_Mist = BuildMistSprite();
            Plate("ChamberMist", chamber, 0, 0, 884, 520, Color.white).sprite = m_Mist;

            var glyphLayer = Rect("FallingSymbols", chamber, 0, 0, 876, 516);
            glyphLayer.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            m_Atlas = DrainGateSymbolArt.BuildAtlas(out m_Sprites);
            Plate("PressureCore", panel, -407, 369, 44, 44, Color.white).sprite = m_Sprites[(int)DrainGateSymbol.Core];

            for (int index = 0; index < CellCount; index++)
            {
                Vector2 center = CellPosition(index);
                var frame = Rect("Cell" + (index + 1), chamber, center.x, center.y, 166, 122);
                frame.SetSiblingIndex(glyphLayer.GetSiblingIndex());
                m_CellRims[index] = Image(frame, CellEdge);
                m_CellWells[index] = Plate("Well", frame, 0, 0, 160, 116, CellGlass);
                Plate("EtchedLine", frame, 0, -51, 125, 2, CellRim);
                var glyph = m_Glyphs[index] = Rect("Symbol" + (index + 1), glyphLayer, center.x, center.y, 122, 122);
                m_SymbolImages[index] = Image(glyph, Color.white);
                m_MultiplierLabels[index] = Label("Multiplier", glyph, string.Empty, 0, -1, 84, 53, 46, Ivory);
                glyph.gameObject.SetActive(false);
            }

            Plate("ReadoutRim", panel, 0, -259, 892, 56, Brass);
            Plate("ReadoutWell", panel, 0, -259, 886, 50, Ink);
            m_Result = Label("Result", panel, string.Empty, 0, -259, 862, 50, 34, Ivory);

            Plate("ControlDeck", panel, 0, -344, 892, 100, CellRim);
            Plate("ControlInset", panel, 0, -344, 886, 94, CellWell);
            var controlTeal = new Color32(28, 97, 91, 255);
            m_DecreaseStake = Button(panel, "DecreaseStake", "−", -385, 94, 51, controlTeal,
                () => StakeRequested?.Invoke(-1), out _);
            m_IncreaseStake = Button(panel, "IncreaseStake", "+", -53, 94, 51, controlTeal,
                () => StakeRequested?.Invoke(1), out _);
            m_Spin = Button(panel, "Spin", "TOČIŤ", 224, 394, 47, new Color32(94, 52, 132, 255),
                () => SpinRequested?.Invoke(), out m_SpinCaption);
            Label("StakeLabel", panel, "STÁVKA", -219, -322, 220, 27, 26, Gold);
            m_StakeValue = Label("StakeValue", panel, string.Empty, -219, -362, 220, 51, 46, Ivory);
        }

        public void SetCamera(Camera camera) => m_Canvas.worldCamera = camera;

        public void Refresh(DrainGateGame game, bool near)
        {
            m_StakeValue.text = game.Stake.ToString();
            m_PressureValue.text = $"{game.CoreCount}/{DrainGateGame.CoreTarget}";
            m_FreeTurns.text = game.FreeTurns.ToString();
            for (int i = 0; i < m_Meter.Length; i++)
                m_Meter[i].color = i < game.CoreCount ? Mint : CellRim;

            bool canControl = near && !m_IsAnimating;
            m_DecreaseStake.interactable = canControl && game.CanDecreaseStake;
            m_IncreaseStake.interactable = canControl && game.CanIncreaseStake;
            m_Spin.interactable = canControl && game.CanSpin;
            m_SpinCaption.text = game.IsSpinning ? "OTÁČA SA" : game.FreeTurns > 0 ? "TOČIŤ ZDARMA" : "TOČIŤ";

            if (m_IsAnimating || game.IsSpinning)
                return;

            if (!ReferenceEquals(m_DisplayedBoard, game.Board))
                RenderBoard(game.Board);

            m_Result.color = game.LastPayout > 0 && near ? Mint : Ivory;
            m_Result.text = near ? game.Message : "Príď bližšie k automatu.";
        }

        public IEnumerator Animate(DrainGateSpin spin, Action onBoardLanded, Action onMatchHighlighted)
        {
            int version = ++m_AnimationVersion;
            m_IsAnimating = true;

            m_Result.color = Ivory;
            m_Result.text = spin.IsFreeTurn ? "Točenie zdarma" : "Brána sa otvára…";
            RenderBoard(spin.InitialBoard);
            for (int i = 0; i < CellCount; i++)
                m_StartPositions[i] = CellPosition(i) + Vector2.up * (RowPitch * (DrainGateGame.Rows + .1f + .12f * (i % DrainGateGame.Columns)));
            yield return DropSymbols(.55f, version);

            if (version != m_AnimationVersion)
                yield break;
            onBoardLanded?.Invoke();

            foreach (DrainGateStep step in spin.Steps)
            {
                if (version != m_AnimationVersion)
                    yield break;

                m_Result.color = Mint;
                m_Result.text = step.Multiplier > 1 ? $"+{step.Award} kreditov  •  tlak ×{step.Multiplier}" : $"+{step.Award} kreditov";
                onMatchHighlighted?.Invoke();
                float elapsed = 0f;
                while (elapsed < .35f && version == m_AnimationVersion)
                {
                    float t = Mathf.Clamp01(elapsed / .35f);
                    float pulse = Mathf.Sin(t * Mathf.PI);
                    for (int i = 0; i < CellCount; i++)
                    {
                        if ((step.ClearMask & (1u << i)) == 0)
                            continue;

                        m_CellRims[i].color = Color.Lerp(Gold, Mint, pulse);
                        m_CellWells[i].color = Color.Lerp(CellGlass, DeepViolet, pulse);
                        m_Glyphs[i].localScale = Vector3.one * (1f + .13f * pulse);
                        float alpha = 1f - Mathf.InverseLerp(.48f, 1f, t);
                        m_SymbolImages[i].color = new Color(1, 1, 1, alpha);
                        m_MultiplierLabels[i].alpha = alpha;
                    }

                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }

                if (version != m_AnimationVersion)
                    yield break;

                RenderBoard(step.After);
                for (int column = 0; column < DrainGateGame.Columns; column++)
                {
                    int newSymbols = 0;
                    for (int row = DrainGateGame.Rows - 1; row >= 0; row--)
                    {
                        int index = row * DrainGateGame.Columns + column;
                        int source = step.SourceIndices[index];
                        Vector2 center = CellPosition(index);
                        m_StartPositions[index] = source >= 0
                            ? CellPosition(source)
                            : new Vector2(center.x, CellPosition(column).y + RowPitch * ++newSymbols);
                    }
                }

                yield return DropSymbols(.31f, version);
            }

            if (version == m_AnimationVersion)
                ShowResult(spin);
        }

        public void ShowResult(DrainGateSpin spin)
        {
            m_AnimationVersion++;
            m_IsAnimating = false;
            if (spin == null)
                return;

            RenderBoard(spin.FinalBoard);
            m_Result.color = spin.Payout > 0 || spin.FreeTurnsAwarded > 0 ? Mint : Ivory;
            if (spin.FreeTurnsAwarded > 0)
                m_Result.text = $"+{spin.FreeTurnsAwarded} točenia zdarma  •  výhra {spin.Payout}";
            else if (spin.Payout > 0)
                m_Result.text = $"Výhra {spin.Payout} kreditov";
            else
                m_Result.text = "Bez výhry. Skús ďalšie točenie.";
        }

        IEnumerator DropSymbols(float duration, int version)
        {
            float elapsed = 0f;
            while (elapsed < duration && version == m_AnimationVersion)
            {
                float progress = Mathf.Clamp01(elapsed / duration);
                float eased = progress * progress;
                for (int i = 0; i < CellCount; i++)
                    m_Glyphs[i].anchoredPosition = Vector2.Lerp(m_StartPositions[i], CellPosition(i), eased);

                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }

            if (version != m_AnimationVersion)
                yield break;

            for (int i = 0; i < CellCount; i++)
                m_Glyphs[i].anchoredPosition = CellPosition(i);
        }

        void RenderBoard(IReadOnlyList<DrainGateSymbol> board)
        {
            if (board == null || board.Count != CellCount)
                return;

            m_DisplayedBoard = board;
            for (int i = 0; i < CellCount; i++)
            {
                DrainGateSymbol symbol = board[i];
                m_CellRims[i].color = CellEdge;
                m_CellWells[i].color = CellGlass;
                m_Glyphs[i].gameObject.SetActive(true);
                m_Glyphs[i].anchoredPosition = CellPosition(i);
                m_Glyphs[i].localScale = Vector3.one;
                m_SymbolImages[i].sprite = m_Sprites[(int)symbol];
                m_SymbolImages[i].color = Color.white;
                m_MultiplierLabels[i].alpha = 1f;
                m_MultiplierLabels[i].text = symbol switch
                {
                    DrainGateSymbol.PressureTwo => "×2",
                    DrainGateSymbol.PressureThree => "×3",
                    _ => string.Empty
                };
            }
        }

        static Vector2 CellPosition(int i) => new(
            (i % DrainGateGame.Columns - (DrainGateGame.Columns - 1) * .5f) * ColumnPitch,
            ((DrainGateGame.Rows - 1) * .5f - i / DrainGateGame.Columns) * RowPitch);

        public void Dispose()
        {
            m_AnimationVersion++;
            if (m_Canvas)
                Destroy(m_Canvas.gameObject);

            foreach (Sprite sprite in m_Sprites)
                Destroy(sprite);
            Destroy(m_Atlas);
            if (m_Mist)
            {
                Destroy(m_Mist.texture);
                Destroy(m_Mist);
            }
        }

        static void Destroy(UnityEngine.Object target)
        {
            if (!target)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(target);
            else
                UnityEngine.Object.DestroyImmediate(target);
        }

        UnityEngine.UI.Button Button(RectTransform parent, string name, string caption, float x, float width, float size,
            Color fill, Action click, out TMP_Text label)
        {
            var rect = Rect(name, parent, x, -344, width, 79);
            var face = Plate("ButtonFace", rect, 0, 0, width - 8, 71, Color.white);
            var edge = Image(rect, Gold);
            edge.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.colors = new UnityEngine.UI.ColorBlock
            {
                normalColor = fill,
                highlightedColor = Color.Lerp(fill, Ivory, .24f),
                pressedColor = Color.Lerp(fill, Ink, .35f),
                selectedColor = fill,
                disabledColor = Color.Lerp(fill, Ink, .70f),
                colorMultiplier = 1f,
                fadeDuration = .10f
            };
            button.onClick.AddListener(() => click());
            label = Label("Caption", rect, caption, 0, 0, width - 16, 69, size, Ivory);
            return button;
        }

        TMP_Text Label(string name, Transform parent, string value, float x, float y, float width, float height,
            float size, Color color)
        {
            var label = Rect(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;
            label.text = value;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .64f;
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
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static UnityEngine.UI.Image Plate(string name, Transform parent, float x, float y, float width, float height, Color color) =>
            Image(Rect(name, parent, x, y, width, height), color);

        static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        static Sprite BuildMistSprite()
        {
            const int width = 384;
            const int height = 224;
            var pixels = new Color32[width * height];
            Color shadow = new Color32(11, 8, 26, 255);
            Color cloud = new Color32(96, 48, 130, 255);
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    float swirl = Mathf.PerlinNoise(7f + u * 2.9f, 3f + v * 1.8f);
                    float detail = Mathf.PerlinNoise(9f + u * 8.2f, 7f + v * 4.5f);
                    float intensity = Mathf.InverseLerp(.25f, .78f, .70f * swirl + .30f * detail);
                    pixels[y * width + x] = Color.Lerp(shadow, cloud, intensity * intensity);
                }
            }

            var stars = new System.Random(107);
            Color sparkle = new Color32(233, 197, 255, 255);
            for (int star = 0; star < 134; star++)
            {
                int x = stars.Next(2, width - 2);
                int y = stars.Next(2, height - 2);
                int index = y * width + x;
                float brightness = .2f + .55f * (float)stars.NextDouble();
                pixels[index] = Color.Lerp(pixels[index], sparkle, brightness);
                if (star % 9 != 0)
                    continue;

                pixels[index - 1] = Color.Lerp(pixels[index - 1], sparkle, .3f);
                pixels[index + 1] = Color.Lerp(pixels[index + 1], sparkle, .3f);
                pixels[index - width] = Color.Lerp(pixels[index - width], sparkle, .27f);
                pixels[index + width] = Color.Lerp(pixels[index + width], sparkle, .27f);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Drain Gate Chamber Mist",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
        }

    }
}
