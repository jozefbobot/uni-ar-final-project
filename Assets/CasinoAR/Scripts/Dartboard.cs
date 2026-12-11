using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace CasinoAR
{
    [DisallowMultipleComponent, RequireComponent(typeof(DartboardArt))]
    public sealed class Dartboard : MonoBehaviour
    {
        const float StartReach = 4f;
        const float CollectionReach = 1.35f;
        const float LaunchSpeed = 12.5f;
        const float LaunchOffset = .18f;
        const float FlightLimit = 1.25f;
        const float TapLimit = .45f;
        const float BotThrowInterval = 1f;
        const float BotCollectionDelay = 1f;
        static readonly Vector3 Gravity = new(0, -9.81f, 0);

        [SerializeField] TMP_FontAsset m_Font;

        static Dartboard s_ActiveBoard;
        public static bool IsPlaying => s_ActiveBoard != null;

        readonly DartsRound m_Round = new();
        readonly List<Transform> m_LandedDarts = new(DartsRound.MaxDarts);
        readonly List<RaycastResult> m_UiHits = new();
        readonly System.Random m_BotRandom = new();
        DartboardArt m_Art;
        DartboardHud m_Hud;
        DartboardImpactAudio m_Impact;
        XRGrabInteractable m_ScaleGrab;
        Camera m_Camera;
        Coroutine m_BotTurn;
        Transform m_FlyingDart;
        Vector3 m_Velocity;
        float m_FlightTime;
        ButtonControl m_TapControl;
        Vector2 m_PressPosition;
        float m_PressTime;
        bool m_CanToggle;
        bool m_CanCollect;
        int m_GameMode = 501;
        bool m_VersusBot;
        DartsBotDifficulty m_Difficulty = DartsBotDifficulty.Medium;

        public void Configure(TMP_FontAsset font) => m_Font = font;

        void Awake()
        {
            m_ScaleGrab = GetComponent<XRGrabInteractable>();
            m_Art = GetComponent<DartboardArt>();
            m_Art.Initialize(m_Font);
            m_Hud = new DartboardHud(transform, m_Font);
            m_Hud.GameModeRequested += SelectMode;
            m_Hud.OpponentRequested += SelectOpponent;
            m_Hud.DifficultyRequested += SelectDifficulty;
            m_Hud.ToggleRequested += Toggle;
            m_Hud.CollectRequested += CollectDarts;
            m_Impact = new DartboardImpactAudio(transform);
            Refresh();
        }

        void OnDisable() => StopMatch();

        void OnDestroy()
        {
            m_Impact?.Dispose();
            m_Hud?.Dispose();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                StopMatch();
        }

        void Update()
        {
            if (!m_Camera)
            {
                m_Camera = Camera.main;
                m_Hud.SetCamera(m_Camera);
            }

            if (CanToggle() != m_CanToggle || CanCollect() != m_CanCollect)
                Refresh();

            if (!m_Round.IsActive)
                return;

            if (m_FlyingDart)
                StepFlight(Time.deltaTime);
            if (m_Round.Phase == DartsPhase.PlayerThrowing)
                ReadTap();
            else
                m_TapControl = null;
        }

        bool CanToggle()
        {
            if (!isActiveAndEnabled || !m_Camera || CasinoWalletHud.IsTopUpOpen)
                return false;
            if (m_Round.IsActive)
                return true;
            Vector3 view = m_Camera.transform.position - transform.position;
            return !IsPlaying && view.sqrMagnitude <= StartReach * StartReach
                && Vector3.Dot(view, transform.forward) > 0f;
        }

        bool CanCollect()
        {
            if (m_Round.Phase != DartsPhase.PlayerCollecting || !CanToggle())
                return false;

            Vector3 offset = m_Camera.transform.position - transform.position;
            return offset.sqrMagnitude <= CollectionReach * CollectionReach
                && Vector3.Dot(offset, transform.forward) > 0f;
        }

        bool CanConfigure() => !m_Round.IsActive && CanToggle();

        void SelectMode(int score)
        {
            if (!CanConfigure() || (score != 301 && score != 501))
                return;

            m_GameMode = score;
            Refresh();
        }

        void SelectOpponent(bool versusBot)
        {
            if (!CanConfigure())
                return;

            m_VersusBot = versusBot;
            Refresh();
        }

        void SelectDifficulty(DartsBotDifficulty difficulty)
        {
            if (!CanConfigure() || !m_VersusBot)
                return;

            m_Difficulty = difficulty;
            Refresh();
        }

        void Toggle()
        {
            if (!CanToggle())
                return;

            if (m_Round.IsActive)
                StopMatch();
            else if (m_Round.Start(m_GameMode, m_VersusBot))
            {
                s_ActiveBoard = this;
                if (m_ScaleGrab)
                    m_ScaleGrab.enabled = false;
                Refresh();
            }
        }

        void StopMatch()
        {
            if (m_BotTurn != null)
            {
                StopCoroutine(m_BotTurn);
                m_BotTurn = null;
            }
            m_Impact?.Stop();
            if (s_ActiveBoard == this)
                s_ActiveBoard = null;
            m_TapControl = null;
            ClearDarts();
            if (m_Round.Stop())
            {
                if (m_ScaleGrab)
                    m_ScaleGrab.enabled = true;
                Refresh();
            }
        }

        void CollectDarts()
        {
            if (!CanCollect() || !m_Round.CollectPlayerDarts())
                return;

            ClearDarts();
            Refresh();
            if (m_Round.Phase == DartsPhase.BotThrowing)
                m_BotTurn = StartCoroutine(PlayBotTurn());
        }

        IEnumerator PlayBotTurn()
        {
            while (m_Round.Phase == DartsPhase.BotThrowing)
            {
                yield return new WaitForSecondsRealtime(BotThrowInterval);
                var hit = DartsBot.ChooseHit(m_Round.BotScore, m_Round.BotRemaining, m_Difficulty, m_BotRandom);
                if (!m_Round.ThrowBot(hit))
                    break;

                if (hit is Vector2 target && DartsRound.ScoreHit(target) > 0)
                    PlaceBotDart(target);
                Refresh();
            }

            if (m_Round.Phase == DartsPhase.BotCollecting)
            {
                yield return new WaitForSecondsRealtime(BotCollectionDelay);
                if (m_Round.CompleteBotTurn())
                {
                    ClearDarts();
                    Refresh();
                }
            }

            m_BotTurn = null;
        }

        void PlaceBotDart(Vector2 hit)
        {
            var dart = m_Art.CreateDart(transform, isBot: true);
            var point = transform.TransformPoint(new Vector3(-hit.x, hit.y, DartboardArt.FaceZ));
            var direction = transform.TransformDirection(new Vector3(-hit.x * .35f, -.12f + hit.y * .18f, -1f));
            dart.SetPositionAndRotation(point - transform.forward * .006f, Quaternion.LookRotation(direction));
            m_LandedDarts.Add(dart);
            m_Impact.Play(point);
        }

        void ReadTap()
        {
            var screen = Touchscreen.current;
            if (screen != null)
            {
                int touchesDown = 0;
                foreach (var contact in screen.touches)
                {
                    if (!contact.press.isPressed || ++touchesDown < 2)
                        continue;

                    m_TapControl = null;
                    return;
                }
            }

            var touch = screen?.primaryTouch;
            if (m_TapControl == null)
            {
                if (touch != null && touch.press.wasPressedThisFrame && touch.isInProgress)
                    TrackTap(touch.press, touch.position.ReadValue());
                else if (Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame)
                    TrackTap(mouse.leftButton, mouse.position.ReadValue());
                return;
            }

            if (m_TapControl.isPressed)
                return;

            var control = m_TapControl;
            m_TapControl = null;
            if (!control.wasReleasedThisFrame || Time.unscaledTime - m_PressTime > TapLimit)
                return;
            if (control.parent is TouchControl releasedTouch
                && releasedTouch.phase.ReadValue() != UnityEngine.InputSystem.TouchPhase.Ended)
                return;

            Vector2 release = control.parent is TouchControl endedTouch ? endedTouch.position.ReadValue()
                : ((Mouse)control.device).position.ReadValue();
            float tolerance = Mathf.Max(16f, Mathf.Min(Screen.width, Screen.height) * .026f);
            if ((release - m_PressPosition).sqrMagnitude <= tolerance * tolerance && !IsOverUi(release))
                ThrowDart();
        }

        void TrackTap(ButtonControl control, Vector2 position)
        {
            if (!m_Round.IsInFlight && !IsOverUi(position))
            {
                m_TapControl = control;
                m_PressPosition = position;
                m_PressTime = Time.unscaledTime;
            }
        }

        bool IsOverUi(Vector2 position)
        {
            var events = EventSystem.current;
            if (events == null)
                return false;

            m_UiHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = position }, m_UiHits);
            foreach (var hit in m_UiHits)
                if (hit.module is GraphicRaycaster)
                    return true;
            return false;
        }

        void ThrowDart()
        {
            if (!m_Camera || CasinoWalletHud.IsTopUpOpen || !m_Round.TryThrow())
                return;

            var aim = m_Camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var launch = m_Camera.transform.position + aim.direction * LaunchOffset;
            m_Velocity = aim.direction * LaunchSpeed;
            m_FlyingDart = m_Art.CreateDart(transform);
            m_FlyingDart.SetPositionAndRotation(launch, Quaternion.LookRotation(aim.direction));
            m_FlightTime = 0f;
            Refresh();
        }

        void StepFlight(float delta)
        {
            Vector3 start = m_FlyingDart.position;
            Vector3 end = start + m_Velocity * delta + .5f * Gravity * delta * delta;
            m_Velocity += Gravity * delta;
            m_FlightTime += delta;
            Vector3 face = transform.TransformPoint(new Vector3(0f, 0f, DartboardArt.FaceZ));
            Vector3 normal = transform.forward;
            float before = Vector3.Dot(start - face, normal);
            float after = Vector3.Dot(end - face, normal);

            // Test the swept dart tip so a fast throw still registers on thin geometry.
            if (before > 0f && after <= 0f)
            {
                Vector3 point = Vector3.LerpUnclamped(start, end, before / (before - after));
                Vector3 local = transform.InverseTransformPoint(point);
                var hit = new Vector2(-local.x, local.y);
                m_FlyingDart.SetPositionAndRotation(point - normal * .006f, Quaternion.LookRotation(m_Velocity));
                FinishThrow(hit);
            }
            else if (m_FlightTime >= FlightLimit || before <= 0f)
                FinishThrow(null);
            else
                m_FlyingDart.SetPositionAndRotation(end, Quaternion.LookRotation(m_Velocity));
        }

        void FinishThrow(Vector2? hit)
        {
            m_Round.CompleteThrow(hit);
            if (hit is Vector2 target && DartsRound.ScoreHit(target) > 0)
            {
                m_LandedDarts.Add(m_FlyingDart);
                m_Impact.Play(m_FlyingDart.position);
            }
            else
                Destroy(m_FlyingDart.gameObject);
            m_FlyingDart = null;
            Refresh();
        }

        void ClearDarts()
        {
            if (m_FlyingDart)
                Destroy(m_FlyingDart.gameObject);
            m_FlyingDart = null;
            foreach (var dart in m_LandedDarts)
                if (dart)
                    Destroy(dart.gameObject);
            m_LandedDarts.Clear();
        }

        void Refresh()
        {
            m_CanToggle = CanToggle();
            m_CanCollect = CanCollect();
            m_Hud?.Refresh(m_Round, m_GameMode, m_VersusBot, m_Difficulty, m_CanToggle, m_CanCollect);
        }
    }
}
