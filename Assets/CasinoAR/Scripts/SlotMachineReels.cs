using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasinoAR
{
    [DisallowMultipleComponent]
    public sealed class SlotMachineReels : MonoBehaviour
    {
        public const float SpinDuration = 2.32f;
        public const float ReelCenterY = 1.305f;

        const int SymbolCount = 5;
        const int IconResolution = 128;
        const float SymbolPitch = 111f;
        static readonly float[] StopTimes = { 1.38f, 1.85f, SpinDuration };
        static readonly Color32 Frame = new(68, 47, 48, 255);
        static readonly Color32 Paper = new(248, 237, 213, 255);
        static readonly Color32 Brass = new(231, 177, 79, 255);

        readonly Image[][] m_Strips = new Image[3][];
        readonly SlotSymbol[] m_Visible = { SlotSymbol.Cherry, SlotSymbol.Lemon, SlotSymbol.Seven };
        IReadOnlyList<SlotSymbol> m_VisibleView;
        GameObject m_Artwork;
        Texture2D m_Atlas;
        Sprite[] m_Icons;
        int m_AnimationVersion;

        public bool IsSpinning { get; private set; }
        public IReadOnlyList<SlotSymbol> VisibleSymbols => m_VisibleView ??= Array.AsReadOnly(m_Visible);

        public void Initialize(TMP_FontAsset _)
        {
            if (m_Artwork)
                return;

            CreateIcons();
            var panel = Rect("SlotReels", transform, new Vector2(540f, 272f), Vector2.zero);
            panel.localPosition = new Vector3(0f, ReelCenterY, .313f);
            panel.localRotation = Quaternion.Euler(0f, 180f, 0f);
            panel.localScale = Vector3.one * .001f;
            panel.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            m_Artwork = panel.gameObject;

            for (int reel = 0; reel < m_Strips.Length; reel++)
            {
                var frame = Rect($"Reel {reel + 1}", panel, new Vector2(154f, 268f), new Vector2((reel - 1) * 175f, 0f));
                Graphic(frame, Frame);
                var window = Rect("Reel window", frame, new Vector2(149f, 258f), Vector2.zero);
                Graphic(window, Paper);
                var mask = window.gameObject.AddComponent<RectMask2D>();
                mask.softness = new Vector2Int(0, 8);

                var strip = new Image[4];
                for (int row = 0; row < strip.Length; row++)
                {
                    var rect = Rect($"Symbol {row + 1}", window, new Vector2(123f, 112f), Vector2.zero);
                    strip[row] = Graphic(rect, Color.white);
                    strip[row].preserveAspect = true;
                }
                m_Strips[reel] = strip;
                SetReelPosition(reel, (int)m_Visible[reel]);
            }

            for (int side = -1; side <= 1; side += 2)
                Graphic(Rect("Payline marker", panel, new Vector2(14f, 5f), new Vector2(side * 258f, 0f)), Brass);
        }

        public IEnumerator Animate(IReadOnlyList<SlotSymbol> result, Action<int> reelStopped)
        {
            ValidateResult(result);
            if (!m_Artwork)
                yield break;

            int version = ++m_AnimationVersion;
            IsSpinning = true;
            var start = new int[m_Strips.Length];
            var travel = new int[m_Strips.Length];
            for (int i = 0; i < m_Strips.Length; i++)
            {
                start[i] = (int)m_Visible[i];
                travel[i] = (3 + i) * SymbolCount + (SymbolCount + (int)result[i] - start[i]) % SymbolCount;
            }

            float elapsed = 0f;
            int stopped = 0;
            try
            {
                while (stopped < m_Strips.Length && version == m_AnimationVersion)
                {
                    for (int i = stopped; i < m_Strips.Length; i++)
                    {
                        if (elapsed >= StopTimes[i])
                        {
                            SetReelPosition(i, (int)result[i]);
                            stopped++;
                            reelStopped?.Invoke(i);
                            if (version != m_AnimationVersion)
                                yield break;
                        }
                        else
                            SetReelPosition(i, start[i] + travel[i] * SpinEase(elapsed / StopTimes[i]));
                    }

                    if (stopped == m_Strips.Length)
                        yield break;

                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
            }
            finally
            {
                if (version == m_AnimationVersion)
                    IsSpinning = false;
            }
        }

        public void ShowResult(IReadOnlyList<SlotSymbol> result)
        {
            ValidateResult(result);
            ++m_AnimationVersion;
            IsSpinning = false;
            for (int i = 0; i < m_Strips.Length; i++)
            {
                if (m_Artwork)
                    SetReelPosition(i, (int)result[i]);
                else
                    m_Visible[i] = result[i];
            }
        }

        static float SpinEase(float time)
        {
            const float accelerate = .115f;
            const float brake = .36f;
            const float coastEnd = 1f - brake;
            const float distance = 1f - (accelerate + brake) * .5f;
            if (time < accelerate)
                return time * time / (2f * accelerate * distance);
            if (time < coastEnd)
                return (time - accelerate * .5f) / distance;

            float t = (time - coastEnd) / brake;
            return (coastEnd - accelerate * .5f + brake * (t - t * t * .5f)) / distance;
        }

        void SetReelPosition(int reel, float position)
        {
            int tick = Mathf.FloorToInt(position);
            float offset = (position - tick) * SymbolPitch;
            m_Visible[reel] = (SlotSymbol)(Mathf.RoundToInt(position) % SymbolCount);
            for (int row = 0; row < m_Strips[reel].Length; row++)
            {
                int distanceFromCenter = row - 1;
                int symbol = (SymbolCount + tick + distanceFromCenter) % SymbolCount;
                var image = m_Strips[reel][row];
                if (image.sprite != m_Icons[symbol])
                    image.sprite = m_Icons[symbol];

                float y = distanceFromCenter * SymbolPitch - offset;
                float curve = Mathf.Clamp01(Mathf.Abs(y) / 132f);
                var rect = image.rectTransform;
                rect.anchoredPosition = new Vector2(0f, y);
                rect.localScale = new Vector3(1f, 1f - .35f * curve * curve, 1f);
                image.color = Color.Lerp(Color.white, new Color(.76f, .68f, .62f, .74f), curve * curve);
            }
        }

        static void ValidateResult(IReadOnlyList<SlotSymbol> result)
        {
            if (result == null || result.Count != 3)
                throw new ArgumentException("A spin must contain three symbols.", nameof(result));
            foreach (var symbol in result)
                if ((uint)symbol >= SymbolCount)
                    throw new ArgumentOutOfRangeException(nameof(result));
        }

        static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        static Image Graphic(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        void CreateIcons()
        {
            int atlasWidth = SymbolCount * IconResolution;
            var pixels = new Color32[atlasWidth * IconResolution];
            for (int symbol = 0; symbol < SymbolCount; symbol++)
                DrawIcon((SlotSymbol)symbol, new IconPainter(pixels, atlasWidth, symbol * IconResolution));

            m_Atlas = new Texture2D(atlasWidth, IconResolution, TextureFormat.RGBA32, false)
            {
                name = "Fruit Club reel artwork",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            m_Atlas.SetPixels32(pixels);
            m_Atlas.Apply(false, true);

            m_Icons = new Sprite[SymbolCount];
            for (int i = 0; i < m_Icons.Length; i++)
                m_Icons[i] = Sprite.Create(m_Atlas, new Rect(i * IconResolution, 0f, IconResolution, IconResolution),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static void DrawIcon(SlotSymbol symbol, IconPainter p)
        {
            const uint stem = 0x315140;
            const uint leafDark = 0x22644F;
            const uint leafLight = 0x8BDA77;

            switch (symbol)
            {
                case SlotSymbol.Cherry:
                    p.Line(40, 55, 46, 83, 3, stem);
                    p.Line(46, 83, 69, 106, 3, stem);
                    p.Line(91, 50, 81, 80, 3, stem);
                    p.Line(81, 80, 69, 106, 3, stem);
                    p.Ellipse(81, 102, 22, 7, -18, leafDark, leafLight);
                    p.Ellipse(39, 46, 25, 25, 0, 0x711C3E, 0xAA2644);
                    p.Ellipse(38, 48, 22, 22, 0, 0x9E1B44, 0xFA626A);
                    p.Ellipse(89, 38, 24, 24, 0, 0x711C3E, 0xAA2644);
                    p.Ellipse(88, 40, 21, 21, 0, 0xA72048, 0xFB676C);
                    p.Ellipse(31, 59, 9, 4, 40, 0xFF9D9D, 0xFFB9A5);
                    p.Ellipse(81, 51, 8, 3, 40, 0xFF9D9D, 0xFFB9A5);
                    break;
                case SlotSymbol.Lemon:
                    p.Ellipse(87, 91, 21, 8, -10, leafDark, leafLight);
                    p.Ellipse(30, 28, 10, 7, 35, 0xBD722D, 0xFFCF3F);
                    p.Ellipse(95, 81, 9, 7, 35, 0xBD722D, 0xFFCF3F);
                    p.Ellipse(63, 55, 46, 30, 36, 0xC57B28, 0xEBA544);
                    p.Ellipse(62, 57, 43, 27, 36, 0xE4A129, 0xFFE667);
                    p.Ellipse(52, 69, 22, 10, 36, 0xFFDA61, 0xFFF19B);
                    p.Ellipse(45, 71, 13, 4, 36, 0xFFE98D, 0xFFF4B3);
                    p.Ellipse(72, 37, 2, 2, 0, 0xD28A2A, 0xDD9C2C);
                    p.Ellipse(82, 45, 2, 2, 0, 0xD28A2A, 0xDD9C2C);
                    p.Ellipse(75, 49, 2, 2, 0, 0xD28A2A, 0xDD9C2C);
                    break;
                case SlotSymbol.Plum:
                    p.Line(65, 78, 67, 105, 3, stem);
                    p.Ellipse(49, 93, 20, 7, -27, leafDark, leafLight);
                    p.Ellipse(68, 50, 35, 39, -22, 0x3F214F, 0x652D70);
                    p.Ellipse(67, 52, 32, 36, -22, 0x542562, 0xCA65BE);
                    p.Ellipse(80, 52, 17, 29, -22, 0x60216D, 0x953783);
                    p.Ellipse(51, 65, 13, 8, 40, 0xC763B3, 0xEA91D8);
                    p.Ellipse(49, 66, 7, 3, 40, 0xEE87D7, 0xFBBDE7);
                    break;
                case SlotSymbol.Bell:
                    p.Ellipse(64, 95, 10, 11, 0, 0xA3562A, 0xF2C264);
                    p.Ellipse(64, 24, 12, 12, 0, 0xA65426, 0xFFC95E);
                    p.Polygon(0x8C4D2D, 0xD39B50, 24, 34, 36, 49, 40, 71, 48, 88, 64, 94, 80, 88, 88, 71, 92, 49, 104, 34, 100, 28, 28, 28);
                    p.Polygon(0xC77A30, 0xFFD679, 29, 35, 40, 49, 44, 71, 51, 85, 64, 90, 77, 85, 84, 71, 88, 49, 99, 35, 96, 32, 32, 32);
                    p.Ellipse(57, 70, 7, 17, -18, 0xF5AE4D, 0xFFECA6);
                    p.Line(31, 34, 97, 34, 3, 0xFBD48B);
                    break;
                case SlotSymbol.Seven:
                    p.Polygon(0x7C392D, 0xDB8E32, 25, 97, 101, 97, 101, 80, 87, 63, 75, 42, 70, 17, 43, 17, 47, 39, 57, 61, 68, 76, 26, 76);
                    p.Polygon(0xB6374D, 0xFF7266, 29, 93, 96, 93, 96, 82, 83, 66, 71, 44, 66, 21, 49, 21, 52, 38, 62, 61, 76, 80, 30, 80);
                    p.Line(34, 89, 91, 89, 1.4f, 0xFFABA0);
                    break;
            }
        }

        public void ReleaseGeneratedAssets()
        {
            ++m_AnimationVersion;
            IsSpinning = false;
            DisposeArt(m_Artwork);
            m_Artwork = null;
            if (m_Icons != null)
            {
                foreach (var icon in m_Icons)
                    DisposeArt(icon);
                m_Icons = null;
            }
            DisposeArt(m_Atlas);
            m_Atlas = null;
        }

        static void DisposeArt(Object asset)
        {
            if (!asset)
                return;
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }

        void OnDestroy() => ReleaseGeneratedAssets();

        sealed class IconPainter
        {
            readonly Color32[] m_Pixels;
            readonly int m_AtlasWidth;
            readonly int m_Origin;

            internal IconPainter(Color32[] pixels, int atlasWidth, int origin)
            {
                m_Pixels = pixels;
                m_AtlasWidth = atlasWidth;
                m_Origin = origin;
            }

            internal void Ellipse(float cx, float cy, float rx, float ry, float rotation, uint low, uint high)
            {
                float angle = rotation * Mathf.Deg2Rad;
                float cosine = Mathf.Cos(angle);
                float sine = Mathf.Sin(angle);
                float radius = Mathf.Max(rx, ry) + 1f;
                float minimumRadius = Mathf.Min(rx, ry);
                Paint(cx - radius, cy - radius, cx + radius, cy + radius, low, high, (x, y) =>
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float nx = (cosine * dx + sine * dy) / rx;
                    float ny = (-sine * dx + cosine * dy) / ry;
                    return (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * minimumRadius;
                });
            }

            internal void Line(float ax, float ay, float bx, float by, float width, uint color)
            {
                float radius = width + 1f;
                var a = new Vector2(ax, ay);
                var b = new Vector2(bx, by);
                Paint(Mathf.Min(ax, bx) - radius, Mathf.Min(ay, by) - radius,
                    Mathf.Max(ax, bx) + radius, Mathf.Max(ay, by) + radius, color, color,
                    (x, y) => Mathf.Sqrt(SegmentDistanceSquared(new Vector2(x, y), a, b)) - width);
            }

            internal void Polygon(uint low, uint high, params float[] points)
            {
                var vertices = new Vector2[points.Length / 2];
                var min = new Vector2(IconResolution, IconResolution);
                var max = Vector2.zero;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var point = new Vector2(points[2 * i], points[2 * i + 1]);
                    vertices[i] = point;
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }

                Paint(min.x - 1, min.y - 1, max.x + 1, max.y + 1, low, high, (x, y) =>
                {
                    var point = new Vector2(x, y);
                    var last = vertices[^1];
                    bool inside = false;
                    float distance = float.MaxValue;
                    foreach (var next in vertices)
                    {
                        if ((last.y > y) != (next.y > y) &&
                            x < (next.x - last.x) * (y - last.y) / (next.y - last.y) + last.x)
                            inside = !inside;
                        distance = Mathf.Min(distance, SegmentDistanceSquared(point, last, next));
                        last = next;
                    }
                    return Mathf.Sqrt(distance) * (inside ? -1f : 1f);
                });
            }

            void Paint(float left, float bottom, float right, float top, uint low, uint high, Func<float, float, float> distance)
            {
                int xMin = Mathf.Clamp(Mathf.FloorToInt(left), 0, IconResolution - 1);
                int yMin = Mathf.Clamp(Mathf.FloorToInt(bottom), 0, IconResolution - 1);
                int xMax = Mathf.Clamp(Mathf.CeilToInt(right), 0, IconResolution - 1);
                int yMax = Mathf.Clamp(Mathf.CeilToInt(top), 0, IconResolution - 1);
                Color32 shadow = ColorFromHex(low);
                Color32 light = ColorFromHex(high);
                for (int y = yMin; y <= yMax; y++)
                {
                    var tint = Color32.Lerp(shadow, light, Mathf.InverseLerp(bottom, top, y));
                    int start = y * m_AtlasWidth + m_Origin;
                    for (int x = xMin; x <= xMax; x++)
                    {
                        float coverage = Mathf.Clamp01(.55f - distance(x + .5f, y + .5f));
                        if (coverage <= 0f)
                            continue;
                        var existing = m_Pixels[start + x];
                        float oldAlpha = existing.a * (1f - coverage) / 255f;
                        float alpha = coverage + oldAlpha;
                        var pixel = Color32.Lerp(tint, existing, oldAlpha / alpha);
                        pixel.a = (byte)Mathf.RoundToInt(alpha * 255f);
                        m_Pixels[start + x] = pixel;
                    }
                }
            }

            static float SegmentDistanceSquared(Vector2 p, Vector2 a, Vector2 b)
            {
                var delta = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, delta) / delta.sqrMagnitude);
                return (p - a - t * delta).sqrMagnitude;
            }

            static Color32 ColorFromHex(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}
