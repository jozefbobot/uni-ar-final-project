using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class DartboardArt : MonoBehaviour
    {
        public const float FaceZ = .055f;

        const float SegmentAngle = 360f / DartsRound.SectorCount;
        const int RingSteps = DartsRound.SectorCount * 5;
        const float NumberRadius = .267f;
        const float WireZ = FaceZ + .0011f;

        static readonly Color WalnutEdge = new Color32(59, 33, 27, 255);
        static readonly Color Walnut = new Color32(108, 62, 42, 255);
        static readonly Color Brass = new Color32(214, 160, 83, 255);
        static readonly Color Steel = new Color32(178, 172, 145, 255);
        static readonly Color Dark = new Color32(25, 30, 29, 255);
        static readonly Color Ivory = new Color32(240, 220, 181, 255);
        static readonly Color Red = new Color32(170, 43, 53, 255);
        static readonly Color Green = new Color32(27, 128, 92, 255);
        static readonly Color PlayerBlue = new Color32(48, 121, 224, 255);
        static readonly Color BotRed = new Color32(209, 53, 65, 255);
        readonly List<Object> m_Assets = new();
        readonly List<(Mesh mesh, Material material)> m_DartParts = new();
        Transform m_Board;
        Mesh m_DartFlights;
        Material m_PlayerFlights;
        Material m_BotFlights;

        public void Initialize(TMP_FontAsset font)
        {
            if (m_Board)
                return;

            Shader shader = FindLitShader();
            m_Board = new GameObject("Dartboard walnut plaque").transform;
            m_Board.SetParent(transform, false);

            Material walnut = MakeMaterial(shader, "Stained walnut", Walnut, 0f, .33f);
            Material edge = MakeMaterial(shader, "Walnut carving", WalnutEdge, 0f, .28f);
            Material brass = MakeMaterial(shader, "Brass fittings", Brass, .36f, .49f);
            Material steel = MakeMaterial(shader, "Dartboard spider", Steel, .32f, .38f);
            Material dark = MakeMaterial(shader, "Dark sisal and number ring", Dark, 0f, .19f);
            Material ivory = MakeMaterial(shader, "Natural sisal", Ivory, 0f, .16f);
            Material red = MakeMaterial(shader, "Crimson sisal", Red, 0f, .18f);
            Material green = MakeMaterial(shader, "Emerald sisal", Green, 0f, .18f);

            BuildPlaque(walnut, edge, brass);
            BuildFace(dark, ivory, red, green, brass, steel);
            for (int i = 0; i < DartsRound.SectorCount; i++)
                AddNumber(font, DartsRound.SectorNumbers[i], i * SegmentAngle);

            if (m_DartParts.Count == 0)
                BuildDart(shader, brass, steel, dark);
        }

        void BuildPlaque(Material walnut, Material edge, Material brass)
        {
            var outer = ClippedOutline(.330f, -.735f, .520f, .058f);
            var inner = ClippedOutline(.318f, -.723f, .508f, .052f);
            var border = ClippedOutline(.309f, -.714f, .499f, .047f);
            var borderInset = ClippedOutline(.307f, -.712f, .497f, .046f);
            var support = new MeshDraft();
            support.Plate(outer, .002f, .022f);
            support.OutlineBand(outer, .022f, inner, .030f);
            var panel = new MeshDraft();
            panel.Plate(inner, .020f, .030f);
            var gold = new MeshDraft();
            gold.OutlineBand(border, .031f, borderInset, .031f);
            var scoreboard = ClippedOutline(.275f, .335f, .483f, .013f);
            var scoreboardInset = ClippedOutline(.272f, .338f, .480f, .012f);
            support.Plate(scoreboard, .0301f, .033f);
            gold.OutlineBand(scoreboard, .0335f, scoreboardInset, .0335f);

            var controls = ClippedOutline(.255f, -.706f, -.322f, .017f);
            var controlsInset = ClippedOutline(.253f, -.704f, -.324f, .016f);
            support.Plate(controls, .0301f, .032f);
            gold.OutlineBand(controls, .0325f, controlsInset, .0325f);

            // Shallow grain cuts and flush screw heads break up the visible corners.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 18; i++)
                {
                    float y = -.642f + .061f * i;
                    float x = side * (.288f + .0055f * Mathf.Cos(i * 1.495f));
                    support.Quad(new Vector3(x - .010f, y, .0302f), new Vector3(x, y - .001f, .0302f),
                        new Vector3(x + .012f, y + .0019f, .0302f), new Vector3(x, y + .0014f, .0302f));
                }

                foreach (float y in new[] { .440f, -.674f })
                {
                    var screw = new Vector3(side * .293f, y, .031f);
                    gold.Band(0f, .0048f, .0345f, .0335f, 0f, 360f, 10, screw);
                    support.Quad(screw + new Vector3(-.0028f, -.00045f, .0037f),
                        screw + new Vector3(.0028f, -.00045f, .0037f),
                        screw + new Vector3(.0028f, .00045f, .0037f),
                        screw + new Vector3(-.0028f, .00045f, .0037f));
                }
            }

            AddDraft("Walnut backing and edge cuts", m_Board, edge, support);
            AddDraft("Walnut face", m_Board, walnut, panel);
            AddDraft("Brass plaque border", m_Board, brass, gold);
        }

        void BuildFace(Material darkMaterial, Material ivoryMaterial, Material redMaterial, Material greenMaterial,
            Material brassMaterial, Material steelMaterial)
        {
            float radius = DartsRound.BoardRadius;
            float bull = radius * DartsRound.InnerBullRatio;
            float outerBull = radius * DartsRound.OuterBullRatio;
            float innerTriple = radius * DartsRound.TripleInnerRatio;
            float outerTriple = radius * DartsRound.TripleOuterRatio;
            float innerDouble = radius * DartsRound.DoubleInnerRatio;

            var dark = new MeshDraft();
            var pale = new MeshDraft();
            var red = new MeshDraft();
            var green = new MeshDraft();
            var gold = new MeshDraft();
            var wire = new MeshDraft();
            dark.Ring(0f, .053f, .286f, .053f);
            dark.Ring(.286f, .053f, .295f, .039f);
            dark.Ring(.295f, .039f, .295f, .030f);
            gold.Ring(.284f, .055f, .289f, .055f);
            gold.Ring(.289f, .055f, .294f, .047f);
            gold.Ring(.294f, .047f, .295f, .039f);
            dark.Ring(radius + .003f, .054f, radius + .012f, .053f);

            for (int i = 0; i < DartsRound.SectorCount; i++)
            {
                float center = i * SegmentAngle;
                float start = center - SegmentAngle / 2f;
                float end = center + SegmentAngle / 2f;
                bool darkSegment = i % 2 == 0;
                MeshDraft single = darkSegment ? dark : pale;
                MeshDraft multiplied = darkSegment ? red : green;
                single.Band(outerBull, innerTriple, FaceZ, FaceZ, start, end, 5);
                multiplied.Band(innerTriple, outerTriple, FaceZ, FaceZ, start, end, 5);
                single.Band(outerTriple, innerDouble, FaceZ, FaceZ, start, end, 5);
                multiplied.Band(innerDouble, radius, FaceZ, FaceZ, start, end, 5);
                wire.Spoke(outerBull, radius, start, .00078f, WireZ);
            }

            red.Ring(0f, FaceZ, bull, FaceZ);
            green.Ring(bull, FaceZ, outerBull, FaceZ);
            foreach (float boundary in new[] { bull, outerBull, innerTriple, outerTriple, innerDouble, radius })
                wire.Ring(boundary - .00048f, WireZ, boundary + .00048f, WireZ);

            AddDraft("Number ring and dark scoring wedges", m_Board, darkMaterial, dark);
            AddDraft("Ivory scoring wedges", m_Board, ivoryMaterial, pale);
            AddDraft("Red doubles, triples and inner bull", m_Board, redMaterial, red);
            AddDraft("Green doubles, triples and outer bull", m_Board, greenMaterial, green);
            AddDraft("Brass rim bevel", m_Board, brassMaterial, gold);
            AddDraft("Steel scoring dividers", m_Board, steelMaterial, wire);
        }

        void AddNumber(TMP_FontAsset font, int number, float angle)
        {
            var label = new GameObject("Dartboard number " + number).AddComponent<TextMeshPro>();
            label.transform.SetParent(m_Board, false);
            label.transform.SetLocalPositionAndRotation(At(NumberRadius, .057f, angle), Quaternion.Euler(0f, 180f, 0f));
            label.transform.localScale = Vector3.one * .01f;
            if (font)
                label.font = font;

            label.rectTransform.sizeDelta = new Vector2(5.6f, 3.5f);
            label.fontSize = 33f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = number.ToString();
            label.color = Ivory;
            label.renderer.shadowCastingMode = ShadowCastingMode.Off;
            label.renderer.receiveShadows = false;
            if (!Application.isPlaying)
                label.ForceMeshUpdate(true, true);
        }

        public Transform CreateDart(Transform parent, bool isBot = false)
        {
            if (m_DartParts.Count == 0)
            {
                Shader shader = FindLitShader();
                BuildDart(shader, MakeMaterial(shader, "Dart brass grip", Brass, .40f, .48f),
                    MakeMaterial(shader, "Dart steel", Steel, .32f, .40f),
                    MakeMaterial(shader, "Dart shaft", Dark, 0f, .26f));
            }

            var dart = new GameObject(isBot ? "Bot sport dart" : "Player sport dart").transform;
            dart.SetParent(parent, false);
            foreach (var (mesh, material) in m_DartParts)
                AddMesh(mesh.name, dart, material, mesh);
            AddMesh(m_DartFlights.name, dart, isBot ? m_BotFlights : m_PlayerFlights, m_DartFlights);
            return dart;
        }

        void BuildDart(Shader shader, Material brass, Material steel, Material shaft)
        {
            m_PlayerFlights = MakeMaterial(shader, "Blue player dart flights", PlayerBlue, .04f, .35f);
            m_BotFlights = MakeMaterial(shader, "Red bot dart flights", BotRed, .04f, .35f);
            var point = new MeshDraft();
            point.Band(0f, .0027f, 0f, -.033f, 0f, 360f, 12);
            var grip = new MeshDraft();
            grip.Band(.0027f, .007f, -.033f, -.044f, 0f, 360f, 12);
            grip.Band(.007f, .007f, -.044f, -.082f, 0f, 360f, 12);
            grip.Band(.007f, .0036f, -.082f, -.090f, 0f, 360f, 12);
            var dark = new MeshDraft();
            dark.Band(.0036f, .0036f, -.089f, -.152f, 0f, 360f, 10);
            dark.Band(.0036f, 0f, -.152f, -.155f, 0f, 360f, 10);
            for (int i = 0; i < 5; i++)
            {
                float z = -.047f - i * .0075f;
                dark.Band(.00715f, .00715f, z + .0008f, z - .0008f, 0f, 360f, 12);
            }

            var flights = new MeshDraft();
            for (int i = 0; i < 4; i++)
            {
                var twist = Quaternion.AngleAxis(25f + i * 90f, Vector3.forward);
                Vector3 front = twist * new Vector3(.002f, 0f, -.107f);
                Vector3 tip = twist * new Vector3(.032f, 0f, -.134f);
                Vector3 trailing = twist * new Vector3(.021f, 0f, -.156f);
                Vector3 stem = twist * new Vector3(.002f, 0f, -.151f);
                flights.Quad(front, tip, trailing, stem);
                flights.Quad(stem, trailing, tip, front);
            }

            m_DartParts.Add((StoreMesh("Dart point", point), steel));
            m_DartParts.Add((StoreMesh("Dart brass grip", grip), brass));
            m_DartParts.Add((StoreMesh("Dart shaft and grip rings", dark), shaft));
            m_DartFlights = StoreMesh("Dart flights", flights);
        }

        static Shader FindLitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new System.InvalidOperationException("The dartboard requires the URP Lit shader.");
            return shader;
        }

        Material MakeMaterial(Shader shader, string name, Color color, float metallic, float smoothness)
        {
            var material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            m_Assets.Add(material);
            return material;
        }

        Mesh StoreMesh(string name, MeshDraft draft)
        {
            var mesh = draft.Build(name);
            m_Assets.Add(mesh);
            return mesh;
        }

        void AddDraft(string name, Transform parent, Material material, MeshDraft draft) =>
            AddMesh(name, parent, material, StoreMesh(name, draft));

        static void AddMesh(string name, Transform parent, Material material, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void ReleaseGeneratedAssets()
        {
            if (m_Board)
                DestroyGenerated(m_Board.gameObject);
            m_Board = null;
            ReleaseMeshResources();
        }

        void OnDestroy() => ReleaseMeshResources();

        void ReleaseMeshResources()
        {
            foreach (var asset in m_Assets)
                DestroyGenerated(asset);
            m_Assets.Clear();
            m_DartParts.Clear();
            m_DartFlights = null;
            m_PlayerFlights = null;
            m_BotFlights = null;
        }

        static void DestroyGenerated(Object asset)
        {
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }

        static Vector2[] ClippedOutline(float halfWidth, float bottom, float top, float corner) => new Vector2[] {
            new(-halfWidth + corner, bottom), new(halfWidth - corner, bottom),
            new(halfWidth, bottom + corner), new(halfWidth, top - corner),
            new(halfWidth - corner, top), new(-halfWidth + corner, top),
            new(-halfWidth, top - corner), new(-halfWidth, bottom + corner)
        };

        static Vector3 At(float radius, float z, float angle)
        {
            float radians = angle * Mathf.Deg2Rad;
            return new Vector3(-radius * Mathf.Sin(radians), radius * Mathf.Cos(radians), z);
        }

        sealed class MeshDraft
        {
            readonly List<Vector3> m_Vertices = new();
            readonly List<int> m_Indices = new();

            public void Ring(float inner, float innerZ, float outer, float outerZ) =>
                Band(inner, outer, innerZ, outerZ, 0f, 360f, RingSteps);

            public void Band(float inner, float outer, float innerZ, float outerZ, float start, float end,
                int segments, Vector3 offset = default)
            {
                for (int i = 0; i < segments; i++)
                {
                    float a = Mathf.Lerp(start, end, (float)i / segments);
                    float b = Mathf.Lerp(start, end, (float)(i + 1) / segments);
                    Vector3 innerA = At(inner, innerZ, a) + offset;
                    Vector3 outerA = At(outer, outerZ, a) + offset;
                    Vector3 outerB = At(outer, outerZ, b) + offset;
                    if (inner == 0f)
                        Triangle(innerA, outerA, outerB);
                    else if (outer == 0f)
                        Triangle(innerA, outerA, At(inner, innerZ, b) + offset);
                    else
                        Quad(innerA, outerA, outerB, At(inner, innerZ, b) + offset);
                }
            }

            public void Spoke(float inner, float outer, float angle, float width, float z)
            {
                Vector3 bottom = At(inner, z, angle);
                Vector3 top = At(outer, z, angle);
                Vector3 side = At(width / 2f, 0f, angle + 90f);
                Quad(bottom - side, top - side, top + side, bottom + side);
            }

            public void Plate(Vector2[] outline, float back, float front)
            {
                var frontOrigin = new Vector3(outline[0].x, outline[0].y, front);
                var backOrigin = new Vector3(outline[0].x, outline[0].y, back);
                for (int i = 1; i < outline.Length - 1; i++)
                {
                    Triangle(frontOrigin, Point(outline[i], front), Point(outline[i + 1], front));
                    Triangle(backOrigin, Point(outline[i + 1], back), Point(outline[i], back));
                }

                for (int i = 0; i < outline.Length; i++)
                {
                    int next = (i + 1) % outline.Length;
                    Quad(Point(outline[i], front), Point(outline[i], back),
                        Point(outline[next], back), Point(outline[next], front));
                }
            }

            public void OutlineBand(Vector2[] outer, float outerZ, Vector2[] inner, float innerZ)
            {
                for (int i = 0; i < outer.Length; i++)
                {
                    int next = (i + 1) % outer.Length;
                    Quad(Point(outer[i], outerZ), Point(outer[next], outerZ),
                        Point(inner[next], innerZ), Point(inner[i], innerZ));
                }
            }

            static Vector3 Point(Vector2 p, float z) => new(p.x, p.y, z);

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = m_Vertices.Count;
                m_Vertices.Add(a);
                m_Vertices.Add(b);
                m_Vertices.Add(c);
                m_Vertices.Add(d);
                AddIndices(start, start + 1, start + 2);
                AddIndices(start, start + 2, start + 3);
            }

            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = m_Vertices.Count;
                m_Vertices.Add(a);
                m_Vertices.Add(b);
                m_Vertices.Add(c);
                AddIndices(start, start + 1, start + 2);
            }

            void AddIndices(int a, int b, int c)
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
