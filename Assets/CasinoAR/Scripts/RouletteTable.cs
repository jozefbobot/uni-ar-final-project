using System.Collections;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent, RequireComponent(typeof(RouletteWheel))]
    public sealed class RouletteTable : MonoBehaviour
    {
        const float Reach = 2.3f;
        static readonly Vector3 BoardCenter = new(.45f, .955f, 0f);

        [SerializeField] TMP_FontAsset m_Font;

        CasinoWallet m_Wallet;
        RouletteGame m_Game;
        RouletteWheel m_Wheel;
        RouletteHud m_Hud;
        Camera m_Camera;
        Coroutine m_Spin;
        int m_SpinNumber;
        bool m_Near;

        public void Configure(TMP_FontAsset font) => m_Font = font;

        void Awake()
        {
            m_Wallet = CasinoWallet.Shared;
            m_Game = new RouletteGame(m_Wallet);
            m_Wheel = GetComponent<RouletteWheel>();
            m_Wheel.Initialize(m_Font);
            m_Hud = new RouletteHud(transform, m_Font);
            m_Hud.BetRequested += PlaceBet;
            m_Hud.UndoRequested += Undo;
            m_Hud.ClearRequested += Clear;
            m_Hud.SpinRequested += StartSpin;
            m_Hud.CreditsRequested += OpenTopUp;
        }

        void OnEnable()
        {
            m_Game.Changed += Refresh;
            m_Wallet.CreditsChanged += WalletChanged;
            m_Hud.SetAvailable(false);
            Refresh();
        }

        void OnDisable()
        {
            m_Game.Changed -= Refresh;
            m_Wallet.CreditsChanged -= WalletChanged;
            m_Near = false;

            if (m_Spin != null)
            {
                StopCoroutine(m_Spin);
                m_Spin = null;
            }

            if (m_Game.IsSpinning)
            {
                if (m_Wheel)
                    m_Wheel.ShowResult(m_SpinNumber);
                m_Game.CompleteSpin();
            }
            else
                m_Game.CancelAndRefund();
        }

        void OnDestroy()
        {
            m_Game?.Dispose();
            m_Hud?.Dispose();
        }

        void Update()
        {
            if (!m_Camera)
            {
                m_Camera = Camera.main;
                m_Hud.SetCamera(m_Camera);
            }

            bool near = IsNear();
            if (near != m_Near)
            {
                m_Near = near;
                m_Hud.SetAvailable(near);
            }
        }

        bool IsNear()
        {
            if (!m_Camera)
                return false;

            Vector3 offset = m_Camera.transform.position - transform.TransformPoint(BoardCenter);
            offset.y = 0f;
            return offset.sqrMagnitude <= Reach * Reach;
        }

        bool CanInteract() => !CasinoWalletHud.IsTopUpOpen && IsNear();

        void PlaceBet(RouletteBet bet, int stake)
        {
            if (CanInteract())
                m_Game.TryPlaceBet(bet, stake);
        }

        void Undo()
        {
            if (CanInteract())
                m_Game.UndoLastBet();
        }

        void Clear()
        {
            if (CanInteract())
                m_Game.ClearBets();
        }

        void OpenTopUp()
        {
            if (CanInteract() && !m_Game.IsSpinning)
                CasinoWalletHud.OpenTopUp();
        }

        void StartSpin()
        {
            if (!CanInteract() || !m_Game.TryBeginSpin(out m_SpinNumber))
                return;

            m_Spin = StartCoroutine(Spin());
        }

        IEnumerator Spin()
        {
            yield return m_Wheel.Spin(m_SpinNumber);
            m_Spin = null;
            m_Game.CompleteSpin();
        }

        void WalletChanged(int _) => Refresh();
        void Refresh() => m_Hud.Refresh(m_Game);
    }
}
