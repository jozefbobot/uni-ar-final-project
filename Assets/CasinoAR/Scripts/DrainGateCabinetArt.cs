using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class DrainGateCabinetArt : MonoBehaviour
    {
        public const float Width = 1.10f;
        public const float Height = 2.12f;
        public const float Depth = .84f;

        static readonly Color Stone = new Color32(226, 211, 180, 255);
        static readonly Color CutStone = new Color32(164, 151, 125, 255);
        static readonly Color Brass = new Color32(231, 160, 59, 255);
        static readonly Color Copper = new Color32(154, 93, 72, 255);
        static readonly Color Iron = new Color32(26, 46, 51, 255);
        static readonly Color Glass = new Color32(21, 17, 37, 255);
        static readonly Color Violet = new Color32(147, 76, 238, 255);
        static readonly Color Emerald = new Color32(59, 219, 188, 255);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        readonly List<Object> m_Assets = new();
        Transform m_Art;
        Material m_VioletLamp;
        Material m_EmeraldLamp;
        bool m_Spinning;
        float m_WinUntil;
        bool m_Bonus;

        public void Initialize(TMP_FontAsset font)
        {
            if (m_Art)
                return;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject("Drain gate stonework and machinery");
            root.transform.SetParent(transform, false);
            m_Art = root.transform;

            var stone = new MeshDraft();
            var cutStone = new MeshDraft();
            var brass = new MeshDraft();
            var copper = new MeshDraft();
            var iron = new MeshDraft();
            var glass = new MeshDraft();
            var violet = new MeshDraft();
            var fluid = new MeshDraft();

            // A limestone plinth and a stepped temple arch form the silhouette.
            cutStone.Plate(Octagon(.535f, .008f, .165f, .044f), -.353f, .470f);
            stone.Plate(Octagon(.550f, 0f, .079f, .036f), -.36f, .48f);
            stone.Plate(Octagon(.526f, .116f, .191f, .038f), -.351f, .458f);
            iron.Plate(Octagon(.498f, .052f, .102f, .019f), -.357f, .482f);
            brass.Box(0f, .103f, .484f, .79f, .012f, .012f);
            iron.Plate(Octagon(.492f, .139f, 1.794f, .069f), -.329f, .420f);
            BuildVault(stone, cutStone, brass, iron, violet);
            stone.Plate(GateProfile(.534f, 1.733f, 2.106f, .138f), .414f, .455f);
            brass.Plate(GateProfile(.463f, 1.752f, 2.065f, .114f), .453f, .469f);
            glass.Plate(GateProfile(.445f, 1.767f, 2.045f, .109f), .466f, .475f);
            brass.Box(0f, 1.764f, .479f, .908f, .018f, .018f);

            // Keep the interaction surface flat and the frame clear of its touch targets.
            glass.Box(0f, 1.300f, .430f, .968f, .856f, .034f);
            brass.Box(0f, .868f, .451f, .984f, .018f, .025f);
            brass.Box(0f, 1.731f, .451f, .984f, .015f, .025f);
            brass.Plate(Octagon(.435f, .208f, .794f, .075f), .409f, .437f);
            glass.Plate(Octagon(.411f, .230f, .771f, .065f), .435f, .446f);
            stone.Plate(Octagon(.355f, .277f, .733f, .048f), .446f, .454f);
            iron.Plate(Octagon(.326f, .301f, .710f, .047f), .454f, .461f);
            cutStone.Box(0f, .812f, .408f, 1.018f, .073f, .118f);
            stone.Box(0f, .849f, .414f, 1.048f, .025f, .124f);

            BuildSide(-1f, stone, cutStone, brass, copper, iron, violet, fluid);
            BuildSide(1f, stone, cutStone, brass, copper, iron, violet, fluid);
            BuildValve(brass, copper, iron, fluid);
            BuildCrest(brass, copper, violet);

            AddMesh("Limestone", stone, MakeMaterial(shader, "Limestone", Stone, 0f, .27f));
            AddMesh("Carved stone shadow", cutStone, MakeMaterial(shader, "Stone cuts", CutStone, 0f, .24f));
            AddMesh("Brass trim", brass, MakeMaterial(shader, "Aged brass", Brass, .37f, .43f));
            AddMesh("Copper pipework", copper, MakeMaterial(shader, "Copper", Copper, .34f, .35f));
            AddMesh("Cast iron", iron, MakeMaterial(shader, "Cast iron", Iron, .13f, .35f));
            AddMesh("Dark inlays and monitor recess", glass, MakeMaterial(shader, "Dark inlay", Glass, .08f, .26f));
            m_VioletLamp = MakeLamp(shader, "Violet light", Violet);
            m_EmeraldLamp = MakeLamp(shader, "Emerald light", Emerald);
            AddMesh("Violet torches and crest", violet, m_VioletLamp);
            AddMesh("Emerald channels", fluid, m_EmeraldLamp);

            AddLabel(font, "Small marquee title", "G A T E S  O F", 1.962f, .031f, Brass);
            AddLabel(font, "Machine name", "ŽUMPIZMUS", 1.876f, .084f, Stone);
            UpdateLights();
        }

        static void BuildVault(MeshDraft stone, MeshDraft cutStone, MeshDraft brass, MeshDraft iron, MeshDraft violet)
        {
            cutStone.Plate(GateProfile(.520f, 1.732f, 2.081f, .157f), -.322f, .443f);
            for (int i = 0; i < 3; i++)
            {
                float z = -.284f + .294f * i;
                stone.Plate(GateProfile(.542f, 1.717f, Height - .006f, .170f), z - .022f, z + .022f);
                brass.Plate(GateProfile(.545f, 1.716f, Height, .170f), z - .005f, z + .005f);
            }

            // A dark ridge carries the pressure circuit between the raised vault ribs.
            iron.Box(0f, 2.084f, .021f, .168f, .009f, .672f);
            brass.Box(0f, 2.090f, .021f, .138f, .007f, .645f);
            iron.Box(0f, 2.095f, .021f, .103f, .007f, .620f);
            for (int i = 0; i < 4; i++)
                violet.Box(0f, 2.101f, -.197f + .149f * i, .038f, .009f, .088f);
        }

        static void BuildSide(float side, MeshDraft stone, MeshDraft cutStone, MeshDraft brass, MeshDraft copper,
            MeshDraft iron, MeshDraft violet, MeshDraft fluid)
        {
            float x = side * .513f;
            cutStone.Box(x, .954f, .307f, .075f, 1.541f, .232f);
            stone.Box(x, 1.282f, .370f, .063f, .943f, .139f);
            for (int i = 0; i < 3; i++)
            {
                float lineX = x + (i - 1) * .019f;
                cutStone.Box(lineX, 1.284f, .444f, .006f, .868f, .012f);
            }

            for (int i = 0; i < 3; i++)
            {
                float height = .862f + i * .027f;
                stone.Box(x, height, .384f, .074f - i * .004f, .017f, .158f);
                stone.Box(x, 1.729f - i * .026f, .384f, .074f - i * .004f, .017f, .158f);
            }

            brass.Box(side * .485f, 1.295f, .444f, .011f, .852f, .020f);
            violet.Box(side * .492f, 1.295f, .455f, .006f, .749f, .008f);
            iron.Box(side * .478f, 1.008f, -.117f, .045f, .916f, .205f);
            cutStone.Box(x, .234f, -.069f, .065f, .074f, .476f);
            cutStone.Box(x, 1.703f, -.069f, .065f, .074f, .476f);

            // Side-facing conduits remain legible when viewed from the room.
            float pipeX = side * .505f;
            var lower = new Vector3(pipeX, .37f, .277f);
            var upper = new Vector3(pipeX, 1.602f, .251f);
            var bendLow = new Vector3(pipeX, .307f, .136f);
            var bendHigh = new Vector3(pipeX, 1.592f, .052f);
            copper.Pipe(new Vector3[] {
                lower, new(pipeX, .324f, .237f), bendLow, new(pipeX, .327f, .059f),
                new(pipeX, .404f, .019f), new(pipeX, 1.540f, .019f), bendHigh,
                new(pipeX, 1.623f, .131f), new(pipeX, 1.623f, .198f), upper
            }, .034f, Vector3.right);
            brass.Cylinder(new Vector3(pipeX, .501f, .019f), new Vector3(pipeX, .534f, .019f), .043f);
            brass.Cylinder(new Vector3(pipeX, 1.448f, .019f), new Vector3(pipeX, 1.481f, .019f), .043f);
            copper.Cylinder(new Vector3(pipeX, .572f, .019f), new Vector3(pipeX, 1.395f, .019f), .038f);

            // A narrow crystal inlet with brass end caps sits next to the copper return.
            float inletZ = -.191f;
            fluid.Cylinder(new Vector3(pipeX, .596f, inletZ), new Vector3(pipeX, 1.427f, inletZ), .027f);
            for (int i = 0; i < 4; i++)
            {
                float y = .596f + .277f * i;
                brass.Cylinder(new Vector3(pipeX, y - .013f, inletZ),
                    new Vector3(pipeX, y + .013f, inletZ), .035f);
            }

            for (int i = 0; i < 4; i++)
            {
                float y = .289f + .147f * i;
                brass.Cylinder(new Vector3(side * .381f, y, .438f),
                    new Vector3(side * .381f, y, .451f), .012f, 6);
            }
        }

        static void BuildValve(MeshDraft brass, MeshDraft copper, MeshDraft iron, MeshDraft fluid)
        {
            var center = new Vector3(0f, .505f, .468f);
            brass.Cylinder(center - Vector3.forward * .015f, center, .174f, 24);
            iron.Cylinder(center, center + Vector3.forward * .006f, .154f, 24);
            fluid.Cylinder(center + Vector3.forward * .005f, center + Vector3.forward * .010f, .134f, 24);
            copper.Cylinder(center + Vector3.forward * .007f, center + Vector3.forward * .016f, .111f, 24);
            iron.Cylinder(center + Vector3.forward * .015f, center + Vector3.forward * .018f, .094f, 18);

            var rim = new Vector3[25];
            for (int i = 0; i < rim.Length; i++)
            {
                float angle = i * Mathf.PI / 12f;
                rim[i] = center + new Vector3(.081f * Mathf.Cos(angle), .081f * Mathf.Sin(angle), .025f);
            }

            brass.Pipe(rim, .009f, Vector3.forward);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 2f * Mathf.PI / 5f;
                var hub = center + Vector3.forward * .025f;
                brass.Cylinder(hub, hub + .077f * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f), .007f);
            }
            brass.Cylinder(center + Vector3.forward * .021f, center + Vector3.forward * .041f, .030f, 10);
            fluid.Cylinder(center + Vector3.forward * .040f, center + Vector3.forward * .045f, .017f, 10);
        }

        static void BuildCrest(MeshDraft brass, MeshDraft copper, MeshDraft violet)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .355f;
                brass.Cylinder(new Vector3(x, 1.932f, .471f), new Vector3(x, 1.932f, .484f), .041f, 8);
                violet.Cylinder(new Vector3(x, 1.932f, .483f), new Vector3(x, 1.932f, .489f), .029f, 8);
                copper.Box(x, 1.806f, .479f, .118f, .008f, .013f);

                var trace = new Vector3[] {
                    new(side * .478f, 1.802f, .468f), new(side * .478f, 1.921f, .468f),
                    new(side * .431f, 1.973f, .468f), new(side * .358f, 2.008f, .468f),
                    new(side * .248f, 2.037f, .468f)
                };
                brass.Pipe(trace, .012f, Vector3.forward, 6, capped: true);
                for (int i = 0; i < trace.Length; i++)
                    trace[i] += Vector3.forward * .008f;
                violet.Pipe(trace, .007f, Vector3.forward, 6, capped: true);
            }

            var crown = new Vector2[] { new(-.046f, 2.045f), new(0f, 2.018f), new(.046f, 2.045f), new(0f, 2.098f) };
            brass.Plate(crown, .454f, .480f);
            var gem = new Vector2[] { new(-.027f, 2.046f), new(0f, 2.028f), new(.027f, 2.046f), new(0f, 2.083f) };
            violet.Plate(gem, .478f, .490f);
        }

        static Vector2[] Octagon(float halfWidth, float bottom, float top, float corner) => new Vector2[] {
            new(-halfWidth + corner, bottom), new(halfWidth - corner, bottom),
            new(halfWidth, bottom + corner), new(halfWidth, top - corner),
            new(halfWidth - corner, top), new(-halfWidth + corner, top),
            new(-halfWidth, top - corner), new(-halfWidth, bottom + corner)
        };

        static Vector2[] GateProfile(float halfWidth, float bottom, float top, float shoulder) => new Vector2[] {
            new(-halfWidth, bottom), new(halfWidth, bottom), new(halfWidth, top - shoulder),
            new(halfWidth * .82f, top - shoulder * .49f), new(halfWidth * .54f, top - .035f),
            new(halfWidth * .24f, top), new(-halfWidth * .24f, top), new(-halfWidth * .54f, top - .035f),
            new(-halfWidth * .82f, top - shoulder * .49f), new(-halfWidth, top - shoulder)
        };

        void AddLabel(TMP_FontAsset font, string objectName, string caption, float y, float height, Color color)
        {
            var label = new GameObject(objectName).AddComponent<TextMeshPro>();
            label.transform.SetParent(m_Art, false);
            label.transform.SetLocalPositionAndRotation(new Vector3(0f, y, .496f), Quaternion.Euler(0f, 180f, 0f));
            label.transform.localScale = Vector3.one * .01f;
            if (font)
                label.font = font;
            label.rectTransform.sizeDelta = new Vector2(63f, height * 125f);
            label.fontSize = height * 1000f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = color;
            label.text = caption;
            label.renderer.shadowCastingMode = ShadowCastingMode.Off;
            label.renderer.receiveShadows = false;
            if (!Application.isPlaying)
                label.ForceMeshUpdate(true, true);
        }

        Material MakeMaterial(Shader shader, string materialName, Color color, float metallic, float smoothness)
        {
            var material = new Material(shader) { name = materialName };
            material.SetColor(BaseColor, color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            m_Assets.Add(material);
            return material;
        }

        Material MakeLamp(Shader shader, string materialName, Color color)
        {
            Material material = MakeMaterial(shader, materialName, color, 0f, .34f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return material;
        }

        void AddMesh(string name, MeshDraft draft, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(m_Art, false);
            Mesh mesh = draft.Build(name);
            m_Assets.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void SetActiveSpin(bool active)
        {
            m_Spinning = active;
        }

        public void ShowWin(bool bonus)
        {
            m_Bonus = bonus;
            m_WinUntil = Time.unscaledTime + (bonus ? 2.6f : 1.25f);
        }

        void Update()
        {
            if (m_VioletLamp)
                UpdateLights();
        }

        void UpdateLights()
        {
            float time = Time.unscaledTime;
            bool celebrating = time < m_WinUntil;
            float phase = .5f + .5f * Mathf.Sin(time * (celebrating ? 12f : m_Spinning ? 7f : 2.4f));
            Color violet = celebrating && !m_Bonus ? Brass : Violet;
            Color fluid = celebrating && m_Bonus ? Violet : Emerald;
            SetLamp(m_VioletLamp, violet, .44f + phase * (celebrating ? 1.9f : m_Spinning ? .85f : .28f));
            SetLamp(m_EmeraldLamp, fluid, .52f + (1f - phase) * (celebrating ? 1.35f : .30f));
        }

        static void SetLamp(Material lamp, Color tint, float brightness)
        {
            lamp.SetColor(BaseColor, tint * Mathf.Clamp(brightness, .65f, 1f));
            lamp.SetColor(EmissionColor, tint * brightness);
        }

        public void ReleaseGeneratedAssets()
        {
            if (m_Art)
                DestroyGenerated(m_Art.gameObject);
            m_Art = null;
            ReleaseMaterialsAndMeshes();
        }

        void OnDestroy() => ReleaseMaterialsAndMeshes();

        void ReleaseMaterialsAndMeshes()
        {
            foreach (Object asset in m_Assets)
                DestroyGenerated(asset);
            m_Assets.Clear();
            m_VioletLamp = null;
            m_EmeraldLamp = null;
            m_Spinning = false;
            m_WinUntil = 0f;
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
            readonly List<int> m_Triangles = new();

            public void Box(float x, float y, float z, float width, float height, float depth)
            {
                float left = x - width / 2f;
                float right = x + width / 2f;
                float bottom = y - height / 2f;
                float top = y + height / 2f;
                Plate(new Vector2[] { new(left, bottom), new(right, bottom), new(right, top), new(left, top) },
                    z - depth / 2f, z + depth / 2f);
            }

            public void Plate(Vector2[] outline, float back, float front)
            {
                int frontStart = m_Vertices.Count;
                foreach (Vector2 point in outline)
                    m_Vertices.Add(new Vector3(point.x, point.y, front));
                int backStart = m_Vertices.Count;
                foreach (Vector2 point in outline)
                    m_Vertices.Add(new Vector3(point.x, point.y, back));

                for (int i = 1; i < outline.Length - 1; i++)
                {
                    Triangle(frontStart, frontStart + i, frontStart + i + 1);
                    Triangle(backStart, backStart + i + 1, backStart + i);
                }

                for (int i = 0; i < outline.Length; i++)
                {
                    int next = (i + 1) % outline.Length;
                    Quad(m_Vertices[frontStart + i], m_Vertices[backStart + i],
                        m_Vertices[backStart + next], m_Vertices[frontStart + next]);
                }
            }

            public void Cylinder(Vector3 start, Vector3 end, float radius, int segments = 10)
            {
                Vector3 direction = (end - start).normalized;
                Vector3 radial = Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > .9f ?
                    Vector3.right : Vector3.up;
                Pipe(new[] { start, end }, radius, radial, segments, capped: true);
            }

            public void Pipe(Vector3[] path, float radius, Vector3 radial, int segments = 10, bool capped = false)
            {
                int first = m_Vertices.Count;
                for (int ring = 0; ring < path.Length; ring++)
                {
                    Vector3 previous = path[Mathf.Max(0, ring - 1)];
                    Vector3 next = path[Mathf.Min(ring + 1, path.Length - 1)];
                    Vector3 tangent = (next - previous).normalized;
                    Vector3 u = Vector3.ProjectOnPlane(radial, tangent).normalized;
                    Vector3 v = Vector3.Cross(tangent, u);
                    for (int i = 0; i < segments; i++)
                    {
                        float angle = 2f * Mathf.PI * i / segments;
                        m_Vertices.Add(path[ring] + radius * (Mathf.Cos(angle) * u + Mathf.Sin(angle) * v));
                    }

                    if (ring == 0)
                        continue;
                    int ringStart = first + (ring - 1) * segments;
                    for (int i = 0; i < segments; i++)
                    {
                        int a = ringStart + i;
                        int b = ringStart + (i + 1) % segments;
                        Triangle(a, b, b + segments);
                        Triangle(a, b + segments, a + segments);
                    }
                }

                if (capped)
                {
                    Cap(first, segments, false);
                    Cap(first + (path.Length - 1) * segments, segments, true);
                }
            }

            void Cap(int ringStart, int segments, bool forward)
            {
                int first = m_Vertices.Count;
                for (int i = 0; i < segments; i++)
                    m_Vertices.Add(m_Vertices[ringStart + i]);

                for (int i = 1; i < segments - 1; i++)
                {
                    if (forward)
                        Triangle(first, first + i, first + i + 1);
                    else
                        Triangle(first, first + i + 1, first + i);
                }
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int first = m_Vertices.Count;
                m_Vertices.Add(a);
                m_Vertices.Add(b);
                m_Vertices.Add(c);
                m_Vertices.Add(d);
                Triangle(first, first + 1, first + 2);
                Triangle(first, first + 2, first + 3);
            }

            void Triangle(int a, int b, int c)
            {
                m_Triangles.Add(a);
                m_Triangles.Add(b);
                m_Triangles.Add(c);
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
