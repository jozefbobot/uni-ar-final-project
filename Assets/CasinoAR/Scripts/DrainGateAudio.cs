using UnityEngine;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class DrainGateAudio : MonoBehaviour
    {
        const int SampleRate = 24000;
        const float Tau = 2f * Mathf.PI;
        const float ThunderDuration = 1.24f;
        const float LightningDuration = .43f;

        delegate float Voice(float time, float pressure, float grit);

        AudioSource m_Emitter;
        AudioClip m_Landing;
        AudioClip m_Match;
        AudioClip m_Thunder;
        AudioClip m_Lightning;
        AudioClip m_Storm;

        void Awake()
        {
            var source = new GameObject("Drain gate audio", typeof(AudioSource));
            source.transform.SetParent(transform, false);
            source.transform.localPosition = new Vector3(0f, 1.3f, .40f);
            m_Emitter = source.GetComponent<AudioSource>();
            m_Emitter.playOnAwake = false;
            m_Emitter.spatialBlend = 1f;
            m_Emitter.rolloffMode = AudioRolloffMode.Linear;
            m_Emitter.minDistance = 1.15f;
            m_Emitter.maxDistance = 7f;
            m_Emitter.dopplerLevel = 0f;
            m_Emitter.volume = .84f;
            m_Landing = CreateClip("Drain gate landing", RenderSamples(.62f, Landing));
            m_Match = CreateClip("Drain gate match", RenderSamples(.30f, Match));

            float[] thunder = RenderSamples(ThunderDuration, RollingThunder);
            float[] lightning = RenderSamples(LightningDuration, Lightning);
            m_Thunder = CreateClip("Drain gate thunder", thunder);
            m_Lightning = CreateClip("Drain gate lightning", lightning);
            m_Storm = CreateClip("Drain gate storm", MixStorm(thunder, lightning));
        }

        public void PlayLanding() => Play(m_Landing);
        public void PlayThunder() => Play(m_Thunder);
        public void PlayLightning() => Play(m_Lightning);
        public void PlayStorm() => Play(m_Storm);

        public void PlayMatch()
        {
            if (isActiveAndEnabled && m_Emitter && m_Match)
                m_Emitter.PlayOneShot(m_Match);
        }

        public void Stop()
        {
            if (!m_Emitter)
                return;

            m_Emitter.Stop();
            m_Emitter.clip = null;
        }

        void Play(AudioClip clip)
        {
            if (!isActiveAndEnabled || !m_Emitter || !clip)
                return;

            m_Emitter.clip = clip;
            m_Emitter.Play();
        }

        void OnDisable() => Stop();

        void OnDestroy()
        {
            Stop();
            if (m_Emitter)
                Destroy(m_Emitter.gameObject);

            Release(m_Landing);
            Release(m_Match);
            Release(m_Thunder);
            Release(m_Lightning);
            Release(m_Storm);
        }

        static void Release(AudioClip clip)
        {
            if (clip)
                Destroy(clip);
        }

        static float[] RenderSamples(float duration, Voice voice)
        {
            var samples = new float[Mathf.RoundToInt(duration * SampleRate)];
            var random = new System.Random(73421);
            float pressure = 0f;
            for (int i = 1; i < samples.Length - 1; i++)
            {
                float noise = (float)(2d * random.NextDouble() - 1d);
                pressure += .065f * (noise - pressure);
                float t = (float)i / SampleRate;
                float edge = Mathf.Min(Mathf.Clamp01(t / .006f), Mathf.Clamp01((duration - t) / .045f));
                samples[i] = Mathf.Clamp(voice(t, pressure, noise - pressure) * edge, -.9f, .9f);
            }

            return samples;
        }

        static float[] MixStorm(float[] thunder, float[] lightning)
        {
            var mix = new float[thunder.Length];
            for (int i = 0; i < mix.Length; i++)
            {
                float brightLayer = i < lightning.Length ? lightning[i] : 0f;
                mix[i] = .72f * thunder[i] + .58f * brightLayer;
            }

            return mix;
        }

        static AudioClip CreateClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            if (clip && clip.SetData(samples, 0))
                return clip;

            Release(clip);
            return null;
        }

        static float Landing(float t, float pressure, float _)
        {
            float impact = Thunder(t, pressure) * .74f;
            float crystal = .095f * Bell(t - .015f, 842f, 12f)
                + .065f * Bell(t - .047f, 1312f, 14f)
                + .038f * Bell(t - .083f, 1621f, 16f);
            return impact + crystal;
        }

        static float Match(float t, float _, float __) => .23f * Bell(t, 783.99f, 14f)
            + .14f * Bell(t - .031f, 1174.66f, 15f)
            + .065f * Bell(t - .068f, 1567.98f, 20f);

        static float RollingThunder(float t, float pressure, float _)
        {
            float pulse = .73f + .27f * Mathf.Cos(Tau * (3.8f * t + 2.2f * t * t));
            float low = .31f * Mathf.Sin(Tau * (93f * t - 18f * t * t));
            float mid = .17f * Mathf.Sin(Tau * (147f * t - 34f * t * t) + .57f);
            float surface = .095f * Mathf.Sin(Tau * (184f * t - 43f * t * t) + .28f);
            float air = .24f * pressure;
            return (low + mid + surface + air) * pulse * Mathf.Exp(-3.6f * t);
        }

        static float Lightning(float t, float _, float grit) => Crack(t, grit)
            + .45f * Crack(t - .052f, grit)
            + .22f * Crack(t - .117f, grit);

        static float Crack(float t, float grit)
        {
            if (t < 0f)
                return 0f;

            float snap = .22f * grit * Mathf.Exp(-32f * t);
            float spark = .14f * Mathf.Sin(Tau * (2930f * t - 4800f * t * t)) * Mathf.Exp(-42f * t);
            float hiss = .065f * Mathf.Sin(Tau * (4190f * t - 5200f * t * t)) * Mathf.Exp(-23f * t);
            return (snap + spark + hiss) * Mathf.Clamp01(t / .0025f);
        }

        static float Thunder(float t, float pressure)
        {
            // Two downward resonances and a short wash of filtered noise.
            float foundation = Mathf.Sin(Tau * (109f * t - 33f * t * t)) * Mathf.Exp(-12f * t);
            float upper = Mathf.Sin(Tau * (173f * t - 39f * t * t)) * Mathf.Exp(-20f * t);
            return .36f * foundation + .23f * upper + .63f * pressure * Mathf.Exp(-15f * t);
        }

        static float Bell(float t, float frequency, float decay)
        {
            if (t <= 0f)
                return 0f;

            float phase = Tau * frequency * t;
            float tone = Mathf.Sin(phase) * Mathf.Exp(-decay * t);
            float partial = .32f * Mathf.Sin(2.71f * phase) * Mathf.Exp(-2.3f * decay * t);
            return (tone + partial) * Mathf.Clamp01(t / .007f);
        }
    }
}
