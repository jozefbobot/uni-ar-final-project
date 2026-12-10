using UnityEngine;

namespace CasinoAR
{
    /// <summary>One tracked hand observation in a coordinate space with equal horizontal and vertical units.</summary>
    public readonly struct FruitClubHandPose
    {
        public double Time { get; }
        public Vector2 Wrist { get; }
        public Vector2 IndexBase { get; }
        public Vector2 IndexMiddle { get; }
        public Vector2 IndexDistal { get; }
        public Vector2 IndexTip { get; }
        public Vector2 MiddleBase { get; }
        public Vector2 LittleBase { get; }

        public FruitClubHandPose(double time, Vector2 wrist, Vector2 indexBase, Vector2 indexMiddle,
            Vector2 indexDistal, Vector2 indexTip, Vector2 middleBase, Vector2 littleBase)
        {
            Time = time;
            Wrist = wrist;
            IndexBase = indexBase;
            IndexMiddle = indexMiddle;
            IndexDistal = indexDistal;
            IndexTip = indexTip;
            MiddleBase = middleBase;
            LittleBase = littleBase;
        }
    }

    /// <summary>Recognizes inward index-finger motion relative to a steady palm in a single camera view.</summary>
    public sealed class FruitClubAirPress
    {
        const double AimDuration = .15;
        const double MaximumSampleGap = .18;
        const double MinimumPressDuration = .045;
        const double MaximumPressDuration = .34;
        const double ReleaseCooldown = .38;

        const float AimFingerTravel = .075f;
        const float PressOnset = .042f;
        const float MinimumRetraction = .105f;
        const float RetractionFraction = .22f;

        enum State
        {
            Aiming,
            Armed,
            Pressing,
            Recovering
        }

        State m_State;
        HandFrame m_Reference;
        Vector2 m_PreviousTip;
        double m_PreviousTime;
        double m_StateTime;
        float m_PeakRetraction;
        int m_Samples;
        bool m_HasPrevious;

        /// <summary>Discards pending motion when the target or tracked hand is lost.</summary>
        public void Reset()
        {
            m_State = State.Aiming;
            m_HasPrevious = false;
            m_Samples = 0;
        }

        /// <summary>Returns true once per press. Time is measured in monotonic seconds.</summary>
        public bool Update(FruitClubHandPose pose, bool overSpinButton)
        {
            if (!overSpinButton || !double.IsFinite(pose.Time) || !HandFrame.TryMeasure(pose, out var frame))
            {
                Reset();
                return false;
            }

            double elapsed = m_HasPrevious ? pose.Time - m_PreviousTime : 0;
            if (m_HasPrevious && elapsed == 0)
                return false;
            if (elapsed < 0 || elapsed > MaximumSampleGap)
            {
                Reset();
                elapsed = 0;
            }

            Vector2 previousTip = m_PreviousTip;
            m_PreviousTip = frame.Tip;
            m_PreviousTime = pose.Time;
            m_HasPrevious = true;

            if (m_State == State.Recovering)
            {
                if (pose.Time - m_StateTime >= ReleaseCooldown && frame.IsExtended &&
                    frame.Reach >= m_Reference.Reach - .085f)
                    BeginAim(frame, pose.Time);
                return false;
            }

            if (m_State == State.Aiming)
            {
                TrackAim(frame, pose.Time);
                return false;
            }

            // Pullback is along the original projected index axis, rather than across the screen.
            Vector2 travel = m_Reference.Tip - frame.Tip;
            Vector2 axis = m_Reference.Tip / m_Reference.Reach;
            float retraction = Vector2.Dot(travel, axis);
            float lateral = Mathf.Abs(travel.x * axis.y - travel.y * axis.x);
            float maxStep = Mathf.Min(.18f, .05f + 1.65f * (float)elapsed);
            if (!frame.HasSteadyPalm(m_Reference) || lateral > .20f ||
                lateral > .095f + .78f * Mathf.Max(0f, retraction) ||
                (frame.Tip - previousTip).sqrMagnitude > maxStep * maxStep)
            {
                BeginAim(frame, pose.Time);
                return false;
            }

            if (m_State == State.Armed)
            {
                if (retraction < PressOnset)
                    return false;

                m_State = State.Pressing;
                m_StateTime = pose.Time - elapsed;
                m_PeakRetraction = retraction;
                m_Samples = 0;
            }

            double pressDuration = pose.Time - m_StateTime;
            if (pressDuration > MaximumPressDuration || retraction < m_PeakRetraction - .045f)
            {
                BeginAim(frame, pose.Time);
                return false;
            }

            if (Vector2.Dot(previousTip - frame.Tip, axis) >= .006f)
                m_Samples++;
            m_PeakRetraction = Mathf.Max(m_PeakRetraction, retraction);

            float requiredRetraction = Mathf.Max(MinimumRetraction, m_Reference.Reach * RetractionFraction);
            bool foreshortened = m_Reference.Chain - frame.Chain >= .09f;
            bool bent = m_Reference.Straightness - frame.Straightness >= .055f ||
                m_Reference.JointAlignment - frame.JointAlignment >= .2f;
            if (m_Samples < 2 || pressDuration < MinimumPressDuration || retraction < requiredRetraction ||
                m_Reference.Reach - frame.Reach < requiredRetraction * .78f || (!foreshortened && !bent))
                return false;

            m_State = State.Recovering;
            m_StateTime = pose.Time;
            return true;
        }

        void TrackAim(HandFrame frame, double time)
        {
            if (m_Samples == 0 || !frame.IsExtended || !frame.HasSteadyPalm(m_Reference) ||
                (frame.Tip - m_Reference.Tip).sqrMagnitude > AimFingerTravel * AimFingerTravel)
            {
                BeginAim(frame, time);
                return;
            }

            m_Samples++;
            if (m_Samples >= 3 && time - m_StateTime >= AimDuration)
            {
                m_Reference = frame;
                m_State = State.Armed;
            }
        }

        void BeginAim(HandFrame frame, double time)
        {
            m_State = State.Aiming;
            m_Reference = frame;
            m_StateTime = time;
            m_Samples = frame.IsExtended ? 1 : 0;
        }

        readonly struct HandFrame
        {
            const float MaximumAnchorShift = .12f;

            readonly Vector2 m_PalmCenter;
            readonly Vector2 m_PalmUp;
            readonly Vector2 m_PalmAcross;
            readonly Vector2 m_IndexAnchor;
            readonly float m_PalmLength;
            readonly float m_PalmWidth;
            readonly float m_PalmSize;

            public Vector2 Tip { get; }
            public float Reach { get; }
            public float Chain { get; }
            public float Straightness { get; }
            public float JointAlignment { get; }
            public bool IsExtended => Reach >= .49f && Straightness >= .94f && JointAlignment >= .73f &&
                Vector2.Dot(Tip, m_PalmUp) >= -.12f * Reach;

            HandFrame(FruitClubHandPose pose, Vector2 palmUp, Vector2 palmAcross, float palmLength, float palmWidth,
                float palmSize, Vector2 tip, float chain, float jointAlignment)
            {
                m_PalmCenter = (pose.Wrist + pose.MiddleBase) * .5f;
                m_PalmUp = palmUp;
                m_PalmAcross = palmAcross;
                m_IndexAnchor = (pose.IndexBase - pose.MiddleBase) / palmSize;
                m_PalmLength = palmLength;
                m_PalmWidth = palmWidth;
                m_PalmSize = palmSize;
                Tip = tip;
                Reach = tip.magnitude;
                Chain = chain;
                Straightness = Reach / chain;
                JointAlignment = jointAlignment;
            }

            public bool HasSteadyPalm(HandFrame reference)
            {
                float translation = reference.m_PalmSize * .18f;
                return (m_PalmCenter - reference.m_PalmCenter).sqrMagnitude <= translation * translation &&
                    NearlySameSize(m_PalmLength, reference.m_PalmLength) &&
                    NearlySameSize(m_PalmWidth, reference.m_PalmWidth) &&
                    Vector2.Dot(m_PalmUp, reference.m_PalmUp) >= .97f &&
                    Vector2.Dot(m_PalmAcross, reference.m_PalmAcross) >= .97f &&
                    (m_IndexAnchor - reference.m_IndexAnchor).sqrMagnitude <= MaximumAnchorShift * MaximumAnchorShift;
            }

            static bool NearlySameSize(float size, float reference) => Mathf.Abs(size - reference) <= reference * .13f;

            public static bool TryMeasure(FruitClubHandPose pose, out HandFrame frame)
            {
                frame = default;
                Vector2 palmUp = pose.MiddleBase - pose.Wrist;
                Vector2 palmAcross = pose.LittleBase - pose.IndexBase;
                float length = palmUp.magnitude;
                float width = palmAcross.magnitude;
                if (!(length > .0001f) || !(width > .24f * length) || width > 1.8f * length)
                    return false;

                palmUp /= length;
                palmAcross /= width;
                if (Mathf.Abs(Vector2.Dot(palmUp, palmAcross)) > .79f)
                    return false;

                float palmSize = (length + width) * .5f;
                Vector2 proximal = (pose.IndexMiddle - pose.IndexBase) / palmSize;
                Vector2 middle = (pose.IndexDistal - pose.IndexMiddle) / palmSize;
                Vector2 distal = (pose.IndexTip - pose.IndexDistal) / palmSize;
                float proximalLength = proximal.magnitude;
                float middleLength = middle.magnitude;
                float distalLength = distal.magnitude;
                float chain = proximalLength + middleLength + distalLength;
                if (!float.IsFinite(chain) || chain > 1.85f ||
                    !(proximalLength > .015f) || !(middleLength > .015f) || !(distalLength > .015f))
                    return false;

                float bend = Mathf.Min(Vector2.Dot(proximal / proximalLength, middle / middleLength),
                    Vector2.Dot(middle / middleLength, distal / distalLength));
                frame = new HandFrame(pose, palmUp, palmAcross, length, width, palmSize,
                    (pose.IndexTip - pose.IndexBase) / palmSize, chain, bend);
                return true;
            }
        }
    }
}
