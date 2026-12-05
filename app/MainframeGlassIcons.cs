using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CapriDesktop
{
    internal enum GlassHue { Cyan, Gold, Blue, Pink, Rose }

    internal static class GlassIcons
    {
        private sealed class GlassPart
        {
            public readonly string Data;
            public readonly bool EvenOdd;
            public readonly float Opacity;
            public readonly int Ink;
            public readonly Lazy<GlassPath> Path;
            public readonly Lazy<RectangleF> Box;

            public GlassPart(string data, bool evenOdd = false, float opacity = 1, int ink = -1,
                string outline = null, float scale = 1, float offset = 0)
            {
                Data = data;
                EvenOdd = evenOdd;
                Opacity = opacity;
                Ink = ink;
                Path = new Lazy<GlassPath>(delegate
                {
                    GlassPath path = GlassPath.Svg(Data, EvenOdd);
                    if (outline != null) path = GlassPath.Svg(outline, EvenOdd);
                    return scale == 1 ? path : path.Placed(scale, offset, offset);
                });
                Box = new Lazy<RectangleF>(delegate { return PathBox(Path.Value); });
            }
        }

        private sealed class GlassIcon
        {
            public readonly string Name;
            public readonly RectangleF View;
            public readonly GlassHue Hue;
            public readonly float Split;
            public readonly GlassPart[] Parts;
            public readonly string Cut;
            public readonly int Clipped;
            public readonly bool Wave;
            public readonly Lazy<GlassPath> Clip;
            public readonly Lazy<GlassImage> Png;

            public GlassIcon(string name, float w, float h, GlassHue hue, float split, GlassPart[] parts,
                string cut = null, int clipped = 0, bool wave = false)
            {
                Name = name;
                View = new RectangleF(0, 0, w, h);
                Hue = hue;
                Split = split;
                Parts = parts;
                Cut = cut;
                Clipped = clipped;
                Wave = wave;
                if (cut != null)
                    Clip = new Lazy<GlassPath>(delegate
                    {
                        GlassPath path = GlassPath.Rect(View).Add(GlassPath.Svg(Cut, false));
                        path.EvenOdd = true;
                        return path;
                    });
                Png = new Lazy<GlassImage>(delegate { return Load(Name); });
            }
        }

        private static GlassIcon Symbol(string name, GlassHue hue, float split, params GlassPart[] parts)
        {
            return new GlassIcon(name, 24, 24, hue, split, parts);
        }

        private static GlassIcon Glyph(string name, float w, float h, params GlassPart[] parts)
        {
            return new GlassIcon(name, w, h, GlassHue.Rose, .7f, parts);
        }

        private static readonly GlassIcon[] icons =
        {
            Symbol("apps", GlassHue.Rose, .7f,
                new GlassPart("M3 3h8v8H3zM13 3h8v8h-8zM3 13h8v8H3zM17 12.6l4.4 4.4-4.4 4.4-4.4-4.4z")),
            Symbol("mods", GlassHue.Rose, .7f,
                new GlassPart("M4 6h4V5a2 2 0 1 1 4 0v1h4v4h1a2 2 0 1 1 0 4h-1v6h-4v-1a2 2 0 1 0-4 0v1H4v-6h1a2 2 0 1 0 0-4H4z")),
            Symbol("sliders", GlassHue.Rose, .7f,
                new GlassPart("M3 5h18v2H3zM3 11h18v2H3zM3 17h18v2H3zM7 3.5h3v5H7zM14 9.5h3v5h-3zM9 15.5h3v5H9z")),
            Symbol("computer", GlassHue.Cyan, .8f,
                new GlassPart("M2.5 3.5h19v13h-19zM4.5 5.5v9h15v-9zM8.5 8h2.5v2.5H8.5zM13 8h2.5v2.5H13zM9 12.2h6v1H9z", true),
                new GlassPart("M10 17.5h4v2h3v2H7v-2h3z")),
            Symbol("scan", GlassHue.Cyan, .8f,
                new GlassPart("M2.5 2.5H9v2.2H4.7V9H2.5zM15 2.5h6.5V9h-2.2V4.7H15zM2.5 15h2.2v4.3H9v2.2H2.5zM19.3 15h2.2v6.5H15v-2.2h4.3z"),
                new GlassPart("M12 6.8 17.2 12 12 17.2 6.8 12zM12 9.9 9.9 12l2.1 2.1 2.1-2.1z", true)),
            Symbol("weather", GlassHue.Cyan, .8f,
                new GlassPart("M8.5 3.8a4.2 4.2 0 1 1 0 8.4 4.2 4.2 0 0 1 0-8.4z", opacity: .6f),
                new GlassPart("M7 20.5h11.2a4.1 4.1 0 0 0 .8-8.12 5.7 5.7 0 0 0-10.9-1.3A4.75 4.75 0 0 0 7 20.5z")),
            Symbol("hourglass", GlassHue.Cyan, .8f,
                new GlassPart("M5.5 2.5h13v2.2h-1.3c0 3.3-2 5.4-3.9 6.8v1c1.9 1.4 3.9 3.5 3.9 6.8h1.3v2.2h-13v-2.2h1.3c0-3.3 2-5.4 3.9-6.8v-1C8.8 10.1 6.8 8 6.8 4.7H5.5zM9.1 4.7c.2 2.2 1.5 3.6 2.9 4.6 1.4-1 2.7-2.4 2.9-4.6z", true)),
            Symbol("games", GlassHue.Gold, .8f,
                new GlassPart("M7 7h10c2.8 0 4.6 2.2 5 5.2l.8 5.1c.3 1.8-1.7 3-3.1 1.8L16.8 17H7.2l-2.9 2.1c-1.4 1.2-3.4 0-3.1-1.8l.8-5.1C2.4 9.2 4.2 7 7 7zM7.5 9.5V11H6v1.6h1.5v1.5h1.6v-1.5h1.5V11H9.1V9.5zM16.3 9.6a1.1 1.1 0 1 0 0 2.2 1.1 1.1 0 0 0 0-2.2zM18.4 11.9a1.1 1.1 0 1 0 0 2.2 1.1 1.1 0 0 0 0-2.2z", true)),
            Symbol("music", GlassHue.Gold, .8f,
                new GlassPart("M8 6.2 19 4v11.2a2.8 2.8 0 1 1-2-2.68V7.3l-7 1.4v9.6a2.8 2.8 0 1 1-2-2.68z")),
            Symbol("clips", GlassHue.Gold, .8f,
                new GlassPart("M2.5 4.5h19v15h-19zM4 6h1.6v1.6H4zM7.6 6h1.6v1.6H7.6zM11.2 6h1.6v1.6h-1.6zM14.8 6h1.6v1.6h-1.6zM18.4 6h1.6v1.6h-1.6zM4 16.4h1.6V18H4zM7.6 16.4h1.6V18H7.6zM11.2 16.4h1.6V18h-1.6zM14.8 16.4h1.6V18h-1.6zM18.4 16.4h1.6V18h-1.6zM10 9.4v5.2l4.6-2.6z", true)),
            Symbol("code", GlassHue.Blue, .8f,
                new GlassPart("M8.4 6.4 2.8 12l5.6 5.6 1.6-1.6L6 12l4-4zM15.6 6.4l5.6 5.6-5.6 5.6-1.6-1.6 4-4-4-4zM13.3 4h2.1l-4.7 16H8.6z")),
            Symbol("files", GlassHue.Blue, .8f,
                new GlassPart("M5 2h9.5L20 7.5V21a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V3a1 1 0 0 1 1-1zM7.5 11v1.6h9V11zM7.5 14.5v1.6h9v-1.6zM7.5 18v1.6H13V18z", true),
                new GlassPart("M14.5 2v5.5H20z", opacity: .55f)),
            Symbol("maker", GlassHue.Blue, .8f,
                new GlassPart("M9.5 3.5a3.2 3.2 0 1 1 0 6.4 3.2 3.2 0 0 1 0-6.4zM3 20.5c0-3.9 2.9-6.6 6.5-6.6 2.4 0 4.4 1.2 5.5 3.1v3.5z"),
                new GlassPart("M17.4 4.5h2.2v2.4H22v2.2h-2.4v2.4h-2.2V9.1H15V6.9h2.4z")),
            Symbol("brain", GlassHue.Pink, .8f,
                new GlassPart("M11 4.2A3.2 3.2 0 0 0 6 5.6a3 3 0 0 0-2.6 4.2A3.3 3.3 0 0 0 3.6 15a3.1 3.1 0 0 0 3.2 4.1A3.2 3.2 0 0 0 11 20zM13 4.2A3.2 3.2 0 0 1 18 5.6a3 3 0 0 1 2.6 4.2A3.3 3.3 0 0 1 20.4 15a3.1 3.1 0 0 1-3.2 4.1A3.2 3.2 0 0 1 13 20zM7.4 9.1a1 1 0 1 0 0 2 1 1 0 0 0 0-2zM8.2 14.2a1 1 0 1 0 0 2 1 1 0 0 0 0-2zM16.6 9.1a1 1 0 1 0 0 2 1 1 0 0 0 0-2zM15.8 14.2a1 1 0 1 0 0 2 1 1 0 0 0 0-2z", true)),
            Symbol("gifs", GlassHue.Pink, .8f,
                new GlassPart("M4 3.5h16A1.5 1.5 0 0 1 21.5 5v10a1.5 1.5 0 0 1-1.5 1.5h-9.5l-5 4v-4H4A1.5 1.5 0 0 1 2.5 15V5A1.5 1.5 0 0 1 4 3.5zM8 7.6h2.2v2.6H8zM13.8 7.6H16v2.6h-2.2zM8.2 12h7.6a3.8 3.8 0 0 1-7.6 0z", true)),
            Symbol("holo", GlassHue.Rose, .7f,
                new GlassPart("M2.5 3h19v14h-19zM4.5 5v10h15V5z", true),
                new GlassPart("M12 6.6a2.6 2.6 0 1 1 0 5.2 2.6 2.6 0 0 1 0-5.2zM7.4 15c.5-2 2.3-3 4.6-3s4.1 1 4.6 3zM9 19h6v2H9z")),
            Symbol("full", GlassHue.Rose, .7f,
                new GlassPart("M2.5 2.5h7V5H5v4.5H2.5zM14.5 2.5h7v7H19V5h-4.5zM2.5 14.5H5V19h4.5v2.5h-7zM19 14.5h2.5v7h-7V19H19z"),
                new GlassPart("M12 7.2a2 2 0 1 1 0 4 2 2 0 0 1 0-4zM8.6 16.8c.3-2.2 1.7-3.6 3.4-3.6s3.1 1.4 3.4 3.6z")),
            Symbol("camera", GlassHue.Rose, .7f,
                new GlassPart("M2 6.5h13.5v11H2zM8.75 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM8.75 10.8a1.2 1.2 0 1 0 0 2.4 1.2 1.2 0 0 0 0-2.4z", true),
                new GlassPart("M16.5 10.4 22 7v10l-5.5-3.4z")),
            Symbol("room", GlassHue.Rose, .7f,
                new GlassPart("M12 2.5a7 7 0 1 1 0 14 7 7 0 0 1 0-14zM12 6.2a3.3 3.3 0 1 0 0 6.6 3.3 3.3 0 0 0 0-6.6zM12 8.3a1.2 1.2 0 1 0 0 2.4 1.2 1.2 0 0 0 0-2.4z", true),
                new GlassPart("M10.8 16h2.4v3h-2.4zM6.5 19.5h11V22h-11z")),
            Symbol("phone", GlassHue.Rose, .7f,
                new GlassPart("M7.5 1.5h9a2 2 0 0 1 2 2v17a2 2 0 0 1-2 2h-9a2 2 0 0 1-2-2v-17a2 2 0 0 1 2-2zM7.5 4.5v14h9v-14zM12 19.4a.9.9 0 1 0 0 1.8.9.9 0 0 0 0-1.8z", true)),
            Symbol("call", GlassHue.Blue, .7f,
                new GlassPart("M6.6 2.5l3 .4 1.3 4.3-2 1.6a12 12 0 0 0 6.3 6.3l1.6-2 4.3 1.3.4 3c.1.9-.6 1.8-1.5 1.9C10.9 19.9 4.1 13.1 4.7 4c.1-.9 1-1.6 1.9-1.5z")),
            Symbol("skin", GlassHue.Pink, .7f,
                new GlassPart("M12 2.5c5.2 0 9.5 3.7 9.5 8.3 0 2.9-2.4 4.4-4.6 4.4h-1.8c-1 0-1.6.9-1.2 1.8.4.8.6 1.4.6 2 0 1.6-1.2 2.5-2.5 2.5-5.2 0-9.5-4.3-9.5-9.5S6.8 2.5 12 2.5zM7.5 9.2a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3zM11 5.7a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3zM15.6 6.5a1.5 1.5 0 1 0 0 3 1.5 1.5 0 0 0 0-3z", true)),
            Symbol("spark", GlassHue.Gold, .7f,
                new GlassPart("M12 2l2.3 7.7L22 12l-7.7 2.3L12 22l-2.3-7.7L2 12l7.7-2.3z")),
            Symbol("face", GlassHue.Rose, .7f,
                new GlassPart("M4 2.5l4.2 4.3h7.6L20 2.5V13a8 8 0 0 1-16 0zM9 11.2a1.4 1.4 0 1 0 0 2.8 1.4 1.4 0 0 0 0-2.8zM15 11.2a1.4 1.4 0 1 0 0 2.8 1.4 1.4 0 0 0 0-2.8z", true)),
            Symbol("you", GlassHue.Pink, .7f,
                new GlassPart("M12 3.2a4.1 4.1 0 1 1 0 8.2 4.1 4.1 0 0 1 0-8.2zM3.8 20.8c0-4.3 3.7-7.2 8.2-7.2s8.2 2.9 8.2 7.2z")),
            Symbol("wave", GlassHue.Cyan, .7f,
                new GlassPart("M3 9.5h2.2v5H3zM7.4 7h2.2v10H7.4zM11.8 4.5h2.2v15h-2.2zM16.2 7.5h2.2v9h-2.2zM20.6 10h1.4v4h-1.4z")),
            Symbol("moves", GlassHue.Gold, .7f,
                new GlassPart("M12 1.8l3.6 3.6h-2.4v4.4h-2.4V5.4H8.4zM12 22.2l-3.6-3.6h2.4v-4.4h2.4v4.4h2.4zM1.8 12l3.6-3.6v2.4h4.4v2.4H5.4v2.4zM22.2 12l-3.6 3.6v-2.4h-4.4v-2.4h4.4V8.4z")),
            Symbol("keys", GlassHue.Blue, .7f,
                new GlassPart("M1.8 5.5h20.4v13H1.8zM4 7.8v2.2h2.2V7.8zM7.6 7.8v2.2h2.2V7.8zM11.2 7.8v2.2h2.2V7.8zM14.8 7.8v2.2H17V7.8zM18.4 7.8v2.2h1.8V7.8zM4 11.4v2.2h2.2v-2.2zM7.6 11.4v2.2h2.2v-2.2zM11.2 11.4v2.2h2.2v-2.2zM14.8 11.4v2.2H17v-2.2zM18.4 11.4v2.2h1.8v-2.2zM7 15v1.7h10V15z", true)),
            Symbol("shard", GlassHue.Pink, .7f,
                new GlassPart("M12 1.8 6.2 9.4 12 22.2z", opacity: .55f),
                new GlassPart("M12 1.8l5.8 7.6L12 22.2z")),
            Symbol("trash", GlassHue.Rose, .7f,
                new GlassPart("M8.6 2.6h6.8l1 2.2h4.3v2.3H3.3V4.8h4.3zM5.2 8.6h13.6l-1.2 12.8H6.4zM9 11v7.8h1.8V11zM13.2 11v7.8H15V11z", true)),
            Symbol("eye", GlassHue.Cyan, .7f,
                new GlassPart("M12 4.8c5.6 0 9.5 4.7 10.7 7.2-1.2 2.5-5.1 7.2-10.7 7.2S2.5 14.5 1.3 12C2.5 9.5 6.4 4.8 12 4.8zM12 8.1a3.9 3.9 0 1 0 0 7.8 3.9 3.9 0 0 0 0-7.8zM12 10.2a1.8 1.8 0 1 1 0 3.6 1.8 1.8 0 0 1 0-3.6z", true)),
            Symbol("habits", GlassHue.Blue, .7f,
                new GlassPart("M3 4.6h18v16.6H3zM5.2 9.4v9.6h13.6V9.4zM6.8 2.2H9v4.2H6.8zM15 2.2h2.2v4.2H15z", true),
                new GlassPart("M8 14.1l1.5-1.5 1.8 1.8 4.1-4.1 1.5 1.5-5.6 5.6z")),
            Symbol("speaker", GlassHue.Cyan, .7f,
                new GlassPart("M2.5 8.8h4.2l5.3-4.6v15.6l-5.3-4.6H2.5zM15.3 8.1a5.2 5.2 0 0 1 0 7.8l-1.5-1.5a3.1 3.1 0 0 0 0-4.8zM18.2 5.2a9.3 9.3 0 0 1 0 13.6l-1.5-1.5a7.2 7.2 0 0 0 0-10.6z")),
            Symbol("search", GlassHue.Rose, .7f,
                new GlassPart("M10 2.5a7.5 7.5 0 0 1 6 12l5.6 5.6-1.8 1.8-5.6-5.6A7.5 7.5 0 1 1 10 2.5zM10 5a5 5 0 1 0 0 10 5 5 0 0 0 0-10z", true)),
            Symbol("quiet", GlassHue.Rose, .7f,
                new GlassPart("M2.5 8.8h4.2l5.3-4.6v15.6l-5.3-4.6H2.5z"),
                new GlassPart("M15.4 10.1l1.1-1.1 1.9 1.9 1.9-1.9 1.1 1.1-1.9 1.9 1.9 1.9-1.1 1.1-1.9-1.9-1.9 1.9-1.1-1.1 1.9-1.9z")),
            new GlassIcon("hide", 24, 24, GlassHue.Rose, .7f, new[] {
                new GlassPart("M12 4.8c5.6 0 9.5 4.7 10.7 7.2-1.2 2.5-5.1 7.2-10.7 7.2S2.5 14.5 1.3 12C2.5 9.5 6.4 4.8 12 4.8zM12 8.1a3.9 3.9 0 1 0 0 7.8 3.9 3.9 0 0 0 0-7.8zM12 10.2a1.8 1.8 0 1 1 0 3.6 1.8 1.8 0 0 1 0-3.6z", true),
                new GlassPart("M3.4 2 22 20.6 20.6 22 2 3.4z")
            }, "M2.6 .8 23.2 21.4 21.4 23.2 .8 2.6z", 1),
            Symbol("mic", GlassHue.Rose, .7f,
                new GlassPart("M12 2.5a3 3 0 0 1 3 3v7a3 3 0 0 1-6 0v-7a3 3 0 0 1 3-3z"),
                new GlassPart("M5 10.5h2.2a4.8 4.8 0 0 0 9.6 0H19a7 7 0 0 1-5.9 6.9v2.6h3.4v2.2h-9v-2.2h3.4v-2.6A7 7 0 0 1 5 10.5z")),
            Glyph("minimize", 12, 12, new GlassPart("M1 8.5h10v1.6H1z")),
            Glyph("close", 12, 12, new GlassPart("M1.6.4 6 4.8 10.4.4l1.2 1.2L7.2 6l4.4 4.4-1.2 1.2L6 7.2l-4.4 4.4-1.2-1.2L4.8 6 .4 1.6z")),
            Glyph("play", 8, 9, new GlassPart("M0 0v9l8-4.5z")),
            Glyph("chevron-down", 9, 6, new GlassPart("M0 0h9L4.5 6z")),
            Glyph("chevron-down-small", 8, 6, new GlassPart("M0 0h8L4 6z")),
            Glyph("chevron-group", 8, 10, new GlassPart("M0 0v10l8-5z")),
            Glyph("chevron-left", 6, 9, new GlassPart("M6 0v9L0 4.5z")),
            Glyph("chevron-right", 6, 9, new GlassPart("M0 0v9l6-4.5z")),
            Glyph("arrow-left", 8, 12, new GlassPart("M8 0v12L0 6z")),
            Glyph("arrow-right", 8, 12, new GlassPart("M0 0v12l8-6z")),
            Glyph("tick", 12, 12, new GlassPart("M1 6.4 2.4 5l2.4 2.4L9.6 2.6 11 4 4.8 10.2z")),
            Glyph("grip", 14, 14, new GlassPart("M2 3h10v1.4H2zM2 6.3h10v1.4H2zM2 9.6h10V11H2z")),
            Glyph("quick-bar", 8, 30, new GlassPart("M.5 .5h4.5l2.5 2.5v26.5h-7z", true, outline: "M0 0 5.20710678119 0 8 2.79289321881 8 30 0 30zM1 1 4.79289321881 1 7 3.20710678119 7 29 1 29z")),
            Glyph("type", 19, 19,
                new GlassPart("M0.151761376681 14.0752678503 2.68143588638 11.5455933406 7.45440665938 16.3185641136 4.92473214969 18.8482386233zM3.73148945644 10.4955397706 11.0818644469 3.14516478012 15.8548352199 7.91813555313 8.50446022945 15.2685105436zM12.1319180169 2.09511121006 12.1796477247 2.04738150233 16.9526184977 6.82035227534 16.9048887899 6.86808198307z"),
                new GlassPart("M12.1796477247 2.04738150233 18.7663473914 0.233652608583 16.9526184977 6.82035227534z")),
            new GlassIcon("talk-full", 23, 23, GlassHue.Cyan, .7f, new[] {
                new GlassPart("M2.425 7.75L2.425 15.25A1.725 1.725 0 0 1 -1.025 15.25L-1.025 7.75A1.725 1.725 0 0 1 2.425 7.75zM7.825 4L7.825 19A1.725 1.725 0 0 1 4.375 19L4.375 4A1.725 1.725 0 0 1 7.825 4zM13.225 1L13.225 22A1.725 1.725 0 0 1 9.775 22L9.775 1A1.725 1.725 0 0 1 13.225 1zM18.625 4.75L18.625 18.25A1.725 1.725 0 0 1 15.175 18.25L15.175 4.75A1.725 1.725 0 0 1 18.625 4.75zM24.025 8.5L24.025 14.5A1.725 1.725 0 0 1 20.575 14.5L20.575 8.5A1.725 1.725 0 0 1 24.025 8.5z")
            }, wave: true),
            new GlassIcon("talk-low", 23, 23, GlassHue.Cyan, .7f, new[] {
                new GlassPart("M2.425 8.24L2.425 14.76A1.725 1.725 0 0 1 -1.025 14.76L-1.025 8.24A1.725 1.725 0 0 1 2.425 8.24zM7.825 4.97L7.825 18.03A1.725 1.725 0 0 1 4.375 18.03L4.375 4.97A1.725 1.725 0 0 1 7.825 4.97zM13.225 2.36L13.225 20.64A1.725 1.725 0 0 1 9.775 20.64L9.775 2.36A1.725 1.725 0 0 1 13.225 2.36zM18.625 5.63L18.625 17.37A1.725 1.725 0 0 1 15.175 17.37L15.175 5.63A1.725 1.725 0 0 1 18.625 5.63zM24.025 8.89L24.025 14.11A1.725 1.725 0 0 1 20.575 14.11L20.575 8.89A1.725 1.725 0 0 1 24.025 8.89z")
            }, wave: true),
            new GlassIcon("talk-muted", 23, 23, GlassHue.Cyan, .7f, new[] {
                new GlassPart("M2.425 9.81L2.425 13.19A1.725 1.725 0 0 1 -1.025 13.19L-1.025 9.81A1.725 1.725 0 0 1 2.425 9.81zM7.825 8.12L7.825 14.88A1.725 1.725 0 0 1 4.375 14.88L4.375 8.12A1.725 1.725 0 0 1 7.825 8.12zM13.225 6.77L13.225 16.23A1.725 1.725 0 0 1 9.775 16.23L9.775 6.77A1.725 1.725 0 0 1 13.225 6.77zM18.625 8.46L18.625 14.54A1.725 1.725 0 0 1 15.175 14.54L15.175 8.46A1.725 1.725 0 0 1 18.625 8.46zM24.025 10.15L24.025 12.85A1.725 1.725 0 0 1 20.575 12.85L20.575 10.15A1.725 1.725 0 0 1 24.025 10.15z")
            }, wave: true),
            new GlassIcon("mic-on", 52, 52, GlassHue.Rose, .7f, new[] {
                new GlassPart("M21.2 18.05A4.8 4.8 0 0 1 30.8 18.05V24.95A4.8 4.8 0 0 1 21.2 24.95z"),
                new GlassPart("M35 23.75A9 9 0 0 1 17 23.75", outline: "M36.35 23.75A10.35 10.35 0 0 1 15.65 23.75A1.35 1.35 0 0 1 18.35 23.75A7.65 7.65 0 0 0 33.65 23.75A1.35 1.35 0 0 1 36.35 23.75z"),
                new GlassPart("M27.35 32.75L27.35 37.25A1.35 1.35 0 0 1 24.65 37.25L24.65 32.75A1.35 1.35 0 0 1 27.35 32.75z"),
                new GlassPart("M20.75 35.9L31.25 35.9A1.35 1.35 0 0 1 31.25 38.6L20.75 38.6A1.35 1.35 0 0 1 20.75 35.9z")
            }),
            new GlassIcon("mic-muted", 52, 52, GlassHue.Rose, .7f, new[] {
                new GlassPart("M21.2 18.05A4.8 4.8 0 0 1 30.8 18.05V24.95A4.8 4.8 0 0 1 21.2 24.95z"),
                new GlassPart("M35 23.75A9 9 0 0 1 17 23.75", outline: "M36.35 23.75A10.35 10.35 0 0 1 15.65 23.75A1.35 1.35 0 0 1 18.35 23.75A7.65 7.65 0 0 0 33.65 23.75A1.35 1.35 0 0 1 36.35 23.75z"),
                new GlassPart("M27.35 32.75L27.35 37.25A1.35 1.35 0 0 1 24.65 37.25L24.65 32.75A1.35 1.35 0 0 1 27.35 32.75z"),
                new GlassPart("M20.75 35.9L31.25 35.9A1.35 1.35 0 0 1 31.25 38.6L20.75 38.6A1.35 1.35 0 0 1 20.75 35.9z"),
                new GlassPart("M15.7925331453 11.4215174359L38.2925331453 33.1715174359A1.5 1.5 0 0 1 36.2074668547 35.3284825641L13.7074668547 13.5784825641A1.5 1.5 0 0 1 15.7925331453 11.4215174359z", ink: 0xE82440)
            }, "M16.9393196051 10.2351866154L39.4393196051 31.9851866154A3.15 3.15 0 0 1 35.0606803949 36.5148133846L12.5606803949 14.7648133846A3.15 3.15 0 0 1 16.9393196051 10.2351866154z", 4),
            Glyph("gmail", 24, 24,
                new GlassPart("M24 5.457v13.909c0 .904-.732 1.636-1.636 1.636h-3.819V11.73L12 16.64l-6.545-4.91v9.273H1.636A1.636 1.636 0 0 1 0 19.366V5.457c0-2.023 2.309-3.178 3.927-1.964L5.455 4.64 12 9.548l6.545-4.91 1.528-1.145C21.69 2.28 24 3.434 24 5.457z", ink: 0xEA4335)),
            Glyph("notion", 24, 24,
                new GlassPart("M4.459 4.208c.746.606 1.026.56 2.428.466l13.215-.793c.28 0 .047-.28-.046-.326L17.86 1.968c-.42-.326-.981-.7-2.055-.607L3.01 2.295c-.466.046-.56.28-.374.466zm.793 3.08v13.904c0 .747.373 1.027 1.214.98l14.523-.84c.841-.046.935-.56.935-1.167V6.354c0-.606-.233-.933-.748-.887l-15.177.887c-.56.047-.747.327-.747.933zm14.337.745c.093.42 0 .84-.42.888l-.7.14v10.264c-.608.327-1.168.514-1.635.514-.748 0-.935-.234-1.495-.933l-4.577-7.186v6.952L12.21 19s0 .84-1.168.84l-3.222.186c-.093-.186 0-.653.327-.746l.84-.233V9.854L7.822 9.76c-.094-.42.14-1.026.793-1.073l3.456-.233 4.764 7.279v-6.44l-1.215-.139c-.093-.514.28-.887.747-.933zM1.936 1.035l13.31-.98c1.634-.14 2.055-.047 3.082.7l4.249 2.986c.7.513.934.653.934 1.213v16.378c0 1.026-.373 1.634-1.68 1.726l-15.458.934c-.98.047-1.448-.093-1.962-.747l-3.129-4.06c-.56-.747-.793-1.306-.793-1.96V2.667c0-.839.374-1.54 1.447-1.632z", ink: 0xFFFFFF)),
            Glyph("linear", 24, 24,
                new GlassPart("M2.886 4.18A11.982 11.982 0 0 1 11.99 0C18.624 0 24 5.376 24 12.009c0 3.64-1.62 6.903-4.18 9.105L2.887 4.18ZM1.817 5.626l16.556 16.556c-.524.33-1.075.62-1.65.866L.951 7.277c.247-.575.537-1.126.866-1.65ZM.322 9.163l14.515 14.515c-.71.172-1.443.282-2.195.322L0 11.358a12 12 0 0 1 .322-2.195Zm-.17 4.862 9.823 9.824a12.02 12.02 0 0 1-9.824-9.824Z", ink: 0x5E6AD2)),
            Glyph("todoist", 24, 24,
                new GlassPart("M21 0H3C1.35 0 0 1.35 0 3v3.858s3.854 2.24 4.098 2.38c.31.18.694.177 1.004 0 .26-.147 8.02-4.608 8.136-4.675.279-.161.58-.107.748-.01.164.097.606.348.84.48.232.134.221.502.013.622l-9.712 5.59c-.346.2-.69.204-1.048.002C3.478 10.907.998 9.463 0 8.882v2.02l4.098 2.38c.31.18.694.177 1.004 0 .26-.147 8.02-4.609 8.136-4.676.279-.16.58-.106.748-.008.164.096.606.347.84.48.232.133.221.5.013.62-.208.121-9.288 5.346-9.712 5.59-.346.2-.69.205-1.048.002C3.478 14.951.998 13.506 0 12.926v2.02l4.098 2.38c.31.18.694.177 1.004 0 .26-.147 8.02-4.609 8.136-4.676.279-.16.58-.106.748-.009.164.097.606.348.84.48.232.133.221.502.013.622l-9.712 5.59c-.346.199-.69.204-1.048.001C3.478 18.994.998 17.55 0 16.97V21c0 1.65 1.35 3 3 3h18c1.65 0 3-1.35 3-3V3c0-1.65-1.35-3-3-3z", ink: 0xE44332)),
            Glyph("github", 24, 24,
                new GlassPart("M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12", ink: 0xFFFFFF)),
            Glyph("atlassian", 24, 24,
                new GlassPart("M7.12 11.084a.683.683 0 00-1.16.126L.075 22.974a.703.703 0 00.63 1.018h8.19a.678.678 0 00.63-.39c1.767-3.65.696-9.203-2.406-12.52zM11.434.386a15.515 15.515 0 00-.906 15.317l3.95 7.9a.703.703 0 00.628.388h8.19a.703.703 0 00.63-1.017L12.63.38a.664.664 0 00-1.196.006z", ink: 0x2684FF)),
            Glyph("monday", 24, 24,
                new GlassPart("M26.1249 89.4621C21.8937 89.4583 17.9979 87.255 15.9501 83.7076C13.9023 80.1603 14.0251 75.8276 16.2707 72.3919L37.2233 40.3436C39.3754 36.854 43.3343 34.7579 47.5633 34.869C51.7924 34.9801 55.6255 37.2808 57.5748 40.8782C59.5241 44.4755 59.2826 48.803 56.9441 52.1807L36.0039 84.229C33.8741 87.4897 30.1398 89.4678 26.1249 89.4621Z", ink: 0xFB275D, scale: .24f, offset: -2.64f),
                new GlassPart("M61.8246 89.462C57.6004 89.4582 53.711 87.2602 51.6665 83.7213C49.6221 80.1823 49.7446 75.86 51.9865 72.4324L72.8986 40.4602C75.017 36.9197 78.9898 34.7734 83.2506 34.8677C87.5114 34.962 91.3764 37.2816 93.3217 40.912C95.2669 44.5424 94.9803 48.901 92.5748 52.2692L71.6627 84.2414C69.541 87.4872 65.8241 89.4596 61.8246 89.462V89.462Z", ink: 0xFFCC00, scale: .24f, offset: -2.64f),
                new GlassPart("M96.6298 89.5272C103.029 89.5272 108.217 84.3486 108.217 77.9605C108.217 71.5723 103.029 66.3937 96.6298 66.3937C90.2306 66.3937 85.043 71.5723 85.043 77.9605C85.043 84.3486 90.2306 89.5272 96.6298 89.5272Z", ink: 0x00CA72, scale: .24f, offset: -2.64f)),
            Glyph("miro", 24, 24,
                new GlassPart("M17.392 0H13.9L17 4.808 10.444 0H6.949l3.102 6.3L3.494 0H0l3.05 8.131L0 24h3.494L10.05 6.985 6.949 24h3.494L17 5.494 13.899 24h3.493L24 3.672 17.392 0z", ink: 0xFFFFFF)),
            Glyph("cloudflare", 24, 24,
                new GlassPart("M16.5088 16.8447c.1475-.5068.0908-.9707-.1553-1.3154-.2246-.3164-.6045-.499-1.0615-.5205l-8.6592-.1123a.1559.1559 0 0 1-.1333-.0713c-.0283-.042-.0351-.0986-.021-.1553.0278-.084.1123-.1484.2036-.1562l8.7359-.1123c1.0351-.0489 2.1601-.8868 2.5537-1.9136l.499-1.3013c.0215-.0561.0293-.1128.0147-.168-.5625-2.5463-2.835-4.4453-5.5499-4.4453-2.5039 0-4.6284 1.6177-5.3876 3.8614-.4927-.3658-1.1187-.5625-1.794-.499-1.2026.119-2.1665 1.083-2.2861 2.2856-.0283.31-.0069.6128.0635.894C1.5683 13.171 0 14.7754 0 16.752c0 .1748.0142.3515.0352.5273.0141.083.0844.1475.1689.1475h15.9814c.0909 0 .1758-.0645.2032-.1553l.12-.4268zm2.7568-5.5634c-.0771 0-.1611 0-.2383.0112-.0566 0-.1054.0415-.127.0976l-.3378 1.1744c-.1475.5068-.0918.9707.1543 1.3164.2256.3164.6055.498 1.0625.5195l1.8437.1133c.0557 0 .1055.0263.1329.0703.0283.043.0351.1074.0214.1562-.0283.084-.1132.1485-.204.1553l-1.921.1123c-1.041.0488-2.1582.8867-2.5527 1.914l-.1406.3585c-.0283.0713.0215.1416.0986.1416h6.5977c.0771 0 .1474-.0489.169-.126.1122-.4082.1757-.837.1757-1.2803 0-2.6025-2.125-4.727-4.7344-4.727", ink: 0xF38020)),
            Glyph("context7", 24, 24,
                new GlassPart("M10.5724 15.2565C10.5724 17.5025 9.6613 19.3778 8.17805 21.1047H11.6319L11.6319 22.7786H6.33459V21.1895C7.95557 19.3566 8.58065 17.8628 8.58065 15.2565L10.5724 15.2565Z M17.4276 15.2565C17.4276 17.5025 18.3387 19.3778 19.822 21.1047H16.3681V22.7786H21.6654V21.1895C20.0444 19.3566 19.4194 17.8628 19.4194 15.2565H17.4276Z M10.5724 12.7435C10.5724 10.4975 9.66131 8.62224 8.17807 6.89532L11.6319 6.89532V5.22137L6.33461 5.22137V6.81056C7.95558 8.64343 8.58066 10.1373 8.58066 12.7435L10.5724 12.7435Z M17.4276 12.7435C17.4276 10.4975 18.3387 8.62224 19.822 6.89532L16.3681 6.89532L16.3681 5.22138L21.6654 5.22138V6.81056C20.0445 8.64343 19.4194 10.1373 19.4194 12.7435H17.4276Z", ink: 0xFFFFFF, scale: .857142857142857f)),
            Glyph("icloud", 24, 24,
                new GlassPart("M13.762 4.29a6.51 6.51 0 0 0-5.669 3.332 3.571 3.571 0 0 0-1.558-.36 3.571 3.571 0 0 0-3.516 3A4.918 4.918 0 0 0 0 14.796a4.918 4.918 0 0 0 4.92 4.914 4.93 4.93 0 0 0 .617-.045h14.42c2.305-.272 4.041-2.258 4.043-4.589v-.009a4.594 4.594 0 0 0-3.727-4.508 6.51 6.51 0 0 0-6.511-6.27z", ink: 0x3693F3)),
            Glyph("envelope", 24, 24,
                new GlassPart("M2 5h20v14H2zM3.8 6.8v10.4h16.4V6.8z", true),
                new GlassPart("M3.8 6.8h2.4L12 11.2l5.8-4.4h2.4L12 13.3z")),
            Glyph("discord", 24, 24,
                new GlassPart("M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189z")),
            Glyph("copy", 24, 24,
                new GlassPart("M8 2.5h11.5V17H8zm2.1 2.1v10.3h7.3V4.6zM4.5 6.5h2.1v13h8.9v2.1h-11z", true)),
            Glyph("check", 24, 24,
                new GlassPart("M3.8 12.7l1.9-1.9 4.3 4.3 8.3-8.3 1.9 1.9L10 18.9z")),
            Glyph("warn", 24, 24,
                new GlassPart("M12 2.2 23 21H1zM10.9 9v6.2h2.2V9zm0 7.6v2.2h2.2v-2.2z", true)),
            Glyph("bolt", 24, 24,
                new GlassPart("M13.6 1.8 4.6 13.6h6.1L9.4 22.2l9-11.8h-6.1z")),
            Glyph("globe", 24, 24,
                new GlassPart("M12 2a10 10 0 1 1 0 20 10 10 0 0 1 0-20zm0 1.8a8.2 8.2 0 1 0 0 16.4 8.2 8.2 0 0 0 0-16.4z", true),
                new GlassPart("M12 2c2.4 0 4.2 4.5 4.2 10s-1.8 10-4.2 10-4.2-4.5-4.2-10S9.6 2 12 2zm0 1.8c-1.2 0-2.5 3.6-2.5 8.2s1.3 8.2 2.5 8.2 2.5-3.6 2.5-8.2-1.3-8.2-2.5-8.2z", true),
                new GlassPart("M3 11.1h18v1.8H3z")),
            Glyph("tray", 24, 24,
                new GlassPart("M12 6.8l7.2 7.2-1.7 1.7L12 10.2l-5.5 5.5-1.7-1.7z"),
                new GlassPart("M3 19h18v2H3z")),
            Glyph("ptr", 24, 24,
                new GlassPart("M5 2.5l13.6 11.3-6.2.5 3.7 7.2-2.5 1.3-3.7-7.3L5 19.4z")),
            Glyph("mic", 24, 24,
                new GlassPart("M12 2.5a3.5 3.5 0 0 1 3.5 3.5v6a3.5 3.5 0 0 1-7 0V6A3.5 3.5 0 0 1 12 2.5zM5.2 11.2h2.1a4.7 4.7 0 0 0 9.4 0h2.1a6.8 6.8 0 0 1-5.75 6.72V21h-2.1v-3.08A6.8 6.8 0 0 1 5.2 11.2z")),
            Glyph("help", 24, 24,
                new GlassPart("M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 15.6a1.3 1.3 0 1 1 0-2.6 1.3 1.3 0 0 1 0 2.6zm1.4-4.8v1h-2.4v-1.5c0-1.1.7-1.8 1.6-2.3.7-.4 1.1-.8 1.1-1.5 0-.8-.7-1.4-1.6-1.4-.9 0-1.6.5-1.9 1.4l-2.2-.7C8.5 6 10.1 4.9 12.2 4.9c2.4 0 4.1 1.4 4.1 3.5 0 1.4-.8 2.4-2 3-.7.4-.9.7-.9 1.4z", true)),
        };

        private static readonly Dictionary<string, GlassIcon> byName = icons.ToDictionary(icon => icon.Name, StringComparer.Ordinal);
        private static readonly GlassGradient[] hues =
        {
            Gradient(0xF2FFFF, 0x5EF0F6, 0x1497A6),
            Gradient(0xFFF8D6, 0xF4D646, 0xB4840E),
            Gradient(0xE4F4FF, 0x38B0FF, 0x1458A8),
            Gradient(0xFFE2F1, 0xFF4F9C, 0xA3104F),
            Gradient(0xFFE4E6, 0xFF5D66, 0xB01F2D)
        };
        private static readonly GlassGradient gloss = GlassGradient.Linear(180, new GlassStop(0, Color.White),
            new GlassStop(.4f, Color.FromArgb(0, Color.White)));

        private static Color Rgb(int value) { return Color.FromArgb(unchecked((int)0xFF000000) | value); }

        private static GlassGradient Gradient(int light, int mid, int dark)
        {
            return GlassGradient.Linear(180, new GlassStop(0, Rgb(light)), new GlassStop(.42f, Rgb(mid)), new GlassStop(1, Rgb(dark)));
        }

        private static GlassImage Load(string name)
        {
            using (Stream stream = typeof(GlassIcons).Assembly.GetManifestResourceStream("Capri.GlassIcon." + name + ".png"))
            {
                if (stream == null) return null;
                try
                {
                    using (Bitmap bitmap = new Bitmap(stream)) return new GlassImage(new Bitmap(bitmap));
                }
                catch (ArgumentException) { return null; }
            }
        }

        private static RectangleF Fit(RectangleF box, float w, float h)
        {
            float scale = Math.Min(box.Width / w, box.Height / h);
            w *= scale;
            h *= scale;
            return new RectangleF(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }

        public static void Plain(GlassCanvas g, string name, RectangleF box, Color colour)
        {
            Draw(g, byName[name], box, colour);
        }

        public static void Rich(GlassCanvas g, string name, RectangleF box, GlassHue hue, float splitPx)
        {
            Draw(g, byName[name], box, Color.Empty, hues[(int)hue], splitPx, true);
        }

        public static void Fill(GlassCanvas g, string name, RectangleF box, GlassHue hue)
        {
            Draw(g, byName[name], box, Color.Empty, hues[(int)hue]);
        }

        public static void Original(GlassCanvas g, string name, RectangleF box, Color colour)
        {
            Draw(g, byName[name], box, colour, original: true);
        }

        // One ellipse per tile size, so the canvas keeps its geometry and blur between frames.
        private static readonly Dictionary<long, GlassPath> glows = new Dictionary<long, GlassPath>();

        public static void Glow(GlassCanvas g, RectangleF tile, GlassHue hue, float opacity)
        {
            int alpha = (int)(Math.Min(1, Math.Max(0, opacity)) * 255 + .5f);
            if (alpha == 0) return;
            float w = tile.Width * .44f, h = tile.Height * .5f;
            long key = ((long)Math.Round(w * 64) << 32) | (uint)Math.Round(h * 64);
            GlassPath blob;
            if (!glows.TryGetValue(key, out blob)) glows[key] = blob = GlassPath.Ellipse(new RectangleF(0, 0, w, h));
            g.Save();
            try
            {
                g.Translate(tile.X + tile.Width * .28f, tile.Y + tile.Height * .14f);
                g.Blur(blob, Color.FromArgb(alpha, hues[(int)hue].Stops[1].Color), 16);
            }
            finally { g.Restore(); }
        }

        private static void Draw(GlassCanvas g, GlassIcon icon, RectangleF box, Color colour, GlassGradient gradient = null,
            float split = 0, bool shine = false, bool original = false)
        {
            if (box.Width <= 0 || box.Height <= 0) return;
            RectangleF dest = Fit(box, icon.View.Width, icon.View.Height);
            DrawIcon(g, icon, dest, icon.Png.Value, colour, gradient, split, shine, original);
        }

        private static void DrawIcon(GlassCanvas g, GlassIcon icon, RectangleF dest, GlassImage png, Color colour,
            GlassGradient gradient, float split, bool shine, bool original)
        {
            if (png != null)
            {
                g.Image(png, Fit(dest, png.Width, png.Height), 1);
                return;
            }

            g.Save();
            try
            {
                g.Translate(dest.X, dest.Y);
                float scale = dest.Width / icon.View.Width;
                g.ScaleAt(scale, scale, 0, 0);
                if (split != 0)
                {
                    Fringe(g, icon, -split, Rgb(0x5EF0F6), .5f);
                    Fringe(g, icon, split, Rgb(0xFF2E88), .45f);
                }
                Layer(g, icon, colour, gradient, 1, original);
                if (shine) Layer(g, icon, Color.Empty, gloss, .55f, false);
            }
            finally { g.Restore(); }
        }

        private static void Fringe(GlassCanvas g, GlassIcon icon, float dx, Color colour, float alpha)
        {
            g.Save();
            try
            {
                g.Translate(dx, 0);
                g.PushOpacity(alpha);
                try { Layer(g, icon, colour, null, 1, false); }
                finally { g.Pop(); }
            }
            finally { g.Restore(); }
        }

        private static void Layer(GlassCanvas g, GlassIcon icon, Color colour, GlassGradient fill, float alpha, bool original)
        {
            int i = 0;
            if (icon.Clipped != 0)
            {
                g.PushClip(icon.Clip.Value);
                try
                {
                    for (; i < icon.Clipped; i++) Paint(g, icon.Parts[i], colour, fill, alpha, original);
                }
                finally { g.Pop(); }
            }
            for (; i < icon.Parts.Length; i++) Paint(g, icon.Parts[i], colour, fill, alpha, original);
        }

        private static void Paint(GlassCanvas g, GlassPart part, Color colour, GlassGradient fill, float alpha, bool original)
        {
            GlassPath path = part.Path.Value;
            alpha *= part.Opacity;
            if (alpha != 1) g.PushOpacity(alpha);
            try
            {
                if (fill != null) g.Fill(path, fill, part.Box.Value);
                else g.Fill(path, original && part.Ink >= 0 ? Rgb(part.Ink) : colour);
            }
            finally
            {
                if (alpha != 1) g.Pop();
            }
        }

        internal static int Count { get { return icons.Length; } }

        internal static string Sample(GlassCanvas g, int index, RectangleF plain, RectangleF rich)
        {
            GlassIcon icon = icons[index];
            Plain(g, icon.Name, plain, Rgb(0xFF5F58));
            Rich(g, icon.Name, rich, icon.Hue, icon.Split);
            return icon.Name;
        }

        private struct GlassRange
        {
            public double Lo, Hi;

            public void Add(double x)
            {
                Lo = Math.Min(Lo, x);
                Hi = Math.Max(Hi, x);
            }

            public void Quad(double p0, double p1, double p2)
            {
                double d = p0 - 2 * p1 + p2;
                if (d == 0) return;
                double t = (p0 - p1) / d;
                if (t > 0 && t < 1)
                {
                    double u = 1 - t;
                    Add(u * u * p0 + 2 * u * t * p1 + t * t * p2);
                }
            }

            public void Cubic(double p0, double p1, double p2, double p3)
            {
                double a = p3 - 3 * p2 + 3 * p1 - p0, b = 2 * (p2 - 2 * p1 + p0), c = p1 - p0;
                if (Math.Abs(a) < 1e-12)
                {
                    if (b != 0) CubicAt(-c / b, p0, p1, p2, p3);
                    return;
                }
                double sq = b * b - 4 * a * c;
                if (sq < 0) return;
                double root = Math.Sqrt(sq);
                CubicAt((-b - root) / (2 * a), p0, p1, p2, p3);
                CubicAt((-b + root) / (2 * a), p0, p1, p2, p3);
            }

            private void CubicAt(double t, double p0, double p1, double p2, double p3)
            {
                if (t <= 0 || t >= 1) return;
                double u = 1 - t;
                Add(u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3);
            }

            public void Arc(double center, double a, double b, double start, double span, bool sweep)
            {
                double angle = Math.Atan2(b, a);
                double extent = Math.Sqrt(a * a + b * b);
                if (Turn(sweep ? angle - start : start - angle) <= span) Add(center + extent);
                angle += Math.PI;
                if (Turn(sweep ? angle - start : start - angle) <= span) Add(center - extent);
            }
        }

        private static double Turn(double angle)
        {
            double turn = 2 * Math.PI;
            angle %= turn;
            return angle < 0 ? angle + turn : angle;
        }

        private static void ArcBox(List<float> args, int at, double x, double y, ref GlassRange bx, ref GlassRange by)
        {
            double endX = args[at + 5], endY = args[at + 6];
            if (x == endX && y == endY) return;
            double rx = args[at], ry = args[at + 1], phi = args[at + 2] * Math.PI / 180;
            bool sweep = args[at + 4] != 0;
            double c = Math.Cos(phi), s = Math.Sin(phi), dx = (x - endX) / 2, dy = (y - endY) / 2;
            double u = (c * dx + s * dy) / rx, v = (c * dy - s * dx) / ry;
            double size = u * u + v * v;
            if (size > 1)
            {
                double scale = Math.Sqrt(size);
                rx *= scale; ry *= scale; u /= scale; v /= scale;
                size = 1;
            }
            double mid = Math.Sqrt((1 - size) / size);
            if ((args[at + 3] != 0) == sweep) mid = -mid;
            double cu = mid * v, cv = -mid * u;
            double cx = (x + endX) / 2 + c * rx * cu - s * ry * cv;
            double cy = (y + endY) / 2 + s * rx * cu + c * ry * cv;
            double start = Math.Atan2(v - cv, u - cu), end = Math.Atan2(-v - cv, -u - cu);
            double span = Turn(sweep ? end - start : start - end);
            bx.Arc(cx, c * rx, -s * ry, start, span, sweep);
            by.Arc(cy, s * rx, c * ry, start, span, sweep);
        }

        private static RectangleF PathBox(GlassPath path)
        {
            GlassRange bx = new GlassRange { Lo = double.PositiveInfinity, Hi = double.NegativeInfinity }, by = bx;
            List<float> a = path.Args;
            double x = 0, y = 0, sx = 0, sy = 0;
            int i = 0;
            foreach (GlassOp op in path.Ops)
            {
                switch (op)
                {
                    case GlassOp.Move: sx = a[i]; sy = a[i + 1]; break;
                    case GlassOp.Quad:
                        bx.Quad(x, a[i], a[i + 2]);
                        by.Quad(y, a[i + 1], a[i + 3]);
                        i += 2;
                        break;
                    case GlassOp.Cubic:
                        bx.Cubic(x, a[i], a[i + 2], a[i + 4]);
                        by.Cubic(y, a[i + 1], a[i + 3], a[i + 5]);
                        i += 4;
                        break;
                    case GlassOp.Arc: ArcBox(a, i, x, y, ref bx, ref by); i += 5; break;
                    case GlassOp.Close: x = sx; y = sy; continue;
                }
                x = a[i++];
                y = a[i++];
                bx.Add(x);
                by.Add(y);
            }
            return RectangleF.FromLTRB((float)bx.Lo, (float)by.Lo, (float)bx.Hi, (float)by.Hi);
        }

        private static void CheckBoard(string board, string names, string expected)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            StringBuilder data = new StringBuilder();
            foreach (string name in names.Split(' '))
            {
                GlassIcon icon = byName[name];
                data.Append(name).Append('|').Append(icon.View.Width.ToString("R", culture)).Append('|')
                    .Append(icon.View.Height.ToString("R", culture)).Append('\n');
                foreach (GlassPart part in icon.Parts)
                    data.Append(part.EvenOdd ? '1' : '0').Append('|').Append(part.Opacity.ToString("R", culture)).Append('|')
                        .Append(part.Data).Append('\n');
                if (icon.Cut != null) data.Append(icon.Cut).Append('\n');
            }
            using (SHA256 hash = SHA256.Create())
            {
                string actual = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(data.ToString()))).Replace("-", "");
                if (actual != expected) throw new Exception("Icon paths differ from " + board + ".");
            }
        }

        private static void CheckNames(string board, string names)
        {
            foreach (string name in names.Split(' '))
                if (!byName.ContainsKey(name)) throw new Exception(board + " uses a missing icon: " + name + ".");
        }

        internal static void Smoke(List<string> checks)
        {
            foreach (GlassIcon icon in icons)
            {
                RectangleF allowed = icon.View;
                allowed.Inflate(icon.Wave ? 1.027f : .002f, icon.Wave ? .727f : .002f);
                foreach (GlassPart part in icon.Parts)
                {
                    GlassPath path = part.Path.Value;
                    RectangleF box = part.Box.Value;
                    if (path.Ops.Count < 2 || path.Ops[0] != GlassOp.Move || box.Width <= 0 || box.Height <= 0)
                        throw new Exception("An icon has no figure: " + icon.Name + ".");
                    if (!allowed.Contains(box)) throw new Exception("An icon is outside its viewBox: " + icon.Name + ".");
                }
                if (icon.Clipped != 0 && !icon.Clip.Value.EvenOdd) throw new Exception("An icon mask has no cutout.");
            }
            checks.Add("PASS glass icons parse and fit their board bounds");

            CheckBoard("CMotion, Combo, Settings",
                "apps mods sliders computer scan weather hourglass games music clips code files maker brain gifs holo full " +
                "camera room phone call skin spark you wave moves keys shard trash eye habits speaker search",
                "6CA96C6C3763B578F263FADE63E7596FBAD287AF1F41875F93A31354DB63D332");
            CheckBoard("CallRow",
                "holo full camera room phone call",
                "BE0166D6B162DBB0C5FDE9FC1B85E4F6CD9CEEEFC296499DC9C0997A856291DF");
            CheckBoard("Icons",
                "computer scan weather hourglass games music clips code files maker brain gifs holo",
                "41051BE13F632ECDB341C1D020731DC724E6848F58A9D3C4D91630974BE73D36");
            CheckBoard("Main",
                "computer scan weather hourglass games music clips code files maker brain gifs holo full camera room phone " +
                "call mic skin spark",
                "756A451BBFC595D300FE9B8192025CCC64A11F49F27235453F1A546710A45975");
            CheckBoard("Netrunner",
                "apps mods sliders computer scan weather hourglass games music clips code files maker brain gifs holo full " +
                "camera room phone call skin spark",
                "158096037D1FCCEFE0E25FB6705CBB0902939AEFFC9362D5E92E0C6BF0BD4D43");
            CheckBoard("Quick",
                "apps mods sliders computer scan weather hourglass games music clips code files maker brain gifs holo full " +
                "camera room phone call skin spark you wave moves keys shard trash eye habits speaker search quiet hide",
                "9980D57B3ED90AFA0749C69CF06193F72F8F5C2713A748A0A659F6ADA95E967A");
            CheckBoard("Sheets",
                "apps mods sliders computer scan weather hourglass games music clips code files maker brain gifs holo full " +
                "camera room phone call skin spark wave",
                "78193D5B2A4123CD078DC8229CC4446FA396212967E15C20373F8B60A6E960E1");
            CheckNames("CMotion",
                "apps arrow-left arrow-right atlassian brain call camera chevron-down chevron-left chevron-right clips " +
                "close code computer eye files full games gifs github gmail habits holo hourglass keys linear maker " +
                "minimize miro mods monday moves music notion phone play room scan search shard skin sliders spark speaker " +
                "todoist trash wave weather you");
            CheckNames("CallRow",
                "call camera chevron-down chevron-right full holo mic-muted mic-on phone room talk-full talk-low talk-muted " +
                "tick type");
            CheckNames("Combo",
                "apps arrow-left arrow-right atlassian brain call camera chevron-down chevron-left chevron-right clips " +
                "close code computer eye files full games gifs github gmail habits holo hourglass keys linear maker " +
                "minimize miro mods monday moves music notion phone room scan search shard skin sliders spark speaker " +
                "todoist trash wave weather you");
            CheckNames("Icons",
                "atlassian brain clips code computer files games gifs github gmail holo hourglass linear maker miro monday " +
                "music notion scan todoist weather");
            CheckNames("Main",
                "atlassian brain call camera chevron-down-small chevron-left chevron-right clips close code computer " +
                "discord files full games gifs github gmail holo hourglass linear maker mic minimize miro monday music " +
                "notion phone room scan skin spark todoist weather");
            CheckNames("Netrunner",
                "apps arrow-left arrow-right atlassian brain call camera chevron-down chevron-group clips code computer " +
                "files full games gifs github gmail holo hourglass linear maker miro mods monday music notion phone room " +
                "scan skin sliders spark todoist weather");
            CheckNames("Quick",
                "call clips games grip hide holo music play quick-bar quiet");
            CheckNames("Settings",
                "apps arrow-left arrow-right brain call chevron-left chevron-right clips close computer eye games habits " +
                "hourglass keys minimize mods moves scan search shard sliders spark speaker trash wave weather you");
            CheckNames("Sheets",
                "arrow-left arrow-right brain chevron-right close discord wave");
            checks.Add("PASS board icon names and prefixed copies match");
            CheckDraw(checks);
        }

        private static bool Near(float actual, float expected) { return Math.Abs(actual - expected) < .002f; }

        private static bool Near(RectangleF actual, RectangleF expected)
        {
            return Near(actual.X, expected.X) && Near(actual.Y, expected.Y) &&
                Near(actual.Width, expected.Width) && Near(actual.Height, expected.Height);
        }

        private static void CheckDraw(List<string> checks)
        {
            RectangleF box = Fit(new RectangleF(8, 12, 48, 60), 24, 24);
            GlassIcon files = byName["files"];
            Color red = Rgb(0xFF5F58);
            GlassIconCheck plain = new GlassIconCheck();
            DrawIcon(plain, files, box, null, red, null, 0, false, false);
            if (plain.Order != "cc" || plain.Colours.Any(c => c != red) ||
                !plain.Alphas.SequenceEqual(new[] { .55f }) || !plain.Moves.SequenceEqual(new[] { new PointF(8, 18) }) ||
                plain.Zoom != 2 || !plain.Balanced)
                throw new Exception("Plain icons lost their colour, opacity or placement.");

            GlassIconCheck rich = new GlassIconCheck();
            GlassGradient blue = hues[(int)GlassHue.Blue];
            DrawIcon(rich, files, box, null, Color.Empty, blue, .8f, true, false);
            if (rich.Order != "ccccgggg" ||
                !rich.Moves.SequenceEqual(new[] { new PointF(8, 18), new PointF(-.8f, 0), new PointF(.8f, 0) }) ||
                rich.Colours[0] != Rgb(0x5EF0F6) || rich.Colours[2] != Rgb(0xFF2E88) ||
                !rich.Alphas.SequenceEqual(new[] { .5f, .55f, .45f, .55f, .55f, .55f, .55f * .55f }) ||
                !rich.Gradients.SequenceEqual(new[] { blue, blue, gloss, gloss }) || blue.Angle != 180 ||
                blue.Stops[1].At != .42f || blue.Stops[1].Color != Rgb(0x38B0FF) || gloss.Stops[1].At != .4f ||
                !Near(rich.Boxes[1], new RectangleF(14.5f, 2, 5.5f, 5.5f)) ||
                !object.ReferenceEquals(plain.Paths[0], rich.Paths[0]) || !rich.Balanced)
                throw new Exception("Rich icons lost their layer order, offsets, stops or cached paths.");

            GlassIconCheck fill = new GlassIconCheck();
            GlassIcon spark = byName["spark"];
            DrawIcon(fill, spark, box, null, Color.Empty, hues[(int)GlassHue.Cyan], 0, false, false);
            if (fill.Order != "g" || fill.Gradients[0] != hues[(int)GlassHue.Cyan] || !fill.Balanced)
                throw new Exception("Gradient-only icons drew extra layers.");

            GlassIconCheck hide = new GlassIconCheck();
            DrawIcon(hide, byName["hide"], box, null, red, null, 0, false, false);
            if (hide.Order != "cc" || hide.Clips != 1 || !hide.Balanced)
                throw new Exception("The hide icon lost its mask.");

            using (GlassImage png = new GlassImage(new Bitmap(8, 4)))
            {
                GlassIconCheck picture = new GlassIconCheck();
                DrawIcon(picture, files, box, png, red, blue, .8f, true, false);
                DrawIcon(picture, files, box, png, red, null, 0, false, false);
                if (picture.Order != "ii" || picture.Picture != png || picture.Alpha != 1 ||
                    !Near(picture.PictureBox, new RectangleF(8, 30, 48, 24)) || !picture.Balanced)
                    throw new Exception("A replacement PNG drew vector layers or lost its aspect ratio.");
            }

            GlassIconCheck original = new GlassIconCheck();
            DrawIcon(original, byName["monday"], box, null, red, null, 0, false, true);
            if (!original.Colours.SequenceEqual(new[] { Rgb(0xFB275D), Rgb(0xFFCC00), Rgb(0x00CA72) }))
                throw new Exception("The board logo lost its own colours.");

            GlassIconCheck glow = new GlassIconCheck();
            Glow(glow, new RectangleF(5, 8, 100, 92), GlassHue.Gold, .5f);
            PointF at = glow.Moves.Count == 1 ? glow.Moves[0] : PointF.Empty;
            if (!Near(new RectangleF(glow.Blob.X + at.X, glow.Blob.Y + at.Y, glow.Blob.Width, glow.Blob.Height),
                    new RectangleF(33, 20.88f, 44, 46)) || glow.BlurSize != 16 || glow.BlurInk != Color.FromArgb(128, Rgb(0xF4D646)))
                throw new Exception("Tile glow lost its shape, hue or blur.");

            GlassIconCheck sheet = new GlassIconCheck();
            GlassIconSheet scene = new GlassIconSheet();
            scene.Draw(sheet, 0);
            if (scene.Moving(0) || !sheet.Balanced || sheet.BlurSize != 16 ||
                !sheet.Labels.SequenceEqual(icons.Select(icon => icon.Name).Concat(new[] { "Her computer" })))
                throw new Exception("The icon sheet is missing icons or its glow sample.");
            checks.Add("PASS glass icon layers, PNG replacements, glow and preview");
        }

        private sealed class GlassIconCheck : GlassCanvas
        {
            private readonly StringBuilder draws = new StringBuilder();
            private int saves, layers;
            public readonly List<PointF> Moves = new List<PointF>();
            public readonly List<float> Alphas = new List<float>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<GlassPath> Paths = new List<GlassPath>();
            public readonly List<GlassGradient> Gradients = new List<GlassGradient>();
            public readonly List<RectangleF> Boxes = new List<RectangleF>();
            public readonly List<string> Labels = new List<string>();
            public float Zoom, BlurSize, Alpha;
            public RectangleF Blob, PictureBox;
            public Color BlurInk;
            public int Clips;
            public GlassImage Picture;

            public string Order { get { return draws.ToString(); } }
            public bool Balanced { get { return saves == 0 && layers == 0; } }
            public override float Width { get { return 1000; } }
            public override float Height { get { return 1000; } }
            public override float Scale { get { return 1; } }
            public override void Save() { saves++; }
            public override void Restore() { saves--; }
            public override void Translate(float dx, float dy) { Moves.Add(new PointF(dx, dy)); }
            public override void ScaleAt(float sx, float sy, float cx, float cy) { Zoom = sx; }
            public override void RotateAt(float degrees, float cx, float cy) { }
            public override void SkewAt(float degreesX, float degreesY, float cx, float cy) { }
            public override void PushClip(RectangleF r) { layers++; }
            public override void PushClip(GlassPath shape) { layers++; Clips++; }
            public override void PushOpacity(float alpha) { layers++; Alphas.Add(alpha); }
            public override void Pop() { layers--; }
            public override void Fill(RectangleF r, Color c) { }
            public override void Fill(RectangleF r, GlassGradient g, RectangleF box) { }
            public override void Fill(GlassPath shape, Color c) { draws.Append('c'); Colours.Add(c); Paths.Add(shape); }
            public override void Fill(GlassPath shape, GlassGradient g, RectangleF box)
            {
                draws.Append('g'); Gradients.Add(g); Boxes.Add(box); Paths.Add(shape);
            }
            public override void Stroke(GlassPath shape, Color c, float width) { }
            public override void Line(float x1, float y1, float x2, float y2, Color c, float width) { }
            public override void Inset(RectangleF r, Color c, float width) { }
            public override void Blur(GlassPath shape, Color c, float sigma) { Blob = PathBox(shape); BlurInk = c; BlurSize = sigma; }
            public override void Image(GlassImage image, RectangleF dest, RectangleF source, float alpha)
            {
                draws.Append('i'); Picture = image; PictureBox = dest; Alpha = alpha;
            }
            public override void Text(string text, GlassFont font, Color c, RectangleF box, GlassAlign align, int lines, bool ellipsis)
            {
                Labels.Add(text);
            }
            public override SizeF Measure(string text, GlassFont font, float width, int lines) { return SizeF.Empty; }
        }
    }

    internal sealed class GlassIconSheet : IGlassScene
    {
        private const int Columns = 8;
        private const float Cell = 112, Row = 64, Pad = 16;
        private static readonly GlassFont label = new GlassFont(GlassFace.Mono, 400, 12, 0, 16, false);
        private static readonly GlassFont tileName = new GlassFont(GlassFace.Rajdhani, 700, 10.5f, .08f, 12, true);
        private static readonly Color ink = Color.FromArgb(255, 138, 132);
        private static readonly Color hatch = Color.FromArgb(23, 255, 95, 88);
        private static readonly GlassGradient tileBase = GlassGradient.Linear(180,
            new GlassStop(0, Color.FromArgb(97, 110, 22, 34)), new GlassStop(1, Color.FromArgb(128, 40, 8, 14)));
        private static readonly GlassGradient tileHatch = GlassGradient.Stripes(135, hatch, 2, 7);

        private float TileTop { get { return Pad + ((GlassIcons.Count + Columns - 1) / Columns) * Row; } }

        public SizeF Size { get { return new SizeF(2 * Pad + Columns * Cell, TileTop + 92 + Pad); } }

        public bool Moving(double now) { return false; }

        public void Draw(GlassCanvas g, double now)
        {
            g.Fill(new RectangleF(PointF.Empty, Size), Color.FromArgb(14, 8, 13));
            for (int i = 0; i < GlassIcons.Count; i++)
            {
                float x = Pad + (i % Columns) * Cell, y = Pad + (i / Columns) * Row;
                string name = GlassIcons.Sample(g, i, new RectangleF(x + 15, y, 32, 32), new RectangleF(x + 65, y, 32, 32));
                g.Text(name, label, ink, new RectangleF(x, y + 36, Cell, label.Line), GlassAlign.Center, 1, false);
            }

            RectangleF tile = new RectangleF(Pad, TileTop, 102, 92);
            g.Fill(tile, tileBase, tile);
            g.Fill(tile, tileHatch, tile);
            g.Inset(tile, Color.FromArgb(77, 255, 95, 88), 1);
            GlassIcons.Glow(g, tile, GlassHue.Cyan, .5f);
            GlassIcons.Rich(g, "computer", new RectangleF(tile.X + (tile.Width - 38) / 2, tile.Y + 17, 38, 38), GlassHue.Cyan, .8f);
            g.Text("Her computer", tileName, ink, new RectangleF(tile.X, tile.Bottom - 19, tile.Width, tileName.Line), GlassAlign.Center, 1, false);
        }
    }
}
