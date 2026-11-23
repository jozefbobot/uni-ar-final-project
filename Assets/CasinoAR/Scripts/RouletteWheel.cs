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
    public sealed class RouletteWheel : MonoBehaviour
    {
        public const float TableWidth = 2.44f;
        public const float TableDepth = 1.12f;
        public const float TableHeight = .94f;

        const float WheelRadius = .435f;
        const float TrackRadius = .389f;
        const float TrackHeight = .085f;
        const float PocketRadius = .273f;
        const float PocketHeight = .041f;
        const float SpinDuration = 6.2f;
        const float PocketEntry = .83f;
        const float PocketDegrees = 360f / 37f;
        const int CircleSegments = 112;

        static readonly Vector3 WheelCenter = new(-.70f, TableHeight, -.01f);
        static readonly Quaternion FlatText = Quaternion.LookRotation(Vector3.down, Vector3.back);
        static readonly Color IvoryInk = new Color32(255, 245, 212, 255);
        // Clockwise single-zero wheel order. The colors alternate red and black after green zero.
        static readonly int[] PocketNumbers =
        {
            0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10,
            5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26
        };

        readonly List<Object> m_GeneratedAssets = new();
        Transform m_Visuals;
        Transform m_Rotor;
        Transform m_Ball;
        float m_RotorAngle;
        int m_SpinVersion;

        public int? LandedNumber { get; private set; }
        public bool IsSpinning { get; private set; }

        public void Initialize(TMP_FontAsset font)
        {
            if (m_Visuals)
                return;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("The roulette table requires the URP Lit shader.");

            Material walnut = MakeMaterial(shader, "Walnut", new Color32(85, 49, 39, 255), .08f, .44f);
            Material mahogany = MakeMaterial(shader, "Mahogany", new Color32(118, 60, 45, 255), .08f, .48f);
            Material leather = MakeMaterial(shader, "Dark rail", new Color32(30, 41, 43, 255), .03f, .28f);
            Material brass = MakeMaterial(shader, "Brass", new Color32(212, 172, 97, 255), .29f, .53f);
            Material felt = MakeMaterial(shader, "Green felt", new Color32(25, 77, 61, 255), 0f, .18f);
            Material red = MakeMaterial(shader, "Red pockets", new Color32(166, 44, 57, 255), .04f, .35f);
            Material black = MakeMaterial(shader, "Black pockets", new Color32(28, 31, 39, 255), .04f, .35f);
            Material zero = MakeMaterial(shader, "Zero pocket", new Color32(31, 122, 88, 255), .04f, .35f);
            Material ball = MakeMaterial(shader, "Ivory ball", new Color32(255, 251, 225, 255), .02f, .6f);

            m_Visuals = Child("RouletteTableArt", transform);
            MakeTable(m_Visuals, font, walnut, leather, brass, felt);

            var wheel = Child("RouletteWheel", m_Visuals);
            wheel.localPosition = WheelCenter;
            MakeBowl(wheel, walnut, mahogany, brass);
            m_Rotor = Child("Rotor", wheel);
            MakeRotor(m_Rotor, font, red, black, zero, brass, walnut);

            var ballShape = new MeshDraft();
            ballShape.Sphere(.014f);
            m_Ball = AddMesh("Ball", wheel, ball, ballShape);
            m_RotorAngle = 0f;
            m_Ball.localPosition = At(TrackRadius, TrackHeight, -26f);
        }

        public IEnumerator Spin(int result)
        {
            int pocket = PocketIndex(result);
            if (!m_Rotor || IsSpinning)
                yield break;

            int version = ++m_SpinVersion;
            IsSpinning = true;
            LandedNumber = null;

            float rotorStart = m_RotorAngle;
            float pocketAngle = pocket * PocketDegrees;
            // Let the final ball position face the player while the rotor retains the actual result ordering.
            float finalBallAngle = (result % 7 - 3) * 5f;
            float rotorTravel = 1080f + Mathf.Repeat(finalBallAngle - pocketAngle - rotorStart, 360f);
            float entryAngle = rotorStart + rotorTravel * EaseOut(PocketEntry, 2.5f) + pocketAngle;

            var start = m_Ball.localPosition;
            float startAngle = Mathf.Atan2(start.x, start.z) * Mathf.Rad2Deg;
            float startRadius = new Vector2(start.x, start.z).magnitude;
            float ballTravel = 1440f + Mathf.Repeat(startAngle - entryAngle, 360f);

            try
            {
                for (float elapsed = 0f; elapsed < SpinDuration && version == m_SpinVersion;
                     elapsed += Time.unscaledDeltaTime)
                {
                    float progress = elapsed / SpinDuration;
                    SetRotorAngle(rotorStart + rotorTravel * EaseOut(progress, 2.5f));
                    if (progress < PocketEntry)
                    {
                        float launch = Mathf.SmoothStep(0f, 1f, progress / .11f);
                        float drop = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.65f, PocketEntry, progress));
                        float radius = Mathf.Lerp(Mathf.Lerp(startRadius, TrackRadius, launch), PocketRadius, drop);
                        float height = Mathf.Lerp(Mathf.Lerp(start.y, TrackHeight, launch), PocketHeight, drop);
                        height += Mathf.Sin(launch * Mathf.PI) * .023f;
                        height += Mathf.Abs(Mathf.Sin(drop * 3f * Mathf.PI)) * (1f - drop) * .027f;
                        float angle = startAngle - ballTravel * EaseOut(progress / PocketEntry, 1.75f);
                        m_Ball.localPosition = At(radius, height, angle);
                    }
                    else
                    {
                        float settling = Mathf.InverseLerp(PocketEntry, 1f, progress);
                        float bounce = Mathf.Abs(Mathf.Sin(settling * 3f * Mathf.PI)) * (1f - settling);
                        m_Ball.localPosition = At(PocketRadius, PocketHeight + bounce * .013f, m_RotorAngle + pocketAngle);
                    }
                    yield return null;
                }

                if (version != m_SpinVersion)
                    yield break;

                SetRotorAngle(rotorStart + rotorTravel);
                PlaceInPocket(pocket);
            }
            finally
            {
                if (version == m_SpinVersion)
                    IsSpinning = false;
            }
        }

        public void ShowResult(int result)
        {
            int pocket = PocketIndex(result);
            ++m_SpinVersion;
            IsSpinning = false;
            if (m_Ball)
                PlaceInPocket(pocket);
        }

        void PlaceInPocket(int pocket)
        {
            m_Ball.localPosition = At(PocketRadius, PocketHeight, m_RotorAngle + pocket * PocketDegrees);
            LandedNumber = PocketNumbers[pocket];
        }

        void SetRotorAngle(float angle)
        {
            m_RotorAngle = Mathf.Repeat(angle, 360f);
            m_Rotor.localRotation = Quaternion.Euler(0f, m_RotorAngle, 0f);
        }

        static int PocketIndex(int number)
        {
            int pocket = Array.IndexOf(PocketNumbers, number);
            if (pocket < 0)
                throw new ArgumentOutOfRangeException(nameof(number));
            return pocket;
        }

        static float EaseOut(float time, float power) => 1f - Mathf.Pow(1f - time, power);

        void MakeTable(Transform parent, TMP_FontAsset font, Material walnut, Material leather, Material brass, Material felt)
        {
            var wood = new MeshDraft();
            var dark = new MeshDraft();
            var gold = new MeshDraft();
            var surface = new MeshDraft();

            wood.Slab(2.38f, 1.06f, .15f, .810f, .890f);
            gold.Slab(2.40f, 1.08f, .15f, .884f, .896f);
            dark.Slab(TableWidth, TableDepth, .165f, .896f, .937f);
            surface.Slab(2.31f, 1.00f, .11f, .937f, TableHeight);
            dark.Edge(TableWidth, TableDepth, .165f, .946f, 2.31f, 1.00f, .11f, TableHeight);
            gold.Edge(2.36f, 1.046f, .143f, .9465f, 2.345f, 1.032f, .136f, .9465f);
            foreach (float x in new[] { -.71f, .71f })
            {
                wood.Box(new Vector3(x, .421f, -.034f), new Vector3(.243f, .723f, .469f), Quaternion.identity);
                dark.Box(new Vector3(x, .407f, .207f), new Vector3(.173f, .59f, .018f), Quaternion.identity);
                gold.Box(new Vector3(x, .419f, .218f), new Vector3(.044f, .49f, .009f), Quaternion.identity);
                dark.Box(new Vector3(x, .040f, -.032f), new Vector3(.49f, .080f, .76f), Quaternion.identity);
                gold.Box(new Vector3(x, .081f, -.032f), new Vector3(.465f, .012f, .728f), Quaternion.identity);
                dark.Box(new Vector3(x, .783f, -.034f), new Vector3(.297f, .052f, .53f), Quaternion.identity);
            }
            wood.Box(new Vector3(0f, .451f, -.132f), new Vector3(1.24f, .146f, .178f), Quaternion.identity);

            AddMesh("Woodwork", parent, walnut, wood);
            AddMesh("Rails and feet", parent, leather, dark);
            AddMesh("Brass inlay", parent, brass, gold);
            AddMesh("Felt", parent, felt, surface);
            AddNumberLabel(parent, font, "Front title", "R U L E T A", new Vector3(0f, .849f, .532f),
                Quaternion.Euler(0f, 180f, 0f), 34f, new Vector2(.36f, .065f));
        }

        void MakeBowl(Transform parent, Material walnut, Material mahogany, Material brass)
        {
            var wood = new MeshDraft();
            wood.Ring(.405f, .075f, .426f, .093f);
            wood.Ring(.432f, .093f, WheelRadius, .081f);
            wood.Ring(WheelRadius, .081f, WheelRadius, .016f);
            wood.Ring(WheelRadius, .016f, .414f, .006f);
            var track = new MeshDraft();
            track.Ring(.352f, .058f, .405f, .075f);

            var gold = new MeshDraft();
            gold.Ring(.426f, .093f, .432f, .093f);
            gold.Ring(.403f, .075f, .407f, .077f);
            gold.Ring(.350f, .058f, .354f, .059f);
            for (int i = 0; i < 8; ++i)
            {
                float angle = 22.5f + i * 45f;
                gold.Box(At(.365f, .064f, angle), new Vector3(.017f, .008f, .017f),
                    Quaternion.Euler(0f, angle + 45f, 0f));
            }

            AddMesh("Wheel casing", parent, walnut, wood);
            AddMesh("Ball track", parent, mahogany, track);
            AddMesh("Wheel rim and deflectors", parent, brass, gold);
        }

        void MakeRotor(Transform parent, TMP_FontAsset font, Material red, Material black, Material zero, Material brass,
            Material walnut)
        {
            var pocketMeshes = new[] { new MeshDraft(), new MeshDraft(), new MeshDraft() };
            var dividers = new MeshDraft();
            for (int i = 0; i < PocketNumbers.Length; i++)
            {
                float angle = i * PocketDegrees;
                float edge = angle - PocketDegrees * .5f;
                float next = edge + PocketDegrees;
                var pockets = pocketMeshes[i == 0 ? 0 : i % 2 == 1 ? 1 : 2];
                pockets.Sector(.230f, .026f, .309f, .026f, edge, next, 4);
                pockets.Sector(.309f, .026f, .312f, .058f, edge, next, 4);
                pockets.Sector(.312f, .058f, .350f, .058f, edge, next, 4);
                dividers.Box(At(.269f, .038f, edge), new Vector3(.0055f, .023f, .080f),
                    Quaternion.Euler(0f, edge, 0f));
                dividers.Sector(.311f, .0585f, .350f, .0585f, edge - .38f, edge + .38f, 1);

                AddNumberLabel(parent, font, $"Pocket_{PocketNumbers[i]}", PocketNumbers[i].ToString(),
                    At(.331f, .0595f, angle), Quaternion.Euler(0f, angle, 0f) * FlatText, 24f,
                    new Vector2(.048f, .035f));
            }

            var cone = new MeshDraft();
            cone.Ring(.021f, .108f, .087f, .085f);
            cone.Ring(.087f, .085f, .194f, .056f);
            cone.Ring(.194f, .056f, .229f, .053f);
            cone.Ring(.229f, .053f, .230f, .026f);

            dividers.Ring(.0f, .132f, .015f, .132f);
            dividers.Ring(.015f, .132f, .021f, .114f);
            dividers.Ring(.021f, .114f, .033f, .104f);
            dividers.Ring(.086f, .086f, .092f, .085f);
            dividers.Ring(.185f, .059f, .194f, .0565f);
            dividers.Ring(.226f, .054f, .231f, .054f);

            AddMesh("Green zero", parent, zero, pocketMeshes[0]);
            AddMesh("Red numbered pockets", parent, red, pocketMeshes[1]);
            AddMesh("Black numbered pockets", parent, black, pocketMeshes[2]);
            AddMesh("Wheel cone", parent, walnut, cone);
            AddMesh("Pocket dividers and spindle", parent, brass, dividers);
        }

        static void AddNumberLabel(Transform parent, TMP_FontAsset font, string name, string caption, Vector3 position,
            Quaternion rotation, float fontSize, Vector2 size)
        {
            var label = Child(name, parent).gameObject.AddComponent<TextMeshPro>();
            if (font)
                label.font = font;
            label.transform.SetLocalPositionAndRotation(position, rotation);
            label.transform.localScale = Vector3.one * .01f;
            label.rectTransform.sizeDelta = size * 100f;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = IvoryInk;
            label.text = caption;
            label.renderer.shadowCastingMode = ShadowCastingMode.Off;
            label.renderer.receiveShadows = false;
            if (!Application.isPlaying)
                label.ForceMeshUpdate(true, true);
        }

        Material MakeMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            m_GeneratedAssets.Add(material);
            return material;
        }

        Transform AddMesh(string name, Transform parent, Material material, MeshDraft draft)
        {
            var mesh = draft.Build(name);
            m_GeneratedAssets.Add(mesh);
            var part = Child(name, parent);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        static Transform Child(string name, Transform parent)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        static Vector3 At(float radius, float height, float angle)
        {
            float radians = angle * Mathf.Deg2Rad;
            return new Vector3(radius * Mathf.Sin(radians), height, radius * Mathf.Cos(radians));
        }

        public void ReleaseGeneratedAssets()
        {
            ++m_SpinVersion;
            IsSpinning = false;
            LandedNumber = null;
            if (m_Visuals)
                DestroyGenerated(m_Visuals.gameObject);
            m_Visuals = null;
            m_Rotor = null;
            m_Ball = null;
            ReleaseMeshResources();
        }

        void OnDestroy() => ReleaseMeshResources();

        void ReleaseMeshResources()
        {
            foreach (var asset in m_GeneratedAssets)
                DestroyGenerated(asset);
            m_GeneratedAssets.Clear();
        }

        static void DestroyGenerated(Object asset)
        {
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }

        sealed class MeshDraft
        {
            readonly List<Vector3> m_Vertices = new();
            readonly List<int> m_Indices = new();

            public void Ring(float inner, float innerY, float outer, float outerY) =>
                Sector(inner, innerY, outer, outerY, 0f, 360f, CircleSegments);

            public void Sector(float inner, float innerY, float outer, float outerY, float start, float end, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = Mathf.Lerp(start, end, (float)i / count);
                    float b = Mathf.Lerp(start, end, (float)(i + 1) / count);
                    Quad(At(inner, innerY, a), At(outer, outerY, a), At(outer, outerY, b), At(inner, innerY, b));
                }
            }

            public void Slab(float width, float depth, float radius, float low, float high)
            {
                var boundary = Outline(width, depth, radius);
                for (int i = 0; i < boundary.Length; ++i)
                {
                    var a = boundary[i];
                    var b = boundary[(i + 1) % boundary.Length];
                    Vector3 aLow = Point(a, low);
                    Vector3 bLow = Point(b, low);
                    Vector3 aHigh = Point(a, high);
                    Vector3 bHigh = Point(b, high);
                    Quad(aHigh, aLow, bLow, bHigh);
                    Triangle(new Vector3(0f, high, 0f), aHigh, bHigh);
                    Triangle(new Vector3(0f, low, 0f), bLow, aLow);
                }
            }

            public void Edge(float outerWidth, float outerDepth, float outerRadius, float outerY, float innerWidth,
                float innerDepth, float innerRadius, float innerY)
            {
                var inner = Outline(innerWidth, innerDepth, innerRadius);
                var outer = Outline(outerWidth, outerDepth, outerRadius);
                for (int i = 0; i < inner.Length; ++i)
                {
                    int next = (i + 1) % inner.Length;
                    Quad(Point(inner[i], innerY), Point(outer[i], outerY), Point(outer[next], outerY),
                        Point(inner[next], innerY));
                }
            }

            static Vector2[] Outline(float width, float depth, float radius)
            {
                const int cornerSteps = 9;
                float x = width * .5f - radius;
                float z = depth * .5f - radius;
                var corners = new[] { new Vector2(x, z), new Vector2(x, -z), new Vector2(-x, -z), new Vector2(-x, z) };
                var outline = new Vector2[corners.Length * cornerSteps];
                for (int corner = 0; corner < corners.Length; ++corner)
                {
                    for (int i = 0; i < cornerSteps; ++i)
                    {
                        float angle = (corner * 90f + 90f * i / (cornerSteps - 1)) * Mathf.Deg2Rad;
                        outline[corner * cornerSteps + i] = corners[corner] + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                    }
                }
                return outline;
            }

            static Vector3 Point(Vector2 point, float y) => new(point.x, y, point.y);

            public void Box(Vector3 center, Vector3 size, Quaternion rotation)
            {
                var half = size * .5f;
                Vector3 PointAt(int x, int y, int z) => center + rotation * new Vector3(x * half.x, y * half.y, z * half.z);
                Vector3 a = PointAt(-1, -1, -1);
                Vector3 b = PointAt(1, -1, -1);
                Vector3 c = PointAt(1, -1, 1);
                Vector3 d = PointAt(-1, -1, 1);
                Vector3 e = PointAt(-1, 1, -1);
                Vector3 f = PointAt(1, 1, -1);
                Vector3 g = PointAt(1, 1, 1);
                Vector3 h = PointAt(-1, 1, 1);
                Quad(a, b, c, d);
                Quad(e, h, g, f);
                Quad(a, e, f, b);
                Quad(c, g, h, d);
                Quad(b, f, g, c);
                Quad(d, h, e, a);
            }

            public void Sphere(float radius)
            {
                const int rings = 14;
                const int columns = 24;
                for (int i = 0; i <= rings; i++)
                {
                    float phi = Mathf.PI * i / rings;
                    for (int j = 0; j < columns; j++)
                        m_Vertices.Add(At(radius * Mathf.Sin(phi), radius * Mathf.Cos(phi), 360f * j / columns));
                }
                for (int i = 0; i < rings; i++)
                {
                    for (int j = 0; j < columns; j++)
                    {
                        int a = i * columns + j;
                        int b = i * columns + (j + 1) % columns;
                        Indices(a, a + columns, b + columns);
                        Indices(a, b + columns, b);
                    }
                }
            }

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int index = m_Vertices.Count;
                m_Vertices.Add(a);
                m_Vertices.Add(b);
                m_Vertices.Add(c);
                Indices(index, index + 1, index + 2);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int index = m_Vertices.Count;
                m_Vertices.Add(a);
                m_Vertices.Add(b);
                m_Vertices.Add(c);
                m_Vertices.Add(d);
                Indices(index, index + 1, index + 2);
                Indices(index, index + 2, index + 3);
            }

            void Indices(int a, int b, int c)
            {
                m_Indices.Add(a);
                m_Indices.Add(b);
                m_Indices.Add(c);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(m_Vertices);
                mesh.SetTriangles(m_Indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
