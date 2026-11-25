using System;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>Original engraved seals and faceted gemstones for the cabinet display.</summary>
    static class DrainGateSymbolArt
    {
        static readonly Color Bronze = Rgb(0x774521);
        static readonly Color Gold = Rgb(0xF5C778);
        static readonly Color Ivory = Rgb(0xFFF5D1);

        public static Texture2D BuildAtlas(out Sprite[] sprites)
        {
            const int size = 112;
            int count = Enum.GetValues(typeof(DrainGateSymbol)).Length;
            var texture = new Texture2D(size * count, size, TextureFormat.RGBA32, false)
            {
                name = "Drain Gate Symbol Atlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            sprites = new Sprite[count];

            for (int i = 0; i < count; i++)
            {
                var icon = new SymbolPainter(size);
                Draw((DrainGateSymbol)i, icon);
                texture.SetPixels32(i * size, 0, size, size, icon.Pixels);
            }

            texture.Apply(false, true);
            for (int i = 0; i < count; i++)
            {
                sprites[i] = Sprite.Create(texture, new Rect(i * size, 0, size, size), new Vector2(.5f, .5f),
                    100, 0, SpriteMeshType.FullRect);
                sprites[i].name = ((DrainGateSymbol)i).ToString();
            }

            return texture;
        }

        static void Draw(DrainGateSymbol symbol, SymbolPainter icon)
        {
            // Enum values continue to identify the existing cluster symbols and payouts.
            switch (symbol)
            {
                case DrainGateSymbol.Valve:
                    Jewel(icon, Rgb(0x420D75), Rgb(0xA54CEA), Rgb(0xF6BCFF),
                        new(-35, 17), new(0, 46), new(35, 17), new(30, -16), new(0, -45), new(-30, -16));
                    Glint(icon, -17, 25, 7, Ivory);
                    break;

                case DrainGateSymbol.Gear:
                    CrescentSeal(icon);
                    break;

                case DrainGateSymbol.Gauge:
                    Jewel(icon, Rgb(0x0A4D69), Rgb(0x138FAF), Rgb(0x92FFF7),
                        new(-41, -17), new(-41, 17), new(-26, 34), new(27, 34),
                        new(41, 17), new(41, -17), new(27, -34), new(-26, -34));
                    Glint(icon, -30, 13, 7, Ivory);
                    break;

                case DrainGateSymbol.Barrel:
                    Jewel(icon, Rgb(0x640E2B), Rgb(0xC52C51), Rgb(0xFFAD9E),
                        new(-40, 15), new(-26, 36), new(26, 36), new(40, 15),
                        new(31, -13), new(0, -44), new(-31, -13));
                    Glint(icon, -23, 24, 7, Ivory);
                    break;

                case DrainGateSymbol.Fuse:
                    LaurelSeal(icon);
                    break;

                case DrainGateSymbol.PressureTwo:
                    PressureOrb(icon, Rgb(0x2D104A), Rgb(0x6631A6), Rgb(0xDFA3FF));
                    break;

                case DrainGateSymbol.PressureThree:
                    PressureOrb(icon, Rgb(0x342010), Rgb(0x8B450F), Rgb(0xFFD773));
                    break;

                case DrainGateSymbol.Core:
                    ChargedCore(icon);
                    break;
            }
        }

        static void Jewel(SymbolPainter icon, Color shadow, Color body, Color light, params Vector2[] outline)
        {
            icon.Polygon(Bronze, outline);
            var bevel = new Vector2[outline.Length];
            var table = new Vector2[outline.Length];
            for (int i = 0; i < outline.Length; i++)
            {
                bevel[i] = outline[i] * .93f + Vector2.up * 1.5f;
                table[i] = outline[i] * .57f + new Vector2(-3, 6);
            }

            icon.Polygon(Gold, bevel);
            for (int i = 0; i < bevel.Length; i++)
                bevel[i] *= .92f;

            for (int i = 0; i < outline.Length; i++)
            {
                int next = (i + 1) % outline.Length;
                Vector2 outside = (bevel[i] + bevel[next]).normalized;
                float lighting = Mathf.Clamp01(.45f + Vector2.Dot(outside, new Vector2(-.57f, .82f)) * .55f);
                Color facet = lighting <= .5f
                    ? Color.Lerp(shadow, body, lighting * 2f)
                    : Color.Lerp(body, light, (lighting - .5f) * 2f);
                icon.Polygon(facet, bevel[i], bevel[next], table[next], table[i]);
                icon.Line(bevel[i], table[i], .55f, Color.Lerp(facet, Ivory, .28f));
            }

            icon.Polygon(Color.Lerp(body, light, .46f), table);
            icon.Polygon(Color.Lerp(body, light, .25f), table[0], table[table.Length - 2],
                table[table.Length - 1]);
        }

        static void CrescentSeal(SymbolPainter icon)
        {
            Vector2 center = new(-5, -1);
            Vector2 cutaway = new(15, 9);
            icon.Crescent(center, 39, cutaway, 31, Bronze);
            icon.Crescent(center + Vector2.up, 36, cutaway, 34, Gold);
            icon.Crescent(center + Vector2.up * 1.5f, 33, cutaway + Vector2.right, 36, Rgb(0xB96B29));
            icon.Crescent(center + Vector2.up * 3f, 33, cutaway + Vector2.right, 38, Rgb(0xF7A842));
            icon.Line(new(-38, 9), new(-29, 25), 2, Ivory);
            icon.Line(new(-31, -19), new(-21, -28), 2, Rgb(0xFFDC83));
            Glint(icon, 20, 14, 13, Gold);
            Glint(icon, 32, -9, 6, Rgb(0xFFF1A7));
        }

        static void LaurelSeal(SymbolPainter icon)
        {
            icon.Disc(new(0, -4), 29, Bronze);
            icon.Disc(new(0, -3), 25, Gold);
            icon.Disc(new(0, -3), 22, Rgb(0x105C43));
            icon.Ring(new(0, -3), 18, 16, Rgb(0x4BA36B));

            for (int side = -1; side <= 1; side += 2)
            {
                icon.Line(new(0, -39), new(side * 26, -16), 2, Gold);
                icon.Line(new(side * 26, -16), new(side * 30, 24), 2, Gold);
                for (int i = 0; i < 5; i++)
                {
                    Vector2 center = new(side * (22f + 12f * Mathf.Sin((i + .5f) * .5f)), -29 + i * 14);
                    Vector2 axis = new(side * (.6f - i * .28f), .78f);
                    Vector2 vein = new(-axis.y, axis.x);
                    Vector2 tip = center + axis * 11;
                    Vector2 basePoint = center - axis * 9;
                    icon.Polygon(Gold, tip, center + vein * 7, basePoint, center - vein * 7);
                    icon.Polygon(Rgb(0x56C77B), tip, center + vein * 5, basePoint);
                    icon.Polygon(Rgb(0x1B754A), tip, center - vein * 5, basePoint);
                }
            }

            icon.Polygon(Gold, new(0, 11), new(12, -3), new(0, -17), new(-12, -3));
            icon.Polygon(Rgb(0x90EBA0), new(0, 7), new(8, -3), new(0, -13), new(-8, -3));
            Glint(icon, 0, -3, 7, Ivory);
        }

        static void PressureOrb(SymbolPainter icon, Color shadow, Color enamel, Color charge)
        {
            icon.Ring(Vector2.zero, 42, 37, Bronze);
            icon.Ring(Vector2.zero, 39, 35, Gold);
            icon.Disc(Vector2.zero, 34, enamel);
            icon.Disc(new(0, -2), 28, shadow);
            icon.Ring(new(0, -1), 30, 28, charge);
            for (int quadrant = 0; quadrant < 8; quadrant++)
            {
                float angle = quadrant * Mathf.PI * .25f;
                Vector2 radial = new(Mathf.Cos(angle), Mathf.Sin(angle));
                icon.Disc(radial * 38, 3, Ivory);
            }

            icon.Polygon(Gold, new(-14, 30), new(-11, 41), new(0, 48), new(11, 41), new(14, 30));
            icon.Polygon(shadow, new(-10, 33), new(-7, 40), new(0, 44), new(7, 40), new(10, 33));
            icon.Polygon(Bronze, new(-13, -33), new(-8, -41), new(0, -47), new(8, -41), new(13, -33));
            icon.Line(new(-8, -39), new(8, -39), 2, Gold);
            icon.Line(new(-46, 19), new(-36, 12), 2.5f, charge);
            icon.Line(new(-36, 12), new(-43, 3), 2.5f, charge);
            icon.Line(new(46, -17), new(36, -10), 2.5f, charge);
            icon.Line(new(36, -10), new(43, 0), 2.5f, charge);
            Glint(icon, -37, 26, 7, Ivory);
            Glint(icon, 37, -24, 5, charge);
        }

        static void ChargedCore(SymbolPainter icon)
        {
            icon.Polygon(Bronze, new(-47, 0), new(-27, 29), new(0, 39), new(27, 29),
                new(47, 0), new(27, -29), new(0, -39), new(-27, -29));
            icon.Polygon(Gold, new(-44, 1), new(-25, 26), new(0, 35), new(25, 26),
                new(44, 1), new(25, -26), new(0, -35), new(-25, -26));
            icon.Polygon(Rgb(0x211F53), new(-38, 0), new(-22, 21), new(0, 29), new(22, 21),
                new(38, 0), new(22, -21), new(0, -29), new(-22, -21));
            icon.Polygon(Rgb(0xD593FF), new(-31, 0), new(-13, 13), new(0, 17), new(13, 13),
                new(31, 0), new(13, -11), new(0, -15), new(-13, -11));
            icon.Disc(Vector2.zero, 15, Rgb(0x1668A8));
            icon.Disc(Vector2.zero, 11, Rgb(0x52D8E9));
            icon.Polygon(Rgb(0x102344), new(0, 10), new(5, 0), new(0, -10), new(-5, 0));
            Glint(icon, -5, 7, 5, Ivory);
            icon.Disc(new(0, 30), 3, Ivory);
            icon.Disc(new(0, -30), 3, Gold);
        }

        static void Glint(SymbolPainter icon, float x, float y, float size, Color color) =>
            icon.Polygon(color, new(x - size, y), new(x, y + size), new(x + size, y), new(x, y - size));

        static Color Rgb(uint value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);

        sealed class SymbolPainter
        {
            readonly int m_Size;

            public Color32[] Pixels { get; }

            public SymbolPainter(int size)
            {
                m_Size = size;
                Pixels = new Color32[size * size];
            }

            public void Disc(Vector2 center, float radius, Color color) =>
                Draw((x, y) => (new Vector2(x, y) - center).magnitude - radius, color);

            public void Ring(Vector2 center, float outer, float inner, Color color) =>
                Draw((x, y) =>
                {
                    float radius = (new Vector2(x, y) - center).magnitude;
                    return Mathf.Max(radius - outer, inner - radius);
                }, color);

            public void Crescent(Vector2 center, float outer, Vector2 cutaway, float inner, Color color) =>
                Draw((x, y) =>
                {
                    Vector2 point = new(x, y);
                    return Mathf.Max((point - center).magnitude - outer, inner - (point - cutaway).magnitude);
                }, color);

            public void Line(Vector2 start, Vector2 end, float thickness, Color color)
            {
                Vector2 ray = end - start;
                float lengthSquared = ray.sqrMagnitude;
                Draw((x, y) =>
                {
                    Vector2 offset = new Vector2(x, y) - start;
                    return (offset - ray * Mathf.Clamp01(Vector2.Dot(offset, ray) / lengthSquared)).magnitude - thickness;
                }, color);
            }

            public void Polygon(Color color, params Vector2[] points)
            {
                // Each edge of a convex polygon bounds the filled portion.
                float orientation = 0;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[(i + 1) % points.Length];
                    orientation += a.x * b.y - b.x * a.y;
                }

                var edges = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 edge = (points[(i + 1) % points.Length] - a).normalized;
                    Vector2 outside = new Vector2(edge.y, -edge.x) * Mathf.Sign(orientation);
                    edges[i] = new Vector3(outside.x, outside.y, -Vector2.Dot(outside, a));
                }

                Draw((x, y) =>
                {
                    float distance = float.NegativeInfinity;
                    foreach (Vector3 edge in edges)
                        distance = Mathf.Max(distance, edge.x * x + edge.y * y + edge.z);
                    return distance;
                }, color);
            }

            void Draw(Func<float, float, float> distance, Color fill)
            {
                float half = (m_Size - 1) * .5f;
                for (int y = 0; y < m_Size; y++)
                {
                    float light = .76f + .26f * y / (m_Size - 1);
                    Color shade = new(fill.r * light, fill.g * light, fill.b * light, 1);
                    for (int x = 0; x < m_Size; x++)
                    {
                        float alpha = Mathf.Clamp01(.5f - distance(x - half, y - half));
                        if (alpha <= 0f)
                            continue;

                        int index = y * m_Size + x;
                        Color back = Pixels[index];
                        float combined = alpha + back.a * (1f - alpha);
                        Color blend = Color.Lerp(back, shade, alpha / combined);
                        blend.a = combined;
                        Pixels[index] = blend;
                    }
                }
            }
        }
    }
}
