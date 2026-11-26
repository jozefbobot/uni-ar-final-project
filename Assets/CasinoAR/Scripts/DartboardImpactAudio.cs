using UnityEngine;

namespace CasinoAR
{
    public sealed class DartboardImpactAudio : System.IDisposable
    {
        const int SampleRate = 24000;
        const float Duration = .108f;
        const float Tau = Mathf.PI * 2f;

        AudioSource m_Emitter;
        AudioClip m_Impact;

        public DartboardImpactAudio(Transform board)
        {
            var speaker = new GameObject("Dart impact audio", typeof(AudioSource));
            speaker.transform.SetParent(board, false);
            m_Emitter = speaker.GetComponent<AudioSource>();
            m_Emitter.playOnAwake = false;
            m_Emitter.spatialBlend = 1f;
            m_Emitter.rolloffMode = AudioRolloffMode.Linear;
            m_Emitter.minDistance = 1f;
            m_Emitter.maxDistance = 6f;
            m_Emitter.dopplerLevel = 0f;
            m_Emitter.volume = .82f;
            m_Impact = CreateImpact();
            m_Emitter.clip = m_Impact;
        }

        public void Play(Vector3 worldHit)
        {
            if (!m_Emitter || !m_Impact || !m_Emitter.isActiveAndEnabled)
                return;

            m_Emitter.transform.position = worldHit;
            m_Emitter.Play();
        }

        public void Stop()
        {
            if (m_Emitter)
                m_Emitter.Stop();
        }

        public void Dispose()
        {
            if (m_Emitter)
            {
                m_Emitter.Stop();
                m_Emitter.clip = null;
                DestroyGenerated(m_Emitter.gameObject);
                m_Emitter = null;
            }

            if (m_Impact)
            {
                DestroyGenerated(m_Impact);
                m_Impact = null;
            }
        }

        static AudioClip CreateImpact()
        {
            var samples = new float[Mathf.RoundToInt(SampleRate * Duration)];
            float dust = 0f;
            var random = new System.Random(6219);
            for (int i = 1; i < samples.Length - 1; i++)
            {
                float t = (float)i / SampleRate;
                float grain = (float)(random.NextDouble() * 2d - 1d);
                dust += .19f * (grain - dust);
                float fibers = (.61f * dust + .18f * (grain - dust)) * Mathf.Exp(-135f * t);
                float wood = .46f * Mathf.Sin(Tau * (218f * t - 610f * t * t)) * Mathf.Exp(-55f * t)
                    + .14f * Mathf.Sin(Tau * 438f * t) * Mathf.Exp(-82f * t);
                float fade = Mathf.Clamp01(t / .005f) * Mathf.Clamp01((Duration - t) / .012f);
                samples[i] = Mathf.Clamp((fibers + wood) * fade, -.9f, .9f);
            }

            var clip = AudioClip.Create("Dartboard sisal impact", samples.Length, 1, SampleRate, false);
            if (clip && clip.SetData(samples, 0))
                return clip;

            if (clip)
                DestroyGenerated(clip);
            return null;
        }

        static void DestroyGenerated(Object asset)
        {
            if (Application.isPlaying)
                Object.Destroy(asset);
            else
                Object.DestroyImmediate(asset);
        }
    }
}
