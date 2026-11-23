using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent, RequireComponent(typeof(GreyhoundTrackVisuals))]
    public sealed class GreyhoundRaceTrack : MonoBehaviour
    {
        const float Reach = 2.3f;

        [SerializeField] TMP_FontAsset m_Font;

        CasinoWallet m_Wallet;
        GreyhoundRace m_Race;
        GreyhoundTrackVisuals m_Visuals;
        GreyhoundRaceHud m_Hud;
        IReadOnlyList<int> m_RunningOrder;
        Coroutine m_Animation;
        Camera m_Camera;
        bool m_Near;

        public void Configure(TMP_FontAsset font) => m_Font = font;

        void Awake()
        {
            m_Wallet = CasinoWallet.Shared;
            m_Race = new GreyhoundRace(m_Wallet);
            m_Visuals = GetComponent<GreyhoundTrackVisuals>();
            m_Visuals.Initialize(m_Font);
            m_Hud = new GreyhoundRaceHud(transform, m_Font);
            m_Hud.RunnerRequested += SelectRunner;
            m_Hud.StakeRequested += SelectStake;
            m_Hud.StartRequested += StartRace;
            m_Hud.CreditsRequested += OpenTopUp;
        }

        void OnEnable()
        {
            m_Race.Changed += Refresh;
            m_Wallet.CreditsChanged += WalletChanged;
            m_Hud.SetAvailable(false);
            Refresh();
        }

        void OnDisable()
        {
            m_Race.Changed -= Refresh;
            m_Wallet.CreditsChanged -= WalletChanged;
            m_Near = false;
            FinishInterruptedRace();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && m_Race?.IsRacing == true)
                FinishInterruptedRace();
        }

        void FinishInterruptedRace()
        {
            if (!m_Race.IsRacing)
                return;

            if (m_Animation != null)
            {
                StopCoroutine(m_Animation);
                m_Animation = null;
            }
            var finishOrder = m_RunningOrder;
            m_RunningOrder = null;
            m_Race.CompleteRace();
            if (m_Visuals)
                m_Visuals.ShowFinish(finishOrder);
        }

        void OnDestroy()
        {
            m_Race?.Dispose();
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
            Vector3 offset = m_Camera.transform.position - transform.TransformPoint(GreyhoundRaceHud.ConsoleCenter);
            offset.y = 0f;
            return offset.sqrMagnitude <= Reach * Reach;
        }

        bool CanInteract() => !CasinoWalletHud.IsTopUpOpen && IsNear();

        void SelectRunner(int number)
        {
            if (CanInteract())
                m_Race.SelectRunner(number);
        }

        void SelectStake(int amount)
        {
            if (CanInteract())
                m_Race.SelectStake(amount);
        }

        void OpenTopUp()
        {
            if (CanInteract() && !m_Race.IsRacing)
                CasinoWalletHud.OpenTopUp();
        }

        void StartRace()
        {
            if (!CanInteract() || !m_Race.TryStart(out var finishOrder))
                return;

            m_RunningOrder = finishOrder;
            m_Animation = StartCoroutine(AnimateRace(finishOrder));
        }

        IEnumerator AnimateRace(IReadOnlyList<int> finishOrder)
        {
            yield return m_Visuals.AnimateRace(finishOrder);
            m_Animation = null;
            m_RunningOrder = null;
            m_Race.CompleteRace();
        }

        void WalletChanged(int _) => Refresh();
        void Refresh() => m_Hud.Refresh(m_Race);
    }
}
