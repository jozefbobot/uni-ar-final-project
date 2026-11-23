using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class BlackjackTable : MonoBehaviour
    {
        const float Reach = 2.3f;
        const float CardFaceHeight = .003f;
        const float CardSuitOffset = .035f;
        static readonly Color32 Ink = new(28, 33, 33, 255);
        static readonly Color32 Burgundy = new(156, 34, 50, 255);
        static readonly Color32 Ivory = new(250, 243, 222, 255);

        [SerializeField] TMP_FontAsset m_Font;
        [SerializeField] Material m_CardMaterial;
        [SerializeField] Transform m_DealerCards;
        [SerializeField] Transform m_PlayerCards;
        [SerializeField] Canvas m_PlayCanvas;
        [SerializeField] Canvas m_BetCanvas;
        [SerializeField] UnityEngine.UI.Button m_PlayButton;
        [SerializeField] UnityEngine.UI.Button m_BetButton;
        [SerializeField] TMP_Text m_PlayLabel;
        [SerializeField] TMP_Text m_BetLabel;

        BlackjackGame m_Game;
        BlackjackHud m_Hud;
        CasinoWallet m_Wallet;
        Camera m_Camera;
        MaterialPropertyBlock m_CardColors;
        int m_Bet = 10;
        bool m_Near;
        readonly Dictionary<int, CardView> m_Cards = new();
        readonly HashSet<int> m_VisibleCards = new();
        readonly List<int> m_RemovedCards = new();

        sealed class CardView
        {
            public Transform Transform;
            public TextMeshPro Rank;
            public TextMeshPro Suit;
            public MeshRenderer Surface;
            public Coroutine Animation;
        }

        public void Configure(TMP_FontAsset font, Material cardMaterial, Transform dealerCards, Transform playerCards,
            Canvas playCanvas, UnityEngine.UI.Button playButton, TMP_Text playLabel,
            Canvas betCanvas, UnityEngine.UI.Button betButton, TMP_Text betLabel)
        {
            m_Font = font;
            m_CardMaterial = cardMaterial;
            m_DealerCards = dealerCards;
            m_PlayerCards = playerCards;
            m_PlayCanvas = playCanvas;
            m_PlayButton = playButton;
            m_PlayLabel = playLabel;
            m_BetCanvas = betCanvas;
            m_BetButton = betButton;
            m_BetLabel = betLabel;
        }

        void Awake()
        {
            m_Wallet = CasinoWallet.Shared;
            m_Game = new BlackjackGame(m_Wallet);
            m_CardColors = new MaterialPropertyBlock();
            m_Hud = new BlackjackHud(transform, m_Font);
            m_Hud.CreditsRequested += OpenTopUp;
            m_Hud.BetSelected += ChangeBet;
            m_Hud.DoubleRequested += () => Play(m_Game.Double);
            m_Hud.SplitRequested += () => Play(m_Game.Split);
            m_PlayButton.onClick.AddListener(PressPlay);
            m_BetButton.onClick.AddListener(PressBet);
            SizeFrontControl(m_PlayCanvas, m_PlayLabel);
            SizeFrontControl(m_BetCanvas, m_BetLabel);

            var title = transform.Find("Table title");
            if (title)
                title.gameObject.SetActive(false);

            Refresh();
        }

        void OnEnable()
        {
            m_Wallet.CreditsChanged += OnCreditsChanged;
            RefreshControls();
        }

        void OnDisable()
        {
            m_Wallet.CreditsChanged -= OnCreditsChanged;
            m_Near = false;
            m_Hud.Close();
        }

        void OnDestroy() => m_Hud?.Dispose();

        static void SizeFrontControl(Canvas canvas, TMP_Text label)
        {
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(247f, 93f);
            label.fontSize = 30f;
        }

        void Update()
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
                m_PlayCanvas.worldCamera = m_Camera;
                m_BetCanvas.worldCamera = m_Camera;
                m_Hud.SetCamera(m_Camera);
            }

            bool near = IsNear();
            if (near == m_Near)
                return;

            m_Near = near;
            if (m_Near)
                m_Hud.Open(false);
            else
                m_Hud.Close();
            RefreshControls();
        }

        bool IsNear()
        {
            if (m_Camera == null)
                return false;
            var offset = m_Camera.transform.position - transform.position;
            offset.y = 0;
            return offset.sqrMagnitude <= Reach * Reach;
        }

        bool CanInteract() => !CasinoWalletHud.IsTopUpOpen && IsNear();

        void PressPlay()
        {
            if (m_Game.IsRoundActive)
                Play(m_Game.Hit);
            else
                Deal();
        }

        void PressBet()
        {
            if (!CanInteract())
                return;
            if (m_Game.IsRoundActive)
                Play(m_Game.Stand);
            else
                m_Hud.Open(!m_Hud.ShowBets);
        }

        void ChangeBet(int bet)
        {
            if (!CanInteract() || m_Game.IsRoundActive)
                return;
            m_Bet = bet;
            RefreshControls();
        }

        void Deal()
        {
            if (!CanInteract() || m_Game.IsRoundActive || m_Game.Credits < m_Bet)
                return;
            foreach (var card in m_Cards.Values)
                RemoveCard(card);
            m_Cards.Clear();
            Play(() => m_Game.TryStart(m_Bet));
        }

        void OpenTopUp()
        {
            if (!CanInteract() || m_Game.IsRoundActive)
                return;
            CasinoWalletHud.OpenTopUp();
        }

        void Play(Func<bool> action)
        {
            if (!CanInteract() || !action())
                return;
            Refresh();
            Debug.Log($"[CasinoAR] Blackjack. {m_Game.Message} Credits: {m_Game.Credits}.");
        }

        void OnCreditsChanged(int _) => RefreshControls();

        void RefreshControls()
        {
            bool playing = m_Game.IsRoundActive;
            m_PlayButton.interactable = m_Near && (playing ? m_Game.CanHit : m_Game.Credits >= m_Bet);
            m_BetButton.interactable = m_Near && (!playing || m_Game.CanStand);
            if (!m_Near)
                m_PlayLabel.text = "PRÍĎ BLIŽŠIE";
            else if (playing)
                m_PlayLabel.text = "POTIAHNUŤ";
            else
                m_PlayLabel.text = m_Game.Hands.Count > 0 ? "ĎALŠIE KOLO" : "HRAŤ";
            m_BetLabel.text = playing ? "ZOSTAŤ" : $"STÁVKA  {m_Bet}";
            m_Hud.Refresh(m_Game, m_Bet);
        }

        void Refresh()
        {
            RefreshControls();
            m_VisibleCards.Clear();
            ShowHand(m_Game.DealerCards, m_DealerCards.localPosition, 1.04f, !m_Game.RevealDealer);
            for (int i = 0; i < m_Game.Hands.Count; i++)
            {
                bool split = m_Game.Hands.Count > 1;
                var center = m_PlayerCards.localPosition + Vector3.right * (split ? (i == 0 ? -.325f : .325f) : 0f);
                ShowHand(m_Game.Hands[i].Cards, center, split ? .55f : 1.04f, false);
            }

            m_RemovedCards.Clear();
            foreach (var entry in m_Cards)
                if (!m_VisibleCards.Contains(entry.Key))
                    m_RemovedCards.Add(entry.Key);
            foreach (int key in m_RemovedCards)
            {
                RemoveCard(m_Cards[key]);
                m_Cards.Remove(key);
            }
        }

        void RemoveCard(CardView view)
        {
            if (view.Animation != null)
                StopCoroutine(view.Animation);
            Destroy(view.Transform.gameObject);
        }

        void ShowHand(IReadOnlyList<BlackjackGame.Card> hand, Vector3 center, float width, bool hideSecond)
        {
            if (hand.Count == 0)
                return;
            float spacing = Mathf.Min(.135f, width / hand.Count);
            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                int key = card.Suit * 13 + card.Rank;
                m_VisibleCards.Add(key);
                var position = center + new Vector3(
                    (i - (hand.Count - 1) * .5f) * spacing, i * .0015f, 0);
                if (!m_Cards.TryGetValue(key, out var view))
                {
                    view = CreateCard();
                    m_Cards.Add(key, view);
                    view.Transform.localPosition = m_DealerCards.localPosition + new Vector3(-.45f, .04f, 0);
                }

                bool hidden = hideSecond && i == 1;
                Color32 ink = card.IsRed ? Burgundy : Ink;
                view.Rank.enabled = !hidden;
                view.Rank.text = hidden ? string.Empty : card.RankLabel;
                view.Rank.color = ink;
                view.Suit.text = hidden ? "♦" : card.SuitSymbol;
                view.Suit.color = hidden ? Ivory : ink;
                view.Suit.transform.localPosition = new Vector3(0f, CardFaceHeight, hidden ? 0f : CardSuitOffset);
                m_CardColors.SetColor("_BaseColor", hidden ? Burgundy : Ivory);
                view.Surface.SetPropertyBlock(m_CardColors);
                if (view.Animation != null)
                    StopCoroutine(view.Animation);
                view.Animation = StartCoroutine(SlideCard(view.Transform, position, .045f * i));
            }
        }

        CardView CreateCard()
        {
            var card = new GameObject("PlayingCard");
            card.transform.SetParent(transform, false);
            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.transform.SetParent(card.transform, false);
            surface.transform.localScale = new Vector3(.112f, .003f, .154f);
            var collider = surface.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = m_CardMaterial;

            return new CardView
            {
                Transform = card.transform,
                Rank = CreateCardLabel(card.transform, "CardRank", -.034f, 72f, FontStyles.Bold),
                Suit = CreateCardLabel(card.transform, "CardSuit", CardSuitOffset, 64f, FontStyles.Normal),
                Surface = renderer
            };
        }

        TextMeshPro CreateCardLabel(Transform parent, string name, float depth, float size, FontStyles style)
        {
            var face = new GameObject(name);
            face.transform.SetParent(parent, false);
            face.transform.localPosition = new Vector3(0f, CardFaceHeight, depth);
            face.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.back);
            face.transform.localScale = Vector3.one * .01f;
            var label = face.AddComponent<TextMeshPro>();
            label.font = m_Font;
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(10.8f, 6.6f);
            return label;
        }

        static IEnumerator SlideCard(Transform card, Vector3 target, float delay)
        {
            if (delay > 0)
                yield return new WaitForSecondsRealtime(delay);
            var start = card.localPosition;
            for (float elapsed = 0; elapsed < .22f; elapsed += Time.unscaledDeltaTime)
            {
                card.localPosition = Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / .22f));
                yield return null;
            }
            card.localPosition = target;
        }
    }
}
