using System;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>Mounted match controls and scoreboards, with a passive aiming overlay.</summary>
    public sealed class DartboardHud : IDisposable
    {
        static readonly Color WoodShadow = new Color32(49, 28, 20, 255);
        static readonly Color Brass = new Color32(166, 126, 67, 255);
        static readonly Color Gold = new Color32(249, 211, 132, 255);
        static readonly Color Forest = new Color32(27, 65, 50, 255);
        static readonly Color Selected = new Color32(43, 105, 75, 255);
        static readonly Color Ink = new Color32(17, 35, 28, 248);
        static readonly Color Ivory = new Color32(255, 247, 223, 255);
        static readonly Color Muted = new Color32(165, 158, 139, 255);
        static readonly Color PlayerBlue = new Color32(105, 202, 255, 255);
        static readonly Color BotRed = new Color32(255, 100, 113, 255);
        static readonly Color PlayerTrace = new Color32(35, 48, 59, 255);
        static readonly Color BotTrace = new Color32(54, 35, 39, 255);
        static readonly Color DisplayBlack = new Color32(13, 17, 20, 255);
        static readonly Color ReticleShadow = new Color32(9, 17, 14, 224);
        static readonly Vector2 Center = new(.5f, .5f);
        static readonly Vector2 TopRight = Vector2.one;

        const int OverlayOrder = 110;
        const int UnderTopUpOrder = 90;

        readonly TMP_FontAsset m_Font;
        readonly Canvas m_Control;
        readonly Canvas m_Displays;
        readonly Sprite m_SegmentSprite;
        readonly Canvas m_Overlay;
        readonly RectTransform m_SafeArea;
        readonly CanvasGroup m_Reticle;
        readonly TMP_Text m_Remaining;
        readonly TMP_Text m_WorldPrompt;
        readonly ControlButton m_Mode501;
        readonly ControlButton m_Mode301;
        readonly ControlButton m_Solo;
        readonly ControlButton m_Versus;
        readonly ControlButton m_Easy;
        readonly ControlButton m_Medium;
        readonly ControlButton m_Hard;
        readonly ControlButton m_Toggle;
        readonly ScoreDisplay m_PlayerDisplay;
        readonly ScoreDisplay m_BotDisplay;

        bool m_Active;
        Vector2Int m_ScreenSize;
        Rect m_ScreenSafeArea;

        public event Action<int> GameModeRequested;
        public event Action<bool> OpponentRequested;
        public event Action<DartsBotDifficulty> DifficultyRequested;
        public event Action ToggleRequested;
        public event Action CollectRequested;

        public DartboardHud(Transform parent, TMP_FontAsset font)
        {
            m_Font = font;
            m_Control = WorldCanvas("DartboardControl", parent, new Vector3(0, -.520f, .070f), 488, 407);
            var controls = (RectTransform)m_Control.transform;
            Image(controls, WoodShadow);
            Plate("Face", controls, 0, 0, 482, 401, Ink);
            Plate("TopRule", controls, 0, 193, 460, 2, Brass);

            m_Mode501 = CreateControl("Mode501", controls, "501", -116, 148, 224, 72, 36,
                () => GameModeRequested?.Invoke(501));
            m_Mode301 = CreateControl("Mode301", controls, "301", 116, 148, 224, 72, 36,
                () => GameModeRequested?.Invoke(301));
            m_Solo = CreateControl("Solo", controls, "Sám", -116, 65, 224, 72, 31,
                () => OpponentRequested?.Invoke(false));
            m_Versus = CreateControl("VersusBot", controls, "Proti botovi", 116, 65, 224, 72, 31,
                () => OpponentRequested?.Invoke(true));
            m_Easy = CreateControl("Easy", controls, "Ľahký", -154, -13, 147, 64, 27,
                () => DifficultyRequested?.Invoke(DartsBotDifficulty.Easy));
            m_Medium = CreateControl("Medium", controls, "Stredný", 0, -13, 147, 64, 27,
                () => DifficultyRequested?.Invoke(DartsBotDifficulty.Medium));
            m_Hard = CreateControl("Hard", controls, "Ťažký", 154, -13, 147, 64, 27,
                () => DifficultyRequested?.Invoke(DartsBotDifficulty.Hard));
            Plate("BottomRule", controls, 0, -63, 444, 2, Brass);
            m_Toggle = CreateControl("DartboardToggle", controls, "ZAČAŤ HRU", 0, -129, 455, 104, 42,
                () => ToggleRequested?.Invoke());

            m_Displays = WorldCanvas("DartboardDisplays", parent, new Vector3(0, .416f, .071f), 570, 191);
            var displays = (RectTransform)m_Displays.transform;
            m_SegmentSprite = MakeSegmentSprite();
            m_PlayerDisplay = new ScoreDisplay(this, displays, "PlayerDisplay", "TY", -138, PlayerBlue, PlayerTrace,
                () => CollectRequested?.Invoke());
            m_BotDisplay = new ScoreDisplay(this, displays, "BotDisplay", "BOT", 138, BotRed, BotTrace);
            var prompt = Centered("WorldPrompt", displays, 0, 82, 542, 29);
            Image(prompt, Ink);
            m_WorldPrompt = Label("Caption", prompt, string.Empty, 0, 0, 516, 27, 21, Ivory, FontStyles.Bold);
            prompt.gameObject.SetActive(false);

            var overlay = NewRect("DartboardOverlay", null);
            overlay.gameObject.SetActive(false);
            m_Overlay = overlay.gameObject.AddComponent<Canvas>();
            m_Overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Overlay.sortingOrder = OverlayOrder;
            var scaler = overlay.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(660, 600);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

            var crosshair = Centered("Crosshair", overlay, 0, 0, 32, 32);
            m_Reticle = crosshair.gameObject.AddComponent<CanvasGroup>();
            m_Reticle.blocksRaycasts = false;
            for (int side = -1; side <= 1; side += 2)
            {
                Plate("HorizontalShadow", crosshair, side * 10, 0, 12, 5, ReticleShadow);
                Plate("VerticalShadow", crosshair, 0, side * 10, 5, 12, ReticleShadow);
                Plate("HorizontalMark", crosshair, side * 10, 0, 8, 2, Ivory);
                Plate("VerticalMark", crosshair, 0, side * 10, 2, 8, Ivory);
            }
            Plate("DotShadow", crosshair, 0, 0, 5, 5, ReticleShadow);
            Plate("AimPoint", crosshair, 0, 0, 2.5f, 2.5f, Ivory);

            m_SafeArea = NewRect("SafeArea", overlay);
            var count = Centered("ThrowCount", m_SafeArea, 0, 0, 97, 50);
            count.anchorMin = count.anchorMax = count.pivot = TopRight;
            count.anchoredPosition = new Vector2(-16, -16);
            Image(count, Ink);
            Plate("GoldRail", count, 0, 24, 97, 2, Brass);
            m_Remaining = Label("DartsRemaining", count, string.Empty, 0, 0, 86, 45, 30, Ivory, FontStyles.Bold);
        }

        public void SetCamera(Camera camera)
        {
            m_Control.worldCamera = camera;
            m_Displays.worldCamera = camera;
        }

        public void Refresh(DartsRound round, int gameMode, bool versusBot, DartsBotDifficulty difficulty,
            bool canToggle, bool canCollect)
        {
            bool active = round.IsActive;
            bool canConfigure = !active && canToggle;
            bool configureDifficulty = canConfigure && versusBot;
            m_Mode501.SetState(canConfigure, gameMode == 501);
            m_Mode301.SetState(canConfigure, gameMode == 301);
            m_Solo.SetState(canConfigure, !versusBot);
            m_Versus.SetState(canConfigure, versusBot);
            m_Easy.SetState(configureDifficulty, versusBot && difficulty == DartsBotDifficulty.Easy);
            m_Medium.SetState(configureDifficulty, versusBot && difficulty == DartsBotDifficulty.Medium);
            m_Hard.SetState(configureDifficulty, versusBot && difficulty == DartsBotDifficulty.Hard);
            m_Toggle.SetState(canToggle, !active);
            m_Toggle.Caption.text = active ? "UKONČIŤ HRU" : "ZAČAŤ HRU";

            bool playerThrowing = round.Phase == DartsPhase.PlayerThrowing;
            bool playerCollecting = round.Phase == DartsPhase.PlayerCollecting;
            bool botPlaying = round.Phase == DartsPhase.BotThrowing || round.Phase == DartsPhase.BotCollecting;
            bool wonByPlayer = round.Winner == DartsWinner.Player;
            bool wonByBot = round.Winner == DartsWinner.Bot;
            bool playerBlink = wonByPlayer || (versusBot && (playerThrowing || playerCollecting));
            bool botBlink = wonByBot || (versusBot && botPlaying);
            m_PlayerDisplay.Show(active ? round.PlayerScore : gameMode, wonByPlayer, playerBlink);
            m_BotDisplay.Show(versusBot ? (active ? round.BotScore : gameMode) : null, wonByBot, botBlink);
            m_PlayerDisplay.SetCollectable(playerCollecting && canCollect);

            string prompt = round.Phase switch
            {
                DartsPhase.PlayerCollecting => CollectionPrompt(round.LastThrowBust, canCollect),
                DartsPhase.BotThrowing => "Hádže bot",
                DartsPhase.BotCollecting => "Bot zbiera šípky",
                DartsPhase.Won => wonByPlayer ? "Vyhral si!" : "Vyhral bot",
                _ => null
            };
            m_WorldPrompt.transform.parent.gameObject.SetActive(prompt != null);
            m_WorldPrompt.text = prompt ?? string.Empty;
            m_WorldPrompt.color = round.Phase == DartsPhase.Won ? Gold : playerCollecting ? PlayerBlue : Ivory;

            if (m_Active != active)
            {
                m_Active = active;
                m_Overlay.gameObject.SetActive(active);
                if (active)
                {
                    SyncFrame();
                    Canvas.willRenderCanvases += SyncFrame;
                }
                else
                    Canvas.willRenderCanvases -= SyncFrame;
            }

            if (active)
            {
                m_Reticle.alpha = playerThrowing ? 1f : .43f;
                m_Remaining.text = $"{round.PlayerRemaining}/{DartsRound.MaxDarts}";
            }
        }

        static string CollectionPrompt(bool bust, bool near)
        {
            string instruction = near ? "Zober šípky • Modrý displej" : "Priblíž sa a zober šípky";
            return bust ? $"Prehodené  •  {instruction}" : instruction;
        }

        void SyncFrame()
        {
            if (!m_Overlay)
                return;

            m_PlayerDisplay.TickBlink();
            m_BotDisplay.TickBlink();
            int order = CasinoWalletHud.IsTopUpOpen ? UnderTopUpOrder : OverlayOrder;
            if (m_Overlay.sortingOrder != order)
                m_Overlay.sortingOrder = order;

            var size = new Vector2Int(Screen.width, Screen.height);
            Rect safe = Screen.safeArea;
            if (size.x <= 0 || size.y <= 0 || (size == m_ScreenSize && safe == m_ScreenSafeArea))
                return;

            m_ScreenSize = size;
            m_ScreenSafeArea = safe;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0, 0, size.x, size.y);

            m_SafeArea.anchorMin = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            m_SafeArea.anchorMax = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            m_SafeArea.offsetMin = m_SafeArea.offsetMax = Vector2.zero;
        }

        public void Dispose()
        {
            Canvas.willRenderCanvases -= SyncFrame;
            GameModeRequested = null;
            OpponentRequested = null;
            DifficultyRequested = null;
            ToggleRequested = null;
            CollectRequested = null;
            ReleaseCanvas(m_Overlay);
            ReleaseCanvas(m_Displays);
            ReleaseCanvas(m_Control);
            Release(m_SegmentSprite);
        }

        ControlButton CreateControl(string name, Transform parent, string text, float x, float y, float width, float height,
            float size, Action click)
        {
            var root = Centered(name, parent, x, y, width, height);
            var rim = Image(root, Brass);
            var face = Plate("Face", root, 0, 0, width - 6, height - 6, Color.white);
            var caption = Label("Caption", root, text, 0, 0, width - 14, height - 12, size, Ivory, FontStyles.Bold);
            return new ControlButton(AddButton(root, click, face), rim, caption);
        }

        TMP_Text Label(string name, Transform parent, string caption, float x, float y, float width, float height,
            float size, Color color, FontStyles fontStyle)
        {
            var label = Centered(name, parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            if (m_Font)
                label.font = m_Font;
            label.text = caption;
            label.color = color;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * .72f;
            label.fontStyle = fontStyle;
            label.enableAutoSizing = true;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.richText = false;
            return label;
        }

        static Canvas WorldCanvas(string name, Transform parent, Vector3 position, float width, float height)
        {
            var rect = Centered(name, parent, 0, 0, width, height);
            rect.SetLocalPositionAndRotation(position, Quaternion.Euler(0, 180, 0));
            rect.localScale = Vector3.one * .001f;
            var canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            rect.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            return canvas;
        }

        static UnityEngine.UI.Button AddButton(RectTransform target, Action action, UnityEngine.UI.Image face)
        {
            var button = target.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = face;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.interactable = false;
            button.onClick.AddListener(() => action());
            return button;
        }

        static Sprite MakeSegmentSprite()
        {
            var white = Texture2D.whiteTexture;
            var sprite = Sprite.Create(white, new Rect(0f, 0f, 1f, 1f), Center, 1f, 0, SpriteMeshType.FullRect);
            sprite.name = "Dartboard LED segment";
            sprite.OverrideGeometry(new Vector2[]
            {
                new(0, .5f), new(.16f, 1), new(.84f, 1), new(1, .5f), new(.84f, 0), new(.16f, 0)
            }, new ushort[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 });
            return sprite;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static RectTransform Centered(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = Center;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        static UnityEngine.UI.Image Plate(string name, Transform parent, float x, float y, float width, float height,
            Color color) => Image(Centered(name, parent, x, y, width, height), color);

        static UnityEngine.UI.Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void ReleaseCanvas(Canvas canvas)
        {
            if (canvas)
            {
                canvas.gameObject.SetActive(false);
                Release(canvas.gameObject);
            }
        }

        static void Release(UnityEngine.Object target)
        {
            if (!target)
                return;

            if (Application.isPlaying)
                UnityEngine.Object.Destroy(target);
            else
                UnityEngine.Object.DestroyImmediate(target);
        }

        sealed class ControlButton
        {
            readonly UnityEngine.UI.Button m_Button;
            readonly UnityEngine.UI.Image m_Rim;

            public TMP_Text Caption { get; }

            public ControlButton(UnityEngine.UI.Button button, UnityEngine.UI.Image rim, TMP_Text caption)
            {
                m_Button = button;
                m_Rim = rim;
                Caption = caption;
            }

            public void SetState(bool available, bool selected)
            {
                Color baseColor = selected ? Selected : Forest;
                m_Button.colors = new UnityEngine.UI.ColorBlock
                {
                    normalColor = baseColor,
                    highlightedColor = Color.Lerp(baseColor, Ivory, .24f),
                    pressedColor = Color.Lerp(baseColor, Ink, .54f),
                    selectedColor = baseColor,
                    disabledColor = selected ? Forest : Ink,
                    colorMultiplier = 1f,
                    fadeDuration = .12f
                };
                m_Button.interactable = available;
                m_Rim.raycastTarget = available;
                m_Rim.color = selected ? Gold : Brass;
                Caption.color = available || selected ? Ivory : Muted;
            }
        }

        sealed class ScoreDisplay
        {
            // A, B, C, D, E, F, G from the top LED clockwise, finishing at the middle.
            static readonly int[] DigitMasks = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
            static readonly Vector2[] SegmentCenters =
            {
                new(0, 32), new(19, 16), new(19, -16), new(0, -32), new(-19, -16), new(-19, 16), new(0, 0)
            };
            static readonly int[] PlaceValues = { 100, 10, 1 };

            readonly UnityEngine.UI.Image[,] m_Leds = new UnityEngine.UI.Image[3, 7];
            readonly UnityEngine.UI.Image m_Rim;
            readonly UnityEngine.UI.Button m_Collect;
            readonly Color m_Color;
            readonly Color m_Trace;
            int? m_Value;
            bool m_Winner;
            bool m_Blink;
            bool m_Bright;
            float m_BlinkStart;

            public ScoreDisplay(DartboardHud hud, Transform parent, string name, string label, float x, Color color,
                Color trace, Action collect = null)
            {
                m_Color = color;
                m_Trace = trace;
                var display = Centered(name, parent, x, -3, 244, 117);
                m_Rim = Image(display, Brass);
                Plate("Inset", display, 0, 0, 236, 109, DisplayBlack);
                hud.Label("Title", display, label, 0, 42, 202, 24, 22, color, FontStyles.Bold);
                var digits = Centered("Digits", display, 0, -9, 209, 72);
                for (int digit = 0; digit < 3; digit++)
                {
                    var digitRoot = Centered("Digit" + (digit + 1), digits, (digit - 1) * 63, 0, 49, 72);
                    for (int segment = 0; segment < SegmentCenters.Length; segment++)
                    {
                        Vector2 center = SegmentCenters[segment];
                        bool vertical = segment == 1 || segment == 2 || segment == 4 || segment == 5;
                        var led = Plate("Segment" + (char)('A' + segment), digitRoot, center.x, center.y,
                            vertical ? 27 : 33, 7, trace);
                        led.sprite = hud.m_SegmentSprite;
                        led.useSpriteMesh = true;
                        if (vertical)
                            led.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        m_Leds[digit, segment] = led;
                    }
                }

                if (collect != null)
                {
                    m_Collect = AddButton(display, collect, m_Rim);
                    m_Collect.transition = UnityEngine.UI.Selectable.Transition.None;
                }
            }

            public void Show(int? value, bool winner, bool blink)
            {
                if (m_Value == value && m_Winner == winner && m_Blink == blink)
                    return;

                if (m_Blink != blink || m_Winner != winner)
                {
                    m_BlinkStart = Time.unscaledTime;
                    m_Bright = true;
                }

                m_Value = value;
                m_Winner = winner;
                m_Blink = blink;
                DrawDigits();
            }

            public void TickBlink()
            {
                if (!m_Blink)
                    return;

                bool bright = Mathf.Repeat(Time.unscaledTime - m_BlinkStart, .96f) < .66f;
                if (m_Bright != bright)
                {
                    m_Bright = bright;
                    DrawDigits();
                }
            }

            public void SetCollectable(bool collectable)
            {
                if (!m_Collect)
                    return;

                m_Collect.interactable = collectable;
                m_Rim.raycastTarget = collectable;
                m_Rim.color = collectable ? PlayerBlue : Brass;
            }

            void DrawDigits()
            {
                Color lit = m_Winner ? Gold : m_Color;
                if (m_Blink && !m_Bright)
                    lit = Color.Lerp(m_Trace, lit, .12f);

                for (int digit = 0; digit < PlaceValues.Length; digit++)
                {
                    int mask = m_Value.HasValue ? DigitMasks[m_Value.Value / PlaceValues[digit] % 10] : 0;
                    for (int segment = 0; segment < SegmentCenters.Length; segment++)
                        m_Leds[digit, segment].color = (mask & (1 << segment)) != 0 ? lit : m_Trace;
                }
            }
        }
    }
}
