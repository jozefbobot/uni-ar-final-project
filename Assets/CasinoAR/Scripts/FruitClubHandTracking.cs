using UnityEngine;

#if UNITY_IOS && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARKit;
#endif

namespace CasinoAR
{
    /// <summary>Reads Vision landmarks from the same camera session that renders AR.</summary>
    sealed class FruitClubHandTracking
    {
        public static bool IsSupported
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public bool IsRunning { get; private set; }
        public bool HasPose { get; private set; }

#if UNITY_IOS && !UNITY_EDITOR
        const float FrameInterval = 1f / 24f;
        const float LostAfter = .25f;
        const float MinimumConfidence = .35f;
        static int s_Generation;

        ARSession m_Session;
        int m_Generation;
        int m_Width;
        int m_Height;
        ScreenOrientation m_Orientation;
        float m_NextFrame;
        float m_LastPose;

        [StructLayout(LayoutKind.Sequential)]
        struct Landmark
        {
            public float X, Y, Confidence;

            public bool IsValid => Confidence >= MinimumConfidence && float.IsFinite(X) && float.IsFinite(Y);
            public Vector2 Pixels(int width, int height) => new(X * width, Y * height);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Sample
        {
            public double Time;
            public int HasHand, Reserved;
            public Landmark Wrist, IndexBase, IndexMiddle, IndexDistal, IndexTip, MiddleBase, RingBase, LittleBase;

            public bool IsValid => HasHand != 0 && Wrist.IsValid && IndexBase.IsValid && IndexMiddle.IsValid
                && IndexDistal.IsValid && IndexTip.IsValid && MiddleBase.IsValid && LittleBase.IsValid
                && IndexTip.X >= 0f && IndexTip.X <= 1f && IndexTip.Y >= 0f && IndexTip.Y <= 1f;
        }

        [DllImport("__Internal")]
        static extern void FruitClubHandVision_Submit(IntPtr session, int orientation, float width, float height, int generation);

        [DllImport("__Internal")]
        static extern int FruitClubHandVision_Poll(int generation, out Sample output);

        [DllImport("__Internal")]
        static extern void FruitClubHandVision_Reset(int generation);
#endif

        public void Start()
        {
            if (!IsSupported || IsRunning)
                return;

            IsRunning = true;
#if UNITY_IOS && !UNITY_EDITOR
            ResetStream();
#endif
        }

        public void Stop()
        {
            if (!IsRunning)
                return;

            IsRunning = false;
            HasPose = false;
#if UNITY_IOS && !UNITY_EDITOR
            FruitClubHandVision_Reset(++s_Generation);
#endif
        }

        public bool TryReadPose(out FruitClubHandPose pose)
        {
            pose = default;
#if UNITY_IOS && !UNITY_EDITOR
            if (!IsRunning || ARSession.state != ARSessionState.SessionTracking)
            {
                HasPose = false;
                return false;
            }

            if (!m_Session)
                m_Session = UnityEngine.Object.FindFirstObjectByType<ARSession>();
            if (!m_Session || m_Session.subsystem is not ARKitSessionSubsystem session || !session.running)
            {
                HasPose = false;
                return false;
            }

            if (m_Width != Screen.width || m_Height != Screen.height || m_Orientation != Screen.orientation)
                ResetStream();
            float now = Time.unscaledTime;
            if (now >= m_NextFrame && m_Width > 0 && m_Height > 0)
            {
                m_NextFrame = now + FrameInterval;
                FruitClubHandVision_Submit(session.nativePtr, 0, m_Width, m_Height, m_Generation);
            }

            if (FruitClubHandVision_Poll(m_Generation, out var sample) == 0)
            {
                if (now - m_LastPose >= LostAfter)
                    HasPose = false;
                return false;
            }

            HasPose = sample.IsValid;
            if (!HasPose)
                return false;

            m_LastPose = now;
            pose = new FruitClubHandPose(sample.Time, sample.Wrist.Pixels(m_Width, m_Height),
                sample.IndexBase.Pixels(m_Width, m_Height), sample.IndexMiddle.Pixels(m_Width, m_Height),
                sample.IndexDistal.Pixels(m_Width, m_Height), sample.IndexTip.Pixels(m_Width, m_Height),
                sample.MiddleBase.Pixels(m_Width, m_Height), sample.LittleBase.Pixels(m_Width, m_Height));
            return true;
#else
            return false;
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        void ResetStream()
        {
            m_Width = Screen.width;
            m_Height = Screen.height;
            m_Orientation = Screen.orientation;
            m_Generation = ++s_Generation;
            m_NextFrame = 0f;
            HasPose = false;
            FruitClubHandVision_Reset(m_Generation);
        }
#endif
    }
}
