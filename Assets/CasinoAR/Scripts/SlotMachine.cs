using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent, RequireComponent(typeof(SlotMachineReels), typeof(SlotMachineEffects))]
    public sealed class SlotMachine : MonoBehaviour
    {
        const float Reach = 2.3f;

        [SerializeField] TMP_FontAsset m_Font;

        CasinoWallet m_Wallet;
        SlotMachineGame m_Game;
        SlotMachineHud m_Hud;
        SlotMachineReels m_Reels;
        SlotMachineEffects m_Effects;
        IReadOnlyList<SlotSymbol> m_Outcome;
        Coroutine m_SpinAnimation;
        Camera m_Camera;
        bool m_Near;

        public void Configure(TMP_FontAsset font) => m_Font = font;

        void Awake()
        {
            m_Wallet = CasinoWallet.Shared;
            m_Game = new SlotMachineGame(m_Wallet);
            m_Reels = GetComponent<SlotMachineReels>();
            m_Effects = GetComponent<SlotMachineEffects>();
            m_Reels.Initialize(m_Font);
            m_Effects.Initialize();
            m_Hud = new SlotMachineHud(transform, m_Font);
            m_Hud.StakeRequested += AdjustStake;
            m_Hud.SpinRequested += StartSpin;
        }

        void OnEnable()
        {
            m_Game.Changed += Refresh;
            m_Wallet.CreditsChanged += WalletChanged;
            Refresh();
        }

        void OnDisable()
        {
            m_Game.Changed -= Refresh;
            m_Wallet.CreditsChanged -= WalletChanged;
            m_Near = false;
            FinishInterruptedSpin();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && m_Game?.IsSpinning == true)
                FinishInterruptedSpin();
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
                Refresh();
            }
        }

        bool IsNear()
        {
            if (!m_Camera)
                return false;
            Vector3 offset = m_Camera.transform.position - transform.TransformPoint(SlotMachineHud.DeckCenter);
            offset.y = 0f;
            return offset.sqrMagnitude <= Reach * Reach;
        }

        bool CanInteract() => !CasinoWalletHud.IsTopUpOpen && IsNear();

        void AdjustStake(int direction)
        {
            if (CanInteract())
                m_Game.AdjustStake(direction);
        }

        void StartSpin()
        {
            if (!CanInteract() || !m_Game.TryStartSpin(out var outcome))
                return;

            m_Outcome = outcome;
            m_Effects.PlaySpin();
            m_SpinAnimation = StartCoroutine(AnimateSpin(outcome));
        }

        IEnumerator AnimateSpin(IReadOnlyList<SlotSymbol> outcome)
        {
            yield return m_Reels.Animate(outcome, m_Effects.PlayReelStop);
            m_SpinAnimation = null;
            m_Outcome = null;
            if (m_Game.CompleteSpin())
                m_Effects.CompleteSpin(m_Game.LastPayout > 0);
        }

        void FinishInterruptedSpin()
        {
            if (!m_Game.IsSpinning)
                return;

            if (m_SpinAnimation != null)
            {
                StopCoroutine(m_SpinAnimation);
                m_SpinAnimation = null;
            }
            var outcome = m_Outcome;
            m_Outcome = null;
            m_Game.CompleteSpin();
            if (m_Reels)
                m_Reels.ShowResult(outcome);
            if (m_Effects)
                m_Effects.StopSpin();
        }

        void WalletChanged(int _) => Refresh();
        void Refresh() => m_Hud.Refresh(m_Game, m_Near);
    }
}
