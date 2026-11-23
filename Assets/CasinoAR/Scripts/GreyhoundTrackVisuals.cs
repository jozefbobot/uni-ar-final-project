using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class GreyhoundTrackVisuals : MonoBehaviour
    {
        public const float TrackWidth = 2.50f;
        public const float TrackDepth = 1.55f;
        public const float CollisionHeight = .11f;
        public const float RaceDuration = 13.25f;

        const int RunnerCount = 6;
        const int Laps = 3;
        const int TrackSegments = 120;
        const float StraightHalf = .476f;
        const float InnerRadius = .306f;
        const float LaneWidth = .067f;
        const float Surface = .072f;
        const float FirstFinish = 11.4f;
        const float FinishGap = .32f;
        const float StartDistance = .158f;
        static readonly Color32 Ink = new(29, 34, 48, 255);
        static readonly Color32 Chalk = new(247, 224, 180, 255);
        static readonly Color32[] Jerseys =
        {
            new(188, 48, 68, 255), new(49, 116, 192, 255), new(240, 217, 171, 255),
            new(126, 92, 182, 255), new(230, 161, 53, 255), new(44, 145, 113, 255)
        };
        static readonly Color32[] Coats =
        {
            new(162, 106, 66, 255), new(76, 79, 89, 255), new(194, 129, 83, 255),
            new(100, 82, 73, 255), new(212, 175, 115, 255), new(147, 151, 153, 255)
        };

        readonly RunnerVisual[] m_Runners = new RunnerVisual[RunnerCount];
        readonly List<Object> m_Assets = new();
        Transform m_VisualRoot;
        Transform m_Console;
        GameObject m_AmberSignals;
        GameObject m_GreenSignals;
        TMP_Text m_ArenaTitle;
        Shader m_Lit;
        int m_AnimationVersion;

        public float Progress { get; private set; }
        public bool IsRacing { get; private set; }

        public static Color GetRunnerColor(int number) => Jerseys[RunnerIndex(number)];

        public float GetRunnerProgress(int number) => m_Runners[RunnerIndex(number)]?.Progress ?? 0f;

        public void Initialize(TMP_FontAsset font)
        {
            if (m_VisualRoot)
                return;

            m_Lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!m_Lit)
                throw new InvalidOperationException("The greyhound track requires the URP Lit shader.");

            m_VisualRoot = CreateChild("GreyhoundTrackArt", transform);
            BuildArena(font);
            Material nose = MakeMaterial("Paws, eyes and noses", new Color32(30, 24, 30, 255), .34f);
            Material shadow = MakeMaterial("Runner shadows", new Color32(111, 59, 55, 255), .08f);
            for (int i = 0; i < RunnerCount; i++)
                m_Runners[i] = BuildRunner(i + 1, nose, shadow, font);
            ResetRace();
        }

        public void ResetRace()
        {
            ++m_AnimationVersion;
            IsRacing = false;
            Progress = 0f;
            if (!m_VisualRoot)
                return;

            SetSignals(false);
            m_ArenaTitle.text = "PRETEKY CHRTOV";
            for (int i = 0; i < RunnerCount; i++)
                SetRunnerPosition(i, 0, 0f, false);
        }

        public IEnumerator AnimateRace(IReadOnlyList<int> finishOrder)
        {
            if (!m_VisualRoot)
                yield break;

            int[] ranks = BuildRanks(finishOrder);
            ResetRace();
            int version = m_AnimationVersion;
            IsRacing = true;
            SetSignals(true);
            m_ArenaTitle.text = "PRETEKY BEŽIA";

            try
            {
                for (float elapsed = 0f; elapsed < RaceDuration && version == m_AnimationVersion;
                     elapsed += Time.unscaledDeltaTime)
                {
                    Progress = elapsed / RaceDuration;
                    for (int i = 0; i < RunnerCount; i++)
                        SetRunnerPosition(i, ranks[i], elapsed, true);
                    yield return null;
                }

                if (version == m_AnimationVersion)
                    Finish(ranks, finishOrder[0]);
            }
            finally
            {
                if (version == m_AnimationVersion)
                    IsRacing = false;
            }
        }

        public void ShowFinish(IReadOnlyList<int> finishOrder)
        {
            int[] ranks = BuildRanks(finishOrder);
            ++m_AnimationVersion;
            if (m_VisualRoot)
                Finish(ranks, finishOrder[0]);
        }

        void Finish(int[] ranks, int winner)
        {
            Progress = 1f;
            IsRacing = false;
            SetSignals(false);
            m_ArenaTitle.text = $"VÍŤAZ   {winner}";
            for (int i = 0; i < RunnerCount; i++)
                SetRunnerPosition(i, ranks[i], RaceDuration, false);
        }

        void Update()
        {
            if (IsRacing || !m_VisualRoot)
                return;

            for (int i = 0; i < RunnerCount; i++)
                SetGait(m_Runners[i], Time.unscaledTime + .205f * i, 0f);
        }

        void SetRunnerPosition(int index, int rank, float elapsed, bool animate)
        {
            var runner = m_Runners[index];
            float finishTime = FirstFinish + rank * FinishGap;
            float progress = RacePosition(elapsed / finishTime, index);
            float finishRunout = .31f * (1f - Mathf.Exp(-Mathf.Max(0f, elapsed - finishTime) * 4.3f));
            float radius = InnerRadius + (index + .5f) * LaneWidth;
            float length = 4f * StraightHalf + 2f * Mathf.PI * radius;
            float path = Mathf.Lerp(-StartDistance / length, Laps, progress) + finishRunout / length;
            Vector3 position = At(path + .5f, radius, out Vector3 forward);
            runner.Root.SetLocalPositionAndRotation(position + Vector3.up * Surface,
                Quaternion.LookRotation(forward, Vector3.up));
            runner.Progress = progress;

            float speed = Mathf.Clamp01(elapsed / .64f) * Mathf.Exp(-Mathf.Max(0f, elapsed - finishTime) * 5f);
            SetGait(runner, elapsed + .205f * index, animate ? speed : 0f);
        }

        // Rivalry waves fade at the endpoints so lead changes cannot change the finish order.
        static float RacePosition(float elapsed, int index)
        {
            const float launch = .075f;
            float t = Mathf.Clamp01(elapsed);
            float distance = (t < launch ? .5f * t * t / launch : t - .5f * launch) / (1f - .5f * launch);
            float envelope = Mathf.Sin(Mathf.PI * t);
            float surge = .051f * envelope * envelope * Mathf.Sin(8.5f * t + index * 1.11f);
            return Mathf.Clamp01(distance + surge);
        }

        static void SetGait(RunnerVisual runner, float time, float speed)
        {
            float stride = time * 2f * Mathf.PI * 7.15f;
            float breath = time * 4.2f;
            float lift = .0028f * Mathf.Sin(breath) * (1f - speed) + .008f * (.5f + .5f * Mathf.Cos(stride)) * speed;
            runner.Body.localPosition = Vector3.up * lift;
            runner.Body.localRotation = Quaternion.Euler(7f * Mathf.Sin(stride) * speed, 0f,
                2.4f * Mathf.Cos(stride) * speed);
            runner.Tail.localRotation = Quaternion.Euler(5f * Mathf.Cos(stride) * speed,
                Mathf.Sin(breath * .42f) * (12f - 7f * speed), 0f);
            for (int i = 0; i < runner.Legs.Length; i++)
            {
                var leg = runner.Legs[i];
                float phase = stride + (leg.Rear ? 2.65f : 0f) + (i % 2 == 0 ? 0f : .48f);
                float extension = Mathf.Sin(phase);
                float flex = Mathf.Max(0f, Mathf.Sin(phase - .8f));
                leg.Hip.localRotation = Quaternion.Euler((leg.Rear ? 7f : -4f) + 39f * extension * speed, 0f, 0f);
                leg.Knee.localRotation = Quaternion.Euler((leg.Rear ? -1f : 4f) - (leg.Rear ? -47f : 53f) * flex * speed,
                    0f, 0f);
            }
        }

        void SetSignals(bool active)
        {
            m_Console.localScale = active ? new Vector3(1f, .08f, 1f) : Vector3.one;
            m_AmberSignals.SetActive(!active);
            m_GreenSignals.SetActive(active);
        }

        void BuildArena(TMP_FontAsset font)
        {
            const float boundary = InnerRadius + RunnerCount * LaneWidth;
            Material shell = MakeMaterial("Midnight base", Ink, .34f);
            Material trim = MakeMaterial("Honey brass", new Color32(208, 155, 92, 255), .44f, .23f);
            Material clay = MakeMaterial("Red clay", new Color32(172, 97, 79, 255), .17f);
            Material lane = MakeMaterial("Red clay alternate lanes", new Color32(185, 110, 88, 255), .17f);
            Material turf = MakeMaterial("Infield grass", new Color32(39, 91, 75, 255), .11f);
            Material stripe = MakeMaterial("Mown grass", new Color32(49, 105, 84, 255), .11f);
            Material chalk = MakeMaterial("Track markings", Chalk, .22f);
            Material line = MakeMaterial("Lane marks", new Color32(224, 169, 135, 255), .15f);

            var foundation = new MeshBatch();
            foundation.Disc(.762f, .032f);
            foundation.Wall(.762f, .003f, .032f);
            foundation.Disc(.738f, .069f);
            foundation.Wall(.738f, .033f, .069f);
            AddMesh("Stadium base", m_VisualRoot, shell, foundation);

            var edging = new MeshBatch();
            edging.Ring(.738f, .760f, .034f);
            edging.Wall(.760f, .031f, .034f);
            edging.Ring(boundary + .012f, .734f, .074f);
            AddMesh("Stadium trim", m_VisualRoot, trim, edging);

            var grass = new MeshBatch();
            grass.Disc(InnerRadius, Surface);
            AddMesh("Infield", m_VisualRoot, turf, grass);
            var stripes = new MeshBatch();
            for (int i = -2; i <= 2; i++)
                stripes.Box(new Vector3(.15f * i, Surface + .0006f, 0f), new Vector3(.066f, .0008f, .590f));
            AddMesh("Infield stripes", m_VisualRoot, stripe, stripes);

            var lanes = new[] { new MeshBatch(), new MeshBatch() };
            var divider = new MeshBatch();
            for (int i = 0; i < RunnerCount; i++)
            {
                float inside = InnerRadius + i * LaneWidth;
                lanes[i % 2].Ring(inside, inside + LaneWidth, Surface);
                if (i > 0)
                    divider.Ring(inside - .00125f, inside + .00125f, Surface + .001f);
            }
            AddMesh("Inside running lanes", m_VisualRoot, clay, lanes[0]);
            AddMesh("Outside running lanes", m_VisualRoot, lane, lanes[1]);
            AddMesh("Lane separators", m_VisualRoot, line, divider);

            var markings = new MeshBatch();
            markings.Ring(InnerRadius - .004f, InnerRadius + .002f, Surface + .002f);
            markings.Ring(boundary - .002f, boundary + .004f, Surface + .002f);
            var checks = new MeshBatch();
            const int checkRows = 2 * RunnerCount;
            for (int z = 0; z < checkRows; z++)
            {
                for (int x = 0; x < 2; x++)
                {
                    var batch = (x + z) % 2 == 0 ? checks : markings;
                    batch.Box(new Vector3(.0125f * (x - .5f), Surface + .0018f,
                        -InnerRadius - (.5f + z) * LaneWidth * .5f), new Vector3(.0125f, .0012f, LaneWidth * .5f));
                }
            }
            AddMesh("Finish line white checks", m_VisualRoot, chalk, markings);
            AddMesh("Finish line dark checks", m_VisualRoot, shell, checks);

            var fence = new MeshBatch();
            const float railRadius = .728f;
            fence.Ring(railRadius - .004f, railRadius + .004f, .108f);
            fence.Wall(railRadius + .004f, .098f, .108f);
            fence.Wall(railRadius - .004f, .098f, .108f, inward: true);
            for (int i = 0; i < 44; i++)
            {
                Vector3 p = At(i / 44f, railRadius, out _);
                fence.Box(p + Vector3.up * .086f, new Vector3(.009f, .041f, .009f));
            }
            AddMesh("Safety rail", m_VisualRoot, shell, fence);

            m_Console = CreateChild("Betting console", m_VisualRoot);
            var console = new MeshBatch();
            console.Ramp(0f, 1.292f, .761f, 1.276f, .312f, .006f, .028f);
            foreach (float x in new[] { -.44f, .44f })
            {
                console.Box(new Vector3(x, .036f, .778f), new Vector3(.122f, .067f, .103f));
                console.Box(new Vector3(x, .149f, .808f), new Vector3(.072f, .236f, .055f));
            }
            AddMesh("Low betting console", m_Console, shell, console);
            var consoleEdges = new MeshBatch();
            foreach (float x in new[] { -.642f, .642f })
                consoleEdges.Ramp(x, .007f, .764f, 1.270f, .311f, .010f, .004f);
            AddMesh("Betting console inlay", m_Console, trim, consoleEdges);

            var scoreboard = new MeshBatch();
            scoreboard.Box(new Vector3(0f, Surface + .002f, -.018f), new Vector3(.66f, .004f, .098f));
            AddMesh("Race name panel", m_VisualRoot, shell, scoreboard);
            m_ArenaTitle = AddFlatText("Race name", m_VisualRoot, font, "PRETEKY CHRTOV", Chalk,
                new Vector3(0f, Surface + .0045f, -.018f), new Vector2(.615f, .075f), 4.8f, playerFacing: true);

            var post = new MeshBatch();
            post.Box(new Vector3(0f, .095f, -.267f), new Vector3(.138f, .044f, .025f));
            AddMesh("Start light gantry", m_VisualRoot, shell, post);
            var lights = new MeshBatch();
            for (int i = -1; i <= 1; i++)
                lights.Ellipsoid(new Vector3(.037f * i, .119f, -.266f), new Vector3(.012f, .006f, .009f));
            Mesh signal = StoreMesh(lights, "Start lights");
            m_AmberSignals = AddMesh("Amber staging lights", m_VisualRoot,
                MakeMaterial("Amber light", new Color32(246, 175, 64, 255), .56f), signal).gameObject;
            m_GreenSignals = AddMesh("Green race lights", m_VisualRoot,
                MakeMaterial("Green light", new Color32(117, 230, 164, 255), .56f), signal).gameObject;
        }

        RunnerVisual BuildRunner(int number, Material nose, Material shadow, TMP_FontAsset font)
        {
            var root = CreateChild($"Greyhound {number}", m_VisualRoot);
            var body = CreateChild("Body rig", root);
            var tail = CreateChild("Tail joint", body);
            tail.localPosition = new Vector3(0f, .086f, -.085f);
            Material coat = MakeMaterial($"Runner {number} coat", Coats[number - 1], .23f);
            Material muzzle = MakeMaterial($"Runner {number} muzzle and chest", Color.Lerp(Coats[number - 1], Chalk, .43f), .24f);
            Material jersey = MakeMaterial($"Runner {number} jacket", GetRunnerColor(number), .28f);

            var shape = new MeshBatch();
            shape.Loft(
                new Section(-.094f, .085f, .005f, .007f), new Section(-.078f, .085f, .018f, .022f),
                new Section(-.055f, .090f, .022f, .024f), new Section(-.030f, .102f, .017f, .012f),
                new Section(-.011f, .108f, .016f, .015f), new Section(.022f, .095f, .022f, .029f),
                new Section(.047f, .091f, .025f, .029f), new Section(.065f, .092f, .015f, .021f),
                new Section(.072f, .092f, .009f, .014f));
            shape.Tube(new Vector3(0f, .098f, .048f), new Vector3(0f, .125f, .087f), .017f, .011f);
            shape.Ellipsoid(new Vector3(0f, .124f, .097f), new Vector3(.017f, .020f, .027f));
            shape.Tetrahedron(new Vector3(-.014f, .133f, .094f), new Vector3(-.003f, .139f, .100f),
                new Vector3(-.007f, .128f, .079f), new Vector3(-.018f, .156f, .074f));
            shape.Tetrahedron(new Vector3(.014f, .133f, .094f), new Vector3(.003f, .139f, .100f),
                new Vector3(.007f, .128f, .079f), new Vector3(.019f, .154f, .071f));
            AddMesh("Lean body and folded ears", body, coat, shape, shadowCaster: false);

            var patches = new MeshBatch();
            patches.Tube(new Vector3(0f, .109f, .063f), new Vector3(0f, .119f, .095f), .011f, .009f);
            patches.Loft(new Section(.105f, .122f, .014f, .013f), new Section(.126f, .115f, .010f, .010f),
                new Section(.150f, .113f, .0065f, .006f));
            AddMesh("Pale throat and long muzzle", body, muzzle, patches, shadowCaster: false);

            var details = new MeshBatch();
            details.Ellipsoid(new Vector3(0f, .114f, .151f), new Vector3(.0075f, .006f, .006f));
            for (int side = -1; side <= 1; side += 2)
                details.Ellipsoid(new Vector3(side * .0152f, .129f, .107f), new Vector3(.003f, .0034f, .004f));
            AddMesh("Eyes and nose", body, nose, details, shadowCaster: false);

            var blanket = new MeshBatch();
            blanket.Loft(new Section(-.035f, .102f, .0176f, .016f), new Section(-.029f, .104f, .018f, .017f),
                new Section(-.010f, .108f, .0183f, .017f), new Section(.022f, .095f, .0245f, .032f),
                new Section(.044f, .092f, .0266f, .031f), new Section(.055f, .094f, .024f, .027f),
                new Section(.059f, .094f, .021f, .025f));
            AddMesh("Numbered jacket", body, jersey, blanket, shadowCaster: false);
            Color numberColor = number == 3 || number == 5 ? Ink : Chalk;
            AddFlatText("Jacket number", body, font, number.ToString(), numberColor, new Vector3(0f, .129f, .012f),
                new Vector2(.039f, .055f), 2.55f, playerFacing: false);

            var tailMesh = new MeshBatch();
            Vector3 tailMid = new(0f, .003f, -.034f);
            Vector3 tailCurve = new(0f, -.010f, -.062f);
            tailMesh.Tube(Vector3.zero, tailMid, .006f, .0047f);
            tailMesh.Tube(tailMid, tailCurve, .0047f, .003f);
            tailMesh.Tube(tailCurve, new Vector3(0f, -.015f, -.078f), .003f, .0008f);
            AddMesh("Tapered tail", tail, coat, tailMesh, shadowCaster: false);

            var contact = new MeshBatch();
            contact.Ellipsoid(new Vector3(0f, .0008f, .004f), new Vector3(.027f, .0006f, .103f));
            AddMesh("Track contact shadow", root, shadow, contact, shadowCaster: false);

            var legs = new LegVisual[4];
            for (int i = 0; i < legs.Length; i++)
            {
                bool rear = i >= 2;
                float side = i % 2 == 0 ? -1f : 1f;
                legs[i] = BuildLeg(body, rear, side, coat, nose);
            }
            return new RunnerVisual(root, body, tail, legs);
        }

        LegVisual BuildLeg(Transform body, bool rear, float side, Material coat, Material paw)
        {
            var hip = CreateChild(rear ? "Rear hip" : "Front shoulder", body);
            hip.localPosition = new Vector3(side * .016f, rear ? .085f : .083f, rear ? -.063f : .041f);
            Vector3 joint = rear ? new Vector3(0f, -.041f, .014f) : new Vector3(0f, -.039f, -.006f);
            var knee = CreateChild("Knee", hip);
            knee.localPosition = joint;
            Vector3 ankle = rear ? new Vector3(0f, -.038f, -.017f) : new Vector3(0f, -.038f, .005f);
            var upper = new MeshBatch();
            upper.Tube(Vector3.zero, joint, rear ? .009f : .007f, .0051f);
            upper.Ellipsoid(joint, new Vector3(.005f, .006f, .005f));
            AddMesh("Upper leg", hip, coat, upper, shadowCaster: false);
            var lower = new MeshBatch();
            lower.Tube(Vector3.zero, ankle, .005f, .0033f);
            lower.Ellipsoid(ankle + new Vector3(0f, -.001f, .003f), new Vector3(.0048f, .0037f, .007f));
            AddMesh("Lower leg and paw", knee, paw, lower, shadowCaster: false);
            return new LegVisual(hip, knee, rear);
        }

        TMP_Text AddFlatText(string name, Transform parent, TMP_FontAsset font, string value, Color color,
            Vector3 position, Vector2 size, float fontSize, bool playerFacing)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(position,
                Quaternion.LookRotation(Vector3.down, playerFacing ? Vector3.back : Vector3.forward));
            var label = root.AddComponent<TextMeshPro>();
            if (font)
                label.font = font;
            label.text = value;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = size * 10f;
            root.transform.localScale = Vector3.one * .1f;
            label.renderer.shadowCastingMode = ShadowCastingMode.Off;
            label.renderer.receiveShadows = false;
            if (!Application.isPlaying)
                label.ForceMeshUpdate(true, true);
            return label;
        }

        Material MakeMaterial(string name, Color color, float smoothness, float metallic = 0f)
        {
            var material = new Material(m_Lit) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            m_Assets.Add(material);
            return material;
        }

        Mesh StoreMesh(MeshBatch batch, string name)
        {
            Mesh mesh = batch.Build(name);
            m_Assets.Add(mesh);
            return mesh;
        }

        MeshRenderer AddMesh(string name, Transform parent, Material material, MeshBatch batch, bool shadowCaster = true) =>
            AddMesh(name, parent, material, StoreMesh(batch, name), shadowCaster);

        static MeshRenderer AddMesh(string name, Transform parent, Material material, Mesh mesh, bool shadowCaster = true)
        {
            var part = CreateChild(name, parent).gameObject;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadowCaster ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        static Transform CreateChild(string name, Transform parent)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        // Parameterize by actual arc length so the dogs do not slow down at the bends.
        static Vector3 At(float lap, float radius, out Vector3 forward)
        {
            float straight = 2f * StraightHalf;
            float curve = Mathf.PI * radius;
            float distance = Mathf.Repeat(lap * (2f * straight + 2f * curve) + StraightHalf,
                2f * straight + 2f * curve);
            if (distance < straight)
            {
                forward = Vector3.right;
                return new Vector3(distance - StraightHalf, 0f, radius);
            }

            distance -= straight;
            if (distance < curve)
            {
                float angle = distance / radius;
                forward = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                return new Vector3(StraightHalf + radius * Mathf.Sin(angle), 0f, radius * Mathf.Cos(angle));
            }

            distance -= curve;
            if (distance < straight)
            {
                forward = Vector3.left;
                return new Vector3(StraightHalf - distance, 0f, -radius);
            }

            float backAngle = (distance - straight) / radius;
            forward = new Vector3(-Mathf.Cos(backAngle), 0f, Mathf.Sin(backAngle));
            return new Vector3(-StraightHalf - radius * Mathf.Sin(backAngle), 0f, -radius * Mathf.Cos(backAngle));
        }

        static int RunnerIndex(int number) => number >= 1 && number <= RunnerCount
            ? number - 1 : throw new ArgumentOutOfRangeException(nameof(number));

        static int[] BuildRanks(IReadOnlyList<int> order)
        {
            if (order == null || order.Count != RunnerCount)
                throw new ArgumentException("The finish order must contain all six greyhounds.", nameof(order));

            var ranks = new int[RunnerCount];
            int seen = 0;
            for (int rank = 0; rank < order.Count; rank++)
            {
                int index = RunnerIndex(order[rank]);
                if ((seen & (1 << index)) != 0)
                    throw new ArgumentException("The finish order contains the same greyhound twice.", nameof(order));
                ranks[index] = rank;
                seen |= 1 << index;
            }
            return ranks;
        }

        public void ReleaseGeneratedAssets()
        {
            ++m_AnimationVersion;
            IsRacing = false;
            if (m_VisualRoot)
                Release(m_VisualRoot.gameObject);
            m_VisualRoot = null;
            foreach (Object asset in m_Assets)
                Release(asset);
            m_Assets.Clear();
            Array.Clear(m_Runners, 0, m_Runners.Length);
        }

        void OnDestroy() => ReleaseGeneratedAssets();

        static void Release(Object asset)
        {
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }

        sealed class RunnerVisual
        {
            public readonly Transform Root;
            public readonly Transform Body;
            public readonly Transform Tail;
            public readonly LegVisual[] Legs;
            public float Progress;

            public RunnerVisual(Transform root, Transform body, Transform tail, LegVisual[] legs)
            {
                Root = root;
                Body = body;
                Tail = tail;
                Legs = legs;
            }
        }

        readonly struct LegVisual
        {
            public readonly Transform Hip;
            public readonly Transform Knee;
            public readonly bool Rear;

            public LegVisual(Transform hip, Transform knee, bool rear)
            {
                Hip = hip;
                Knee = knee;
                Rear = rear;
            }
        }

        readonly struct Section
        {
            public readonly float Z, Y, Width, Height;

            public Section(float z, float y, float width, float height)
            {
                Z = z;
                Y = y;
                Width = width;
                Height = height;
            }
        }

        sealed class MeshBatch
        {
            const int Sides = 12;
            readonly List<Vector3> m_Vertices = new();
            readonly List<int> m_Triangles = new();

            public void Disc(float radius, float y)
            {
                Vector3 center = Vector3.up * y;
                for (int i = 0; i < TrackSegments; i++)
                    Triangle(center, Edge(i, radius, y), Edge(i + 1, radius, y));
            }

            public void Ring(float inner, float outer, float y)
            {
                for (int i = 0; i < TrackSegments; i++)
                    Quad(Edge(i, inner, y), Edge(i, outer, y), Edge(i + 1, outer, y), Edge(i + 1, inner, y));
            }

            public void Wall(float radius, float bottom, float top, bool inward = false)
            {
                for (int i = 0; i < TrackSegments; i++)
                {
                    Vector3 a = Edge(i, radius, bottom), b = Edge(i + 1, radius, bottom);
                    Vector3 c = Edge(i + 1, radius, top), d = Edge(i, radius, top);
                    if (inward) Quad(b, a, d, c);
                    else Quad(a, b, c, d);
                }
            }

            static Vector3 Edge(int index, float radius, float y) =>
                At(index / (float)TrackSegments, radius, out _) + Vector3.up * y;

            public void Box(Vector3 center, Vector3 size)
            {
                Vector3 half = size * .5f;
                var a = center + new Vector3(-half.x, -half.y, -half.z);
                var b = center + new Vector3(half.x, -half.y, -half.z);
                var c = center + new Vector3(half.x, -half.y, half.z);
                var d = center + new Vector3(-half.x, -half.y, half.z);
                Vector3 up = Vector3.up * size.y;
                Quad(a, b, c, d);
                Quad(a + up, d + up, c + up, b + up);
                Quad(a, a + up, b + up, b);
                Quad(b, b + up, c + up, c);
                Quad(c, c + up, d + up, d);
                Quad(d, d + up, a + up, a);
            }

            public void Ramp(float centerX, float width, float backZ, float frontZ, float backY, float frontY, float depth)
            {
                float left = centerX - width * .5f;
                float right = centerX + width * .5f;
                var a = new Vector3(left, backY, backZ);
                var b = new Vector3(right, backY, backZ);
                var c = new Vector3(right, frontY, frontZ);
                var d = new Vector3(left, frontY, frontZ);
                var back = Vector3.down * Mathf.Min(depth, backY - .002f);
                var front = Vector3.down * Mathf.Min(depth, frontY - .002f);
                Quad(a, d, c, b);
                Quad(a + back, b + back, c + front, d + front);
                Quad(a + back, a, b, b + back);
                Quad(b + back, b, c, c + front);
                Quad(c + front, c, d, d + front);
                Quad(d + front, d, a, a + back);
            }

            public void Loft(params Section[] sections)
            {
                int start = m_Vertices.Count;
                foreach (Section section in sections)
                {
                    for (int i = 0; i < Sides; i++)
                    {
                        float angle = i * 2f * Mathf.PI / Sides;
                        m_Vertices.Add(new Vector3(section.Width * Mathf.Cos(angle),
                            section.Y + section.Height * Mathf.Sin(angle), section.Z));
                    }
                }
                JoinRings(start, sections.Length);
                Cap(start, new Vector3(0f, sections[0].Y, sections[0].Z), true);
                var last = sections[sections.Length - 1];
                Cap(start + (sections.Length - 1) * Sides, new Vector3(0f, last.Y, last.Z), false);
            }

            public void Ellipsoid(Vector3 center, Vector3 radius)
            {
                const int rings = 7;
                int start = m_Vertices.Count;
                for (int y = 0; y <= rings; y++)
                {
                    float angle = Mathf.PI * (.5f - y / (float)rings);
                    float band = Mathf.Cos(angle);
                    for (int i = 0; i < Sides; i++)
                    {
                        float around = i * 2f * Mathf.PI / Sides;
                        m_Vertices.Add(center + new Vector3(radius.x * band * Mathf.Cos(around),
                            radius.y * Mathf.Sin(angle), radius.z * band * Mathf.Sin(around)));
                    }
                }
                JoinRings(start, rings + 1);
            }

            public void Tube(Vector3 a, Vector3 b, float baseRadius, float tipRadius)
            {
                var rotation = Quaternion.LookRotation(b - a);
                int start = m_Vertices.Count;
                for (int i = 0; i < 2 * Sides; i++)
                {
                    float angle = (i % Sides) * 2f * Mathf.PI / Sides;
                    Vector3 direction = rotation * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    m_Vertices.Add(i < Sides ? a + direction * baseRadius : b + direction * tipRadius);
                }
                JoinRings(start, 2);
                Cap(start, a, true);
                Cap(start + Sides, b, false);
            }

            public void Tetrahedron(Vector3 a, Vector3 b, Vector3 c, Vector3 tip)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), tip - a) > 0f)
                    (b, c) = (c, b);
                Triangle(a, b, c);
                Triangle(b, a, tip);
                Triangle(c, b, tip);
                Triangle(a, c, tip);
            }

            void JoinRings(int start, int count)
            {
                for (int ring = 0; ring < count - 1; ring++)
                {
                    for (int i = 0; i < Sides; i++)
                    {
                        int a = start + ring * Sides + i;
                        int b = start + ring * Sides + (i + 1) % Sides;
                        Indices(a, b, b + Sides);
                        Indices(a, b + Sides, a + Sides);
                    }
                }
            }

            void Cap(int start, Vector3 center, bool reverse)
            {
                int anchor = m_Vertices.Count;
                m_Vertices.Add(center);
                for (int i = 0; i < Sides; i++)
                {
                    int previous = start + i;
                    int next = start + (i + 1) % Sides;
                    if (reverse) Indices(anchor, next, previous);
                    else Indices(anchor, previous, next);
                }
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = m_Vertices.Count;
                m_Vertices.Add(a); m_Vertices.Add(b); m_Vertices.Add(c); m_Vertices.Add(d);
                Indices(start, start + 1, start + 2);
                Indices(start, start + 2, start + 3);
            }

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = m_Vertices.Count;
                m_Vertices.Add(a); m_Vertices.Add(b); m_Vertices.Add(c);
                Indices(start, start + 1, start + 2);
            }

            void Indices(int a, int b, int c)
            {
                m_Triangles.Add(a); m_Triangles.Add(b); m_Triangles.Add(c);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(m_Vertices);
                mesh.SetTriangles(m_Triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
