using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class SlotMachineEffects : MonoBehaviour
    {
        const int LampRows = 8;
        const int LampSides = 10;
        const int SampleRate = 24000;
        const float Tau = Mathf.PI * 2f;
        const float LampUpdateInterval = 1f / 30f;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly Color Brass = new Color32(168, 119, 66, 255);
        static readonly Color Gold = new Color32(255, 185, 62, 255);
        static readonly Color Aqua = new Color32(77, 232, 203, 255);
        static readonly Color DarkLens = new Color32(70, 53, 57, 255);

        [SerializeField] Shader m_LampShader;

        readonly List<Object> m_GeneratedAssets = new();
        readonly MeshRenderer[] m_Lamps = new MeshRenderer[LampRows];
        MaterialPropertyBlock m_LampValues;
        Transform m_Effects;
        AudioSource m_RollSource;
        AudioSource m_CueSource;
        AudioClip m_StopClip;
        AudioClip m_WinClip;
        float m_NextLampUpdate;
        float m_LampEffectStart;
        float m_WinUntil;
        bool m_Spinning;
        bool m_UseEmission;

        // Serializing the shader reference keeps the lamp shader available in mobile builds.
        public void Configure(Shader lampShader) => m_LampShader = lampShader;

        public void Initialize()
        {
            if (!m_Effects)
            {
                m_Effects = new GameObject("Cabinet Effects").transform;
                m_Effects.SetParent(transform, false);
                BuildLamps();
                UpdateLamps(Time.unscaledTime);
            }

            if (Application.isPlaying && !m_RollSource)
                BuildAudio();
        }

        public void PlaySpin()
        {
            m_Spinning = true;
            m_WinUntil = 0f;
            m_LampEffectStart = Time.unscaledTime;
            m_NextLampUpdate = 0f;

            if (m_CueSource)
                m_CueSource.Stop();
            if (m_RollSource)
                m_RollSource.Play();
        }

        public void PlayReelStop(int reelIndex)
        {
            if (!m_CueSource || !m_StopClip)
                return;

            m_CueSource.pitch = .91f + .10f * Mathf.Clamp(reelIndex, 0, 2);
            m_CueSource.PlayOneShot(m_StopClip, .76f);
        }

        public void CompleteSpin(bool won)
        {
            m_Spinning = false;
            if (m_RollSource)
                m_RollSource.Stop();

            m_LampEffectStart = Time.unscaledTime;
            m_WinUntil = won ? m_LampEffectStart + 1.65f : 0f;
            m_NextLampUpdate = 0f;
            if (won && m_CueSource && m_WinClip)
            {
                m_CueSource.pitch = 1f;
                m_CueSource.PlayOneShot(m_WinClip);
            }
        }

        public void StopSpin()
        {
            m_Spinning = false;
            m_WinUntil = 0f;
            m_NextLampUpdate = 0f;
            if (m_RollSource)
                m_RollSource.Stop();
            if (m_CueSource)
                m_CueSource.Stop();
        }

        void OnDisable() => StopSpin();

        void OnDestroy() => ReleaseGeneratedAssets();

        void Update()
        {
            float now = Time.unscaledTime;
            if (!m_Effects || now < m_NextLampUpdate)
                return;

            m_NextLampUpdate = now + LampUpdateInterval;
            UpdateLamps(now);
        }

        void BuildLamps()
        {
            Shader shader = m_LampShader ? m_LampShader : Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader || !shader.isSupported)
                shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                return;

            var sockets = new Material(shader) { name = "Fruit Club lamp sockets" };
            sockets.SetColor(BaseColor, Brass);
            m_GeneratedAssets.Add(sockets);

            var bulbs = new Material(shader) { name = "Fruit Club lamp lenses" };
            bulbs.SetColor(BaseColor, Gold);
            m_UseEmission = bulbs.HasProperty(EmissionColor);
            if (m_UseEmission)
                bulbs.EnableKeyword("_EMISSION");
            m_GeneratedAssets.Add(bulbs);
            m_LampValues = new MaterialPropertyBlock();

            var socketVertices = new List<Vector3>();
            var socketTriangles = new List<int>();
            for (int i = 0; i < LampRows; i++)
            {
                var bulbVertices = new List<Vector3>();
                var bulbTriangles = new List<int>();
                float y = 1.089f + i * .054f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var mount = new Vector3(side * .293f, y, .245f);
                    AddLens(socketVertices, socketTriangles, mount, .0142f, .0135f, .043f);
                    var lens = new Vector3(mount.x, mount.y, .283f);
                    AddLens(bulbVertices, bulbTriangles, lens, .0102f, .0095f, .013f);
                }
                m_Lamps[i] = CreateLampMesh("Lamp pair " + (i + 1), bulbVertices, bulbTriangles, bulbs);
            }
            CreateLampMesh("Brass lamp mounts", socketVertices, socketTriangles, sockets);
        }

        // A shallow dome, facing the same direction as the cabinet screen.
        static void AddLens(List<Vector3> vertices, List<int> triangles, Vector3 basePoint,
            float rimRadius, float shoulderRadius, float depth)
        {
            int first = vertices.Count;
            for (int i = 0; i < LampSides; i++)
            {
                float angle = Tau * i / LampSides;
                var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                vertices.Add(basePoint + rimRadius * radial);
                vertices.Add(basePoint + shoulderRadius * radial + Vector3.forward * (.78f * depth));
            }

            int tip = vertices.Count;
            vertices.Add(basePoint + Vector3.forward * depth);
            for (int i = 0; i < LampSides; i++)
            {
                int back = first + 2 * i;
                int nextBack = first + 2 * ((i + 1) % LampSides);
                triangles.Add(back);
                triangles.Add(nextBack);
                triangles.Add(back + 1);
                triangles.Add(back + 1);
                triangles.Add(nextBack);
                triangles.Add(nextBack + 1);
                triangles.Add(back + 1);
                triangles.Add(nextBack + 1);
                triangles.Add(tip);
            }
        }

        MeshRenderer CreateLampMesh(string name, List<Vector3> vertices, List<int> triangles, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            m_GeneratedAssets.Add(mesh);

            var lights = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            lights.layer = gameObject.layer;
            lights.transform.SetParent(m_Effects, false);
            lights.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = lights.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        void UpdateLamps(float time)
        {
            if (m_LampValues == null)
                return;

            bool winning = time < m_WinUntil;
            float speed = winning ? 1.45f : m_Spinning ? 1.08f : .4f;
            float elapsed = m_Spinning || winning ? time - m_LampEffectStart : time;
            float contrast = m_Spinning || winning ? .70f : .37f;
            for (int i = 0; i < m_Lamps.Length; i++)
            {
                float wave = .5f + .5f * Mathf.Cos(Tau * (elapsed * speed - (float)i / LampRows));
                float glow = .26f + contrast * wave * wave;
                Color tint = winning || i % 3 != 1 ? Gold : Aqua;
                m_LampValues.SetColor(BaseColor, Color.Lerp(DarkLens, tint, glow));
                if (m_UseEmission)
                    m_LampValues.SetColor(EmissionColor, tint * (.12f + glow * .57f));
                m_Lamps[i].SetPropertyBlock(m_LampValues);
            }
        }

        void BuildAudio()
        {
            var emitter = new GameObject("Cabinet Audio");
            emitter.transform.SetParent(m_Effects, false);
            emitter.transform.localPosition = new Vector3(0f, 1.17f, .27f);
            m_RollSource = CreateSource(emitter, .37f);
            m_CueSource = CreateSource(emitter, .64f);
            m_StopClip = BuildStopClip();
            m_WinClip = BuildWinClip();
            m_RollSource.loop = true;
            m_RollSource.clip = BuildRollClip();
        }

        static AudioSource CreateSource(GameObject emitter, float volume)
        {
            var source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = .65f;
            source.maxDistance = 3.8f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = volume;
            return source;
        }

        AudioClip BuildRollClip()
        {
            const float seconds = .64f;
            const int tickSamples = 1536;
            var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
            var noise = new System.Random(2450);
            float filtered = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float tickTime = (i % tickSamples) / (float)SampleRate;
                float tick = Mathf.Clamp01(tickTime / .002f) * Mathf.Exp(-78f * tickTime);
                float grain = (float)noise.NextDouble() * 2f - 1f;
                filtered += .34f * (grain - filtered);
                float motor = .095f * Wave(187.5f, t) + .045f * Wave(375f, t);
                float ratchet = tick * (.30f * filtered + .13f * Wave(930f, tickTime));
                samples[i] = EdgeFade(t, seconds) * (motor + ratchet);
            }
            return CreateClip("Fruit Club reels rolling", samples);
        }

        AudioClip BuildStopClip()
        {
            const float seconds = .085f;
            var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
            var noise = new System.Random(2451);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)SampleRate;
                float strike = .33f * Wave(690f, t) + .16f * Wave(1210f, t);
                float grain = .21f * ((float)noise.NextDouble() * 2f - 1f) * Mathf.Exp(-90f * t);
                samples[i] = EdgeFade(t, seconds) * (strike * Mathf.Exp(-59f * t) + grain);
            }
            return CreateClip("Fruit Club reel stop", samples);
        }

        AudioClip BuildWinClip()
        {
            const float seconds = .66f;
            const float noteGap = .087f;
            var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int note = 0; note < notes.Length; note++)
            {
                int onset = Mathf.RoundToInt(note * noteGap * SampleRate);
                for (int i = onset; i < samples.Length; i++)
                {
                    float t = (i - onset) / (float)SampleRate;
                    float amplitude = .31f * Mathf.Clamp01(t / .007f) * Mathf.Exp(-11f * t);
                    float pitch = notes[note];
                    float bell = Wave(pitch, t) + .27f * Wave(pitch * 2f, t) + .12f * Wave(pitch * 3f, t);
                    samples[i] += EdgeFade(i / (float)SampleRate, seconds) * amplitude * bell;
                }
            }
            return CreateClip("Fruit Club win", samples);
        }

        static float Wave(float frequency, float time) => Mathf.Sin(Tau * frequency * time);

        static float EdgeFade(float time, float duration) => Mathf.Clamp01(Mathf.Min(time, duration - time) / .005f);

        AudioClip CreateClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            m_GeneratedAssets.Add(clip);
            return clip;
        }

        public void ReleaseGeneratedAssets()
        {
            StopSpin();
            if (m_Effects)
            {
                m_Effects.gameObject.SetActive(false);
                Release(m_Effects.gameObject);
            }
            m_Effects = null;
            m_RollSource = null;
            m_CueSource = null;
            m_StopClip = null;
            m_WinClip = null;
            m_LampValues = null;

            foreach (var asset in m_GeneratedAssets)
                Release(asset);
            m_GeneratedAssets.Clear();
        }

        static void Release(Object asset)
        {
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }
    }
}
