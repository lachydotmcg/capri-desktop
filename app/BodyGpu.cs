using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace CapriDesktop
{
    // Her body drawn by the graphics card: her strips go up once as textures, and a frame is a quad a layer, scaled,
    // turned, lifted and mirrored there, so her CPU only says where. COM through its vtables, as ClearFrame does.
    internal sealed class BodyGpu : IDisposable
    {
        private IntPtr device, context, vertex, pixel, constants, sampler, blend, raster;
        private IntPtr target, targetView, staging;
        private int wide, high;
        private readonly Dictionary<Bitmap, IntPtr[]> textures = new Dictionary<Bitmap, IntPtr[]>();

        // For the checks: acts as a PC whose Direct3D won't start.
        internal static bool Refused;

        private const string Shader =
            "cbuffer Quad : register(b0) { float4 pos[4]; float4 uv[4]; float4 tint; };\n" +
            "struct V { float4 p : SV_Position; float2 t : TEXCOORD0; };\n" +
            "V vs(uint id : SV_VertexID) { V o; o.p = float4(pos[id].xy, 0, 1); o.t = uv[id].xy; return o; }\n" +
            "Texture2D art : register(t0); SamplerState smp : register(s0);\n" +
            "float4 ps(V i) : SV_Target { return art.Sample(smp, i.t) * tint.a; }\n";

        internal BodyGpu()
        {
            if (Refused) throw new ExternalException("Direct3D failed", unchecked((int)0x887A0004));
            int level;
            Check(D3D11CreateDevice(IntPtr.Zero, Hardware, IntPtr.Zero, BgraSupport, IntPtr.Zero, 0, SdkVersion, out device, out level, out context));
            IntPtr code = Compile("vs", "vs_4_0"), pcode = Compile("ps", "ps_4_0");
            try
            {
                Check(Method<CreateVertexShaderFn>(device, 12)(device, BlobData(code), BlobSize(code), IntPtr.Zero, out vertex));
                Check(Method<CreatePixelShaderFn>(device, 15)(device, BlobData(pcode), BlobSize(pcode), IntPtr.Zero, out pixel));
            }
            finally { Marshal.Release(code); Marshal.Release(pcode); }
            BufferDesc buffer = new BufferDesc { ByteWidth = 144, Usage = Dynamic, BindFlags = BindConstant, CpuAccess = CpuWrite };
            Check(Method<CreateBufferFn>(device, 3)(device, ref buffer, IntPtr.Zero, out constants));
            SamplerDesc sample = new SamplerDesc { Filter = Linear, AddressU = Clamp, AddressV = Clamp, AddressW = Clamp, MaxAnisotropy = 1, Comparison = Never, MaxLod = float.MaxValue };
            Check(Method<CreateSamplerFn>(device, 23)(device, ref sample, out sampler));
            // Her strips are premultiplied, so a layer goes over what is under it as one, its edges faded by its alpha.
            BlendDesc mix = new BlendDesc { Target0 = new TargetBlend { Enable = 1, Source = One, Dest = InverseSourceAlpha, Op = Add, SourceAlpha = One, DestAlpha = InverseSourceAlpha, OpAlpha = Add, Mask = 0x0F } };
            Check(Method<CreateBlendFn>(device, 20)(device, ref mix, out blend));
            RasterDesc solid = new RasterDesc { Fill = 3, Cull = 1, DepthClip = 1 };
            Check(Method<CreateRasterFn>(device, 22)(device, ref solid, out raster));
        }

        // Her canvas: the size she is drawn at; made again when it changes.
        internal void Canvas(int width, int height)
        {
            if (target != IntPtr.Zero && width == wide && height == high) return;
            Release(ref staging);
            Release(ref targetView);
            Release(ref target);
            TexDesc desc = new TexDesc { Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Default, BindFlags = BindRenderTarget };
            Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out target));
            Check(Method<CreateTargetViewFn>(device, 9)(device, target, IntPtr.Zero, out targetView));
            wide = width;
            high = height;
        }

        internal void Clear()
        {
            float[] none = new float[4];
            Method<ClearTargetFn>(context, 50)(context, targetView, none);
        }

        // One cell of a strip into its box: target is centred on her canvas as CellCache's is, turned by angle degrees
        // about the canvas middle, lifted by lift pixels and mirrored when she faces left.
        internal void Cell(Bitmap strip, int cell, int width, RectangleF box, bool flip, float angle, float lift, float opacity) { Cell(strip, cell, width, box, flip, angle, lift, opacity, true); }

        // flipped: the strip is her flipped one, as her body's is facing left; her mouth's isn't, and is only mirrored.
        internal void Cell(Bitmap strip, int cell, int width, RectangleF box, bool flip, float angle, float lift, float opacity, bool flipped)
        {
            IntPtr view = Texture(strip);
            // Where her CPU sampler (the frames this draws instead) puts her pixel centres: half a pixel on, the other way
            // when mirrored, as measured against it (SmokeBodyGpu).
            float cx = wide / 2f + (flip ? -0.5f : 0.5f), cy = high / 2f + 0.5f;
            float left = flip ? -box.Right : box.Left, right = flip ? -box.Left : box.Right;
            PointF[] corners = { new PointF(left, box.Top), new PointF(right, box.Top), new PointF(left, box.Bottom), new PointF(right, box.Bottom) };
            double turn = angle * Math.PI / 180, cos = Math.Cos(turn), sin = Math.Sin(turn);
            float u0 = (float)cell * width / strip.Width, u1 = (float)(cell + 1) * width / strip.Width;
            // Facing left: her flipped strip, its cell read right to left as the mirrored box runs.
            if (flip && flipped) { float swap = u0; u0 = u1; u1 = swap; }
            float[] quad = new float[36];
            float[] us = { u0, u1, u0, u1 }, vs = { 0, 0, 1, 1 };
            for (int i = 0; i < 4; i++)
            {
                double x = corners[i].X * cos - corners[i].Y * sin, y = corners[i].X * sin + corners[i].Y * cos + lift;
                quad[i * 4] = (float)((cx + x) / wide * 2 - 1);
                quad[i * 4 + 1] = (float)(1 - (cy + y) / high * 2);
                quad[16 + i * 4] = us[i];
                quad[16 + i * 4 + 1] = vs[i];
            }
            quad[35] = opacity;
            Mapped mapped;
            Check(Method<MapFn>(context, 14)(context, constants, 0, WriteDiscard, 0, out mapped));
            Marshal.Copy(quad, 0, mapped.Data, quad.Length);
            Method<UnmapFn>(context, 15)(context, constants, 0);

            IntPtr[] one = { targetView };
            Method<SetTargetsFn>(context, 33)(context, 1, one, IntPtr.Zero);
            Viewport port = new Viewport { Width = wide, Height = high, MaxDepth = 1 };
            Method<SetViewportsFn>(context, 44)(context, 1, ref port);
            Method<SetTopologyFn>(context, 24)(context, TriangleStrip);
            Method<SetInputLayoutFn>(context, 17)(context, IntPtr.Zero);
            Method<SetShaderFn>(context, 11)(context, vertex, IntPtr.Zero, 0);
            Method<SetShaderFn>(context, 9)(context, pixel, IntPtr.Zero, 0);
            IntPtr[] buffers = { constants }, views = { view }, samplers = { sampler };
            Method<SetBuffersFn>(context, 7)(context, 0, 1, buffers);
            Method<SetBuffersFn>(context, 16)(context, 0, 1, buffers);
            Method<SetBuffersFn>(context, 8)(context, 0, 1, views);
            Method<SetBuffersFn>(context, 10)(context, 0, 1, samplers);
            Method<SetBlendFn>(context, 35)(context, blend, new float[4], 0xFFFFFFFF);
            Method<SetRasterFn>(context, 43)(context, raster);
            Method<DrawFn>(context, 13)(context, 4, 0);
        }

        // For the checks: the canvas read back, premultiplied as her CPU frames are.
        internal Bitmap Read()
        {
            if (staging == IntPtr.Zero)
            {
                TexDesc desc = new TexDesc { Width = (uint)wide, Height = (uint)high, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Staging, CpuAccess = CpuRead };
                Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            }
            Method<CopyFn>(context, 47)(context, staging, target);
            Mapped mapped;
            Check(Method<MapFn>(context, 14)(context, staging, 0, MapRead, 0, out mapped));
            Bitmap made = new Bitmap(wide, high, PixelFormat.Format32bppPArgb);
            try
            {
                BitmapData bits = made.LockBits(new Rectangle(0, 0, wide, high), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                byte[] row = new byte[wide * 4];
                for (int y = 0; y < high; y++)
                {
                    Marshal.Copy(new IntPtr(mapped.Data.ToInt64() + (long)y * mapped.RowPitch), row, 0, row.Length);
                    Marshal.Copy(row, 0, new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row.Length);
                }
                made.UnlockBits(bits);
            }
            finally { Method<UnmapFn>(context, 15)(context, staging, 0); }
            return made;
        }

        // The canvas copied straight into her frame's memory (premultiplied, four bytes a pixel, rows stride apart).
        internal void ReadInto(IntPtr pixels, int stride)
        {
            if (staging == IntPtr.Zero)
            {
                TexDesc desc = new TexDesc { Width = (uint)wide, Height = (uint)high, MipLevels = 1, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Staging, CpuAccess = CpuRead };
                Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out staging));
            }
            Method<CopyFn>(context, 47)(context, staging, target);
            Mapped mapped;
            Check(Method<MapFn>(context, 14)(context, staging, 0, MapRead, 0, out mapped));
            try
            {
                for (int y = 0; y < high; y++)
                    MoveMemory(new IntPtr(pixels.ToInt64() + (long)y * stride), new IntPtr(mapped.Data.ToInt64() + (long)y * mapped.RowPitch), new UIntPtr((uint)(wide * 4)));
            }
            finally { Method<UnmapFn>(context, 15)(context, staging, 0); }
        }

        // Her art changed: the strips on the card go, made again as they are drawn.
        internal void Forget()
        {
            foreach (IntPtr[] kept in textures.Values) { Marshal.Release(kept[1]); Marshal.Release(kept[0]); }
            textures.Clear();
        }

        // A strip uploaded once, kept while it lives.
        private IntPtr Texture(Bitmap strip)
        {
            IntPtr[] kept;
            if (textures.TryGetValue(strip, out kept)) return kept[1];
            using (Bitmap premultiplied = strip.PixelFormat == PixelFormat.Format32bppPArgb ? null : strip.Clone(new Rectangle(Point.Empty, strip.Size), PixelFormat.Format32bppPArgb))
            {
                Bitmap source = premultiplied ?? strip;
                BitmapData bits = source.LockBits(new Rectangle(Point.Empty, source.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    // With its smaller copies made on the card, so drawn small she is averaged as her CPU drawing is, not
                    // sampled to flicker at her finest edges.
                    TexDesc desc = new TexDesc { Width = (uint)source.Width, Height = (uint)source.Height, MipLevels = 0, ArraySize = 1, Format = Bgra, SampleCount = 1, Usage = Default, BindFlags = BindShaderResource | BindRenderTarget, MiscFlags = GenerateMipsFlag };
                    IntPtr texture, view;
                    Check(Method<CreateTextureFn>(device, 5)(device, ref desc, IntPtr.Zero, out texture));
                    Method<UpdateFn>(context, 48)(context, texture, 0, IntPtr.Zero, bits.Scan0, (uint)bits.Stride, 0);
                    Check(Method<CreateViewFn>(device, 7)(device, texture, IntPtr.Zero, out view));
                    Method<GenerateMipsFn>(context, 54)(context, view);
                    textures[strip] = new[] { texture, view };
                    return view;
                }
                finally { source.UnlockBits(bits); }
            }
        }

        public void Dispose()
        {
            foreach (IntPtr[] kept in textures.Values) { Marshal.Release(kept[1]); Marshal.Release(kept[0]); }
            textures.Clear();
            Release(ref staging);
            Release(ref targetView);
            Release(ref target);
            Release(ref raster);
            Release(ref blend);
            Release(ref sampler);
            Release(ref constants);
            Release(ref pixel);
            Release(ref vertex);
            Release(ref context);
            Release(ref device);
        }

        private static IntPtr Compile(string entry, string profile)
        {
            byte[] text = Encoding.ASCII.GetBytes(Shader);
            IntPtr code, errors;
            int result = D3DCompile(text, (UIntPtr)text.Length, "body", IntPtr.Zero, IntPtr.Zero, entry, profile, 0, 0, out code, out errors);
            if (result < 0)
            {
                string said = errors == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(BlobData(errors));
                if (errors != IntPtr.Zero) Marshal.Release(errors);
                throw new ExternalException("Her body shader didn't compile: " + said, result);
            }
            if (errors != IntPtr.Zero) Marshal.Release(errors);
            return code;
        }

        private static IntPtr BlobData(IntPtr blob) { return Method<BlobPointerFn>(blob, 3)(blob); }
        private static UIntPtr BlobSize(IntPtr blob) { return Method<BlobSizeFn>(blob, 4)(blob); }

        private static void Release(ref IntPtr value) { if (value != IntPtr.Zero) { Marshal.Release(value); value = IntPtr.Zero; } }

        private static void Check(int result) { if (result < 0) throw new ExternalException("Direct3D failed", result); }

        private static T Method<T>(IntPtr instance, int slot) where T : class
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size), typeof(T));
        }

        private const uint Bgra = 87, BgraSupport = 0x20, SdkVersion = 7, Default = 0, Dynamic = 2, Staging = 3;
        private const uint BindConstant = 0x4, BindShaderResource = 0x8, BindRenderTarget = 0x20, CpuWrite = 0x10000, CpuRead = 0x20000;
        private const uint GenerateMipsFlag = 0x1;
        private const int Hardware = 1, MapRead = 1, WriteDiscard = 4, TriangleStrip = 5;
        private const int Linear = 0x15, Clamp = 3, Never = 1, One = 2, InverseSourceAlpha = 6, Add = 1;

        [StructLayout(LayoutKind.Sequential)] private struct TexDesc { public uint Width, Height, MipLevels, ArraySize, Format, SampleCount, SampleQuality, Usage, BindFlags, CpuAccess, MiscFlags; }
        [StructLayout(LayoutKind.Sequential)] private struct BufferDesc { public uint ByteWidth, Usage, BindFlags, CpuAccess, MiscFlags, Stride; }
        [StructLayout(LayoutKind.Sequential)] private struct SubresourceData { public IntPtr Memory; public uint Pitch, SlicePitch; }
        [StructLayout(LayoutKind.Sequential)] private struct Mapped { public IntPtr Data; public uint RowPitch, DepthPitch; }
        [StructLayout(LayoutKind.Sequential)] private struct Viewport { public float X, Y, Width, Height, MinDepth, MaxDepth; }
        [StructLayout(LayoutKind.Sequential)]
        private struct SamplerDesc
        {
            public int Filter, AddressU, AddressV, AddressW;
            public float LodBias;
            public uint MaxAnisotropy;
            public int Comparison;
            public float Border0, Border1, Border2, Border3, MinLod, MaxLod;
        }
        [StructLayout(LayoutKind.Sequential)] private struct TargetBlend { public int Enable, Source, Dest, Op, SourceAlpha, DestAlpha, OpAlpha, Mask; }
        [StructLayout(LayoutKind.Sequential)]
        private struct BlendDesc
        {
            public int AlphaToCoverage, Independent;
            public TargetBlend Target0, Target1, Target2, Target3, Target4, Target5, Target6, Target7;
        }
        [StructLayout(LayoutKind.Sequential)] private struct RasterDesc { public int Fill, Cull, FrontCcw, DepthBias; public float BiasClamp, SlopeBias; public int DepthClip, Scissor, Multisample, LineAa; }

        private delegate IntPtr BlobPointerFn(IntPtr self);
        private delegate UIntPtr BlobSizeFn(IntPtr self);
        private delegate int CreateVertexShaderFn(IntPtr self, IntPtr code, UIntPtr size, IntPtr linkage, out IntPtr shader);
        private delegate int CreatePixelShaderFn(IntPtr self, IntPtr code, UIntPtr size, IntPtr linkage, out IntPtr shader);
        private delegate int CreateBufferFn(IntPtr self, ref BufferDesc desc, IntPtr initial, out IntPtr buffer);
        private delegate int CreateTextureFn(IntPtr self, ref TexDesc desc, IntPtr initial, out IntPtr texture);
        private delegate int CreateTextureDataFn(IntPtr self, ref TexDesc desc, ref SubresourceData initial, out IntPtr texture);
        private delegate int CreateViewFn(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr view);
        private delegate int CreateTargetViewFn(IntPtr self, IntPtr resource, IntPtr desc, out IntPtr view);
        private delegate int CreateSamplerFn(IntPtr self, ref SamplerDesc desc, out IntPtr state);
        private delegate int CreateBlendFn(IntPtr self, ref BlendDesc desc, out IntPtr state);
        private delegate int CreateRasterFn(IntPtr self, ref RasterDesc desc, out IntPtr state);
        private delegate void ClearTargetFn(IntPtr self, IntPtr view, float[] colour);
        private delegate int MapFn(IntPtr self, IntPtr resource, uint sub, int type, uint flags, out Mapped mapped);
        private delegate void UnmapFn(IntPtr self, IntPtr resource, uint sub);
        private delegate void SetTargetsFn(IntPtr self, uint count, IntPtr[] views, IntPtr depth);
        private delegate void SetViewportsFn(IntPtr self, uint count, ref Viewport port);
        private delegate void SetTopologyFn(IntPtr self, int topology);
        private delegate void SetInputLayoutFn(IntPtr self, IntPtr layout);
        private delegate void SetShaderFn(IntPtr self, IntPtr shader, IntPtr classes, uint count);
        private delegate void SetBuffersFn(IntPtr self, uint start, uint count, IntPtr[] items);
        private delegate void SetBlendFn(IntPtr self, IntPtr state, float[] factor, uint mask);
        private delegate void SetRasterFn(IntPtr self, IntPtr state);
        private delegate void DrawFn(IntPtr self, uint count, uint start);
        private delegate void CopyFn(IntPtr self, IntPtr target, IntPtr source);
        private delegate void UpdateFn(IntPtr self, IntPtr target, uint sub, IntPtr box, IntPtr data, uint rowPitch, uint depthPitch);
        private delegate void GenerateMipsFn(IntPtr self, IntPtr view);

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void MoveMemory(IntPtr target, IntPtr source, UIntPtr count);

        [DllImport("d3d11.dll")]
        private static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr software, uint flags, IntPtr levels, uint levelCount, uint sdk, out IntPtr device, out int level, out IntPtr context);

        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        private static extern int D3DCompile(byte[] source, UIntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint flags1, uint flags2, out IntPtr code, out IntPtr errors);
    }
}

namespace CapriDesktop
{
    internal sealed partial class Companion
    {
        // Her body drawn by the graphics card matches her CPU sampler, upright and turned, facing either way: under 2 levels
        // a pixel on average and at most 4% of her far off (bicubic against the card's filter at her finest edges).
        private void SmokeBodyGpu(System.Collections.Generic.List<string> checks, string output)
        {
            BodyGpu gpu;
            try { gpu = new BodyGpu(); }
            catch (Exception error) { checks.Add("LIMIT her body on the graphics card: Direct3D wouldn't start here (" + error.Message + ")"); return; }
            using (gpu)
            {
                Clip shown = idle;
                Bitmap art = shown.Strip;
                int width = art.Width / shown.Count;
                float tall = preferences.Size * shown.Height, wide = tall * width / art.Height;
                RectangleF box = new RectangleF(-wide / 2f + shown.ShiftX * preferences.Size, -tall / 2f + shown.ShiftY * preferences.Size, wide, tall);
                Size canvas = Size;
                List<string> said = new List<string>(), wrong = new List<string>();
                // The frames it draws instead of her CPU drawing: turned a little or lifted by part of a pixel (her breathing
                // and sway), and turned further (a lean, a drag), each facing either way.
                float[][] looks = { new[] { 0.6f, 0.4f }, new[] { -0.8f, 1.3f }, new[] { 6f, 0.5f } };
                gpu.Canvas(canvas.Width, canvas.Height);
                foreach (float[] look in looks)
                    foreach (bool flip in new[] { false, true })
                    {
                        Bitmap strip = (flip ? shown.Flipped : null) ?? art;
                        using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                        using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                        {
                            cpuSurface.ClearBody();
                            bodySampler.Copy(cpuSurface, strip, 0, width, box, new PointF(canvas.Width / 2f, canvas.Height / 2f), look[0], look[1], flip);
                            gpu.Clear();
                            gpu.Cell(strip, 0, width, box, flip, look[0], look[1], 1);
                            gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                            long sum = 0, far = 0, solid = 0;
                            for (int y = 0; y < canvas.Height; y += 2)
                                for (int x = 0; x < canvas.Width; x += 2)
                                {
                                    int a = cpuSurface.Image.GetPixel(x, y).A, b = gpuSurface.Image.GetPixel(x, y).A;
                                    sum += Math.Abs(a - b);
                                    if (Math.Abs(a - b) > 96) far++;
                                    if (a > 128) solid++;
                                }
                            long looked = (long)((canvas.Width + 1) / 2) * ((canvas.Height + 1) / 2);
                            double mean = (double)sum / looked, farShare = solid == 0 ? 1 : (double)far / solid;
                            said.Add(look[0] + " deg " + look[1] + " px " + (flip ? "facing left" : "facing right") + ": mean " + mean.ToString("0.00") + ", far off " + (farShare * 100).ToString("0.0") + "%");
                            if (solid == 0 || mean > 2 || farShare > 0.04) wrong.Add(said[said.Count - 1]);
                        }
                    }
                // Talking: her body and a mouth cell over it, against the same two drawn in Draw's transform.
                Bitmap lips = (idle.Old ? mouth : idleMouth).Strip;
                foreach (bool flip in new[] { false, true })
                {
                    Bitmap strip = (flip ? shown.Flipped : null) ?? art;
                    using (Native.Surface cpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    using (Native.Surface gpuSurface = new Native.Surface(canvas.Width, canvas.Height))
                    {
                        cpuSurface.ClearBody();
                        using (Graphics paint = Graphics.FromImage(cpuSurface.Image))
                        {
                            paint.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
                            paint.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                            paint.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            paint.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                            paint.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                            paint.TranslateTransform(canvas.Width / 2f, canvas.Height / 2f + 0.6f);
                            paint.RotateTransform(-0.5f);
                            if (flip) paint.ScaleTransform(-1, 1);
                            paint.DrawImage(strip, box, new RectangleF(0, 0, width, strip.Height), GraphicsUnit.Pixel);
                            paint.DrawImage(lips, box, new RectangleF(2 * width, 0, width, lips.Height), GraphicsUnit.Pixel);
                        }
                        gpu.Clear();
                        gpu.Cell(strip, 0, width, box, flip, -0.5f, 0.6f, 1);
                        gpu.Cell(lips, 2, width, box, flip, -0.5f, 0.6f, 1, false);
                        gpu.ReadInto(gpuSurface.Pixels, canvas.Width * 4);
                        long sum = 0, far = 0, solid = 0;
                        for (int y = 0; y < canvas.Height; y += 2)
                            for (int x = 0; x < canvas.Width; x += 2)
                            {
                                Color a = cpuSurface.Image.GetPixel(x, y), b = gpuSurface.Image.GetPixel(x, y);
                                int d = (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) + Math.Abs(a.A - b.A)) / 4;
                                sum += d;
                                if (d > 96) far++;
                                if (a.A > 128) solid++;
                            }
                        long looked = (long)((canvas.Width + 1) / 2) * ((canvas.Height + 1) / 2);
                        double mean = (double)sum / looked, farShare = solid == 0 ? 1 : (double)far / solid;
                        said.Add("talking " + (flip ? "facing left" : "facing right") + ": mean " + mean.ToString("0.00") + ", far off " + (farShare * 100).ToString("0.0") + "%");
                        if (solid == 0 || mean > 2 || farShare > 0.04) wrong.Add(said[said.Count - 1]);
                    }
                }
                double each;
                using (Native.Surface into = new Native.Surface(canvas.Width, canvas.Height))
                {
                    System.Diagnostics.Stopwatch timed = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < 100; i++) { gpu.Clear(); gpu.Cell(art, i % shown.Count, width, box, false, i % 7, i % 3, 1); gpu.ReadInto(into.Pixels, canvas.Width * 4); }
                    each = timed.Elapsed.TotalMilliseconds / 100;
                }
                if (wrong.Count > 0) throw new Exception("Her body on the graphics card didn't match her CPU drawing: " + string.Join("; ", wrong.ToArray()));
                checks.Add("PASS her body on the graphics card matches her CPU drawing (" + string.Join("; ", said.ToArray()) + "), and a frame drawn there and copied into hers takes " + each.ToString("0.000") + " ms");
            }
        }
    }
}
