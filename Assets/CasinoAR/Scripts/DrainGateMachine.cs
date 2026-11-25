using System.Collections;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent, RequireComponent(typeof(DrainGateCabinetArt), typeof(DrainGateAudio),
        typeof(DrainGateCelebration))]
    public sealed class DrainGateMachine : MonoBehaviour
    {
        const float Reach = 2.4f;
        const int ThunderWinMultiplier = 2;
        const int LightningWinMultiplier = 3;
        const int MajorWinMultiplier = 5;

        [SerializeField] TMP_FontAsset m_Font;

        CasinoWallet m_Wallet;
        DrainGateGame m_Game;
        DrainGateHud m_Hud;
        DrainGateCabinetArt m_Cabinet;
        DrainGateAudio m_Sound;
        DrainGateCelebration m_Celebration;
        Camera m_Camera;
        Coroutine m_Animation;
        DrainGateSpin m_ActiveSpin;
        bool m_Near;

        public void Configure(TMP_FontAsset font) => m_Font = font;

        void Awake()
        {
            m_Wallet = CasinoWallet.Shared;
            m_Game = new DrainGateGame(m_Wallet);
            m_Cabinet = GetComponent<DrainGateCabinetArt>();
            m_Cabinet.Initialize(m_Font);
            m_Sound = GetComponent<DrainGateAudio>();
            m_Celebration = GetComponent<DrainGateCelebration>();
            m_Hud = new DrainGateHud(transform, m_Font);
            m_Hud.StakeRequested += SetStake;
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
            if (paused && m_Game != null)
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

            Vector3 offset = m_Camera.transform.position - transform.position;
            offset.y = 0;
            return offset.sqrMagnitude <= Reach * Reach;
        }

        bool CanInteract() => !CasinoWalletHud.IsTopUpOpen && IsNear();

        void SetStake(int direction)
        {
            if (CanInteract())
                m_Game.AdjustStake(direction);
        }

        void StartSpin()
        {
            if (!CanInteract() || !m_Game.TryStartSpin(out var spin))
                return;

            m_ActiveSpin = spin;
            if (!isActiveAndEnabled)
            {
                FinishInterruptedSpin();
                return;
            }
            m_Celebration.Hide();
            m_Sound.Stop();
            m_Cabinet.SetActiveSpin(true);
            m_Animation = StartCoroutine(AnimateSpin(spin));
        }

        IEnumerator AnimateSpin(DrainGateSpin spin)
        {
            yield return m_Hud.Animate(spin, m_Sound.PlayLanding, m_Sound.PlayMatch);
            m_Animation = null;
            m_ActiveSpin = null;
            m_Game.CompleteSpin();
            m_Cabinet.SetActiveSpin(false);
            bool bonus = spin.FreeTurnsAwarded > 0;
            int payout = m_Game.LastPayout;
            if (payout > 0 || bonus)
                m_Cabinet.ShowWin(bonus);

            if (payout >= spin.Stake * MajorWinMultiplier)
            {
                m_Celebration.Show();
                m_Sound.PlayStorm();
            }
            else if (payout >= spin.Stake * LightningWinMultiplier)
                m_Sound.PlayLightning();
            else if (payout >= spin.Stake * ThunderWinMultiplier)
                m_Sound.PlayThunder();
        }

        void FinishInterruptedSpin()
        {
            m_Sound.Stop();
            m_Celebration.Hide();
            if (!m_Game.IsSpinning)
                return;

            if (m_Animation != null)
            {
                StopCoroutine(m_Animation);
                m_Animation = null;
            }
            var spin = m_ActiveSpin;
            m_ActiveSpin = null;
            if (spin != null)
                m_Hud.ShowResult(spin);
            m_Game.CompleteSpin();
            m_Cabinet.SetActiveSpin(false);
        }

        void WalletChanged(int _) => Refresh();
        void Refresh() => m_Hud.Refresh(m_Game, m_Near);
    }
}
