using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Authentication;

namespace CapriDesktop
{
    internal sealed class WebsiteTls : Stream
    {
        private const int Token = 2, Empty = 0, Data = 1, Extra = 5, Trailer = 6, Header = 7;
        private const int Continue = 0x00090312, Closed = 0x00090317, Renegotiate = 0x00090321, Incomplete = unchecked((int)0x80090318);
        private const int Replay = 4, Sequence = 8, Confidential = 16, Allocate = 0x100, StreamContext = 0x8000, ManualValidation = 0x80000;
        private const int Requirements = Replay | Sequence | Confidential | Allocate | StreamContext | ManualValidation;
        private const int Tls12 = 0x800, Tls13 = 0x2000, StrongCrypto = 0x400000, ManualCredentials = 8, NoClientCertificates = 16;
        private readonly Stream wire;
        private readonly string name;
        private readonly byte[] pending = new byte[128 * 1024];
        private Handle credentials, context;
        private bool hasCredentials, hasContext, ended;
        private int held, used;
        private byte[] ready = new byte[0];
        private Sizes sizes;

        internal WebsiteTls(Stream wire, string name) : this(wire, name, delegate(IntPtr certificate, string host) { CheckCertificate(certificate, host, IntPtr.Zero); }) { }

        internal WebsiteTls(Stream wire, string name, Action<IntPtr, string> verify)
        {
            this.wire = wire;
            this.name = name;
            Credentials options = new Credentials { Version = 4, Protocols = Tls12 | Tls13, Flags = StrongCrypto | ManualCredentials | NoClientCertificates };
            long expires;
            try
            {
                int status = AcquireCredentialsHandle(null, "Microsoft Unified Security Protocol Provider", 2, IntPtr.Zero, ref options, IntPtr.Zero, IntPtr.Zero, out credentials, out expires);
                if (status != 0)
                {
                    options.Protocols = Tls12;
                    status = AcquireCredentialsHandle(null, "Microsoft Unified Security Protocol Provider", 2, IntPtr.Zero, ref options, IntPtr.Zero, IntPtr.Zero, out credentials, out expires);
                }
                Good(status);
                hasCredentials = true;
                Handshake(true);
                Peer(verify);
                Good(QueryStream(ref context, 4, out sizes));
                if (sizes.Message <= 0 || sizes.Message > 32768 || sizes.Header < 0 || sizes.Trailer < 0 || sizes.Header + sizes.Trailer > 4096)
                    throw new AuthenticationException("Schannel reported invalid record sizes.");
            }
            catch { Dispose(); throw; }
        }

        private void Handshake(bool first)
        {
            while (true)
            {
                if (!first && held == 0 && !Fill()) throw new AuthenticationException("The page closed its HTTPS handshake.");
                using (Buffers input = new Buffers(pending, 2))
                using (Buffers output = new Buffers(null, 1))
                {
                    input.Set(0, Token, 0, held);
                    output.Set(0, Token);
                    long expires;
                    int attrs;
                    Handle next;
                    int status = first
                        ? InitializeFirst(ref credentials, IntPtr.Zero, name, Requirements, 0, 0, IntPtr.Zero, 0, out next, ref output.Descriptor, out attrs, out expires)
                        : InitializeNext(ref credentials, ref context, name, Requirements, 0, 0, ref input.Descriptor, 0, out next, ref output.Descriptor, out attrs, out expires);
                    if (next.Low != IntPtr.Zero || next.High != IntPtr.Zero) { context = next; hasContext = true; }
                    Buffer token = output.Get(0);
                    if (token.Pointer != IntPtr.Zero)
                    {
                        try
                        {
                            if (token.Length > pending.Length || token.Length < 0) throw new AuthenticationException("Schannel returned a handshake that was too large.");
                            byte[] sent = new byte[token.Length];
                            Marshal.Copy(token.Pointer, sent, 0, sent.Length);
                            wire.Write(sent, 0, sent.Length);
                        }
                        finally { FreeContextBuffer(token.Pointer); }
                    }
                    if (status == Incomplete)
                    {
                        if (!Fill()) throw new AuthenticationException("The page closed its HTTPS handshake.");
                    }
                    else
                    {
                        Buffer extra = input.Get(1);
                        Keep(extra.Type == Extra ? extra.Length : 0);
                        if (status == 0) return;
                        if (status != Continue) Good(status);
                    }
                    first = false;
                }
            }
        }

        private void Peer(Action<IntPtr, string> verify)
        {
            IntPtr certificate;
            Good(QueryPeer(ref context, 0x53, out certificate));
            if (certificate == IntPtr.Zero) throw new AuthenticationException("The page did not send a certificate.");
            try { verify(certificate, name); }
            finally { CertFreeCertificateContext(certificate); }
        }

        internal static void CheckCertificate(IntPtr certificate, string name, IntPtr engine)
        {
            const int cacheOnly = 4, noAutoRoot = 0x100, noIssuerFetch = 0x2000;
            Certificate leaf = (Certificate)Marshal.PtrToStructure(certificate, typeof(Certificate));
            IntPtr oid = Marshal.StringToHGlobalAnsi("1.3.6.1.5.5.7.3.1"), usage = Marshal.AllocHGlobal(IntPtr.Size);
            IntPtr label = Marshal.StringToHGlobalUni(name), policy = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SslPolicy)));
            IntPtr chain = IntPtr.Zero;
            try
            {
                Marshal.WriteIntPtr(usage, oid);
                ChainOptions options = new ChainOptions { Size = Marshal.SizeOf(typeof(ChainOptions)), Usage = new UsageMatch { Usage = new Usage { Count = 1, Identifiers = usage } } };
                if (!CertGetCertificateChain(engine, certificate, IntPtr.Zero, leaf.Store, ref options, cacheOnly | noAutoRoot | noIssuerFetch, IntPtr.Zero, out chain))
                    throw new AuthenticationException("Couldn't build the page’s certificate chain from Windows and its supplied certificates.");
                Marshal.StructureToPtr(new SslPolicy { Size = Marshal.SizeOf(typeof(SslPolicy)), Auth = 2, Name = label }, policy, false);
                PolicyOptions check = new PolicyOptions { Size = Marshal.SizeOf(typeof(PolicyOptions)), Extra = policy };
                PolicyStatus result = new PolicyStatus { Size = Marshal.SizeOf(typeof(PolicyStatus)) };
                if (!CertVerifyCertificateChainPolicy(new IntPtr(4), chain, ref check, ref result) || result.Error != 0)
                    throw new AuthenticationException("Windows could not verify the page’s certificate or address.");
            }
            finally
            {
                if (chain != IntPtr.Zero) CertFreeCertificateChain(chain);
                Marshal.FreeHGlobal(policy);
                Marshal.FreeHGlobal(label);
                Marshal.FreeHGlobal(usage);
                Marshal.FreeHGlobal(oid);
            }
        }

        private bool Fill()
        {
            if (held == pending.Length) throw new IOException("The HTTPS record was too large.");
            int read = wire.Read(pending, held, pending.Length - held);
            if (read == 0) return false;
            held += read;
            return true;
        }

        private void Keep(int extra)
        {
            if (extra < 0 || extra > held) throw new IOException("Schannel returned an invalid HTTPS record.");
            if (extra > 0) System.Buffer.BlockCopy(pending, held - extra, pending, 0, extra);
            held = extra;
        }

        private bool Unwrap()
        {
            while (true)
            {
                if (ended || held == 0 && !Fill()) return false;
                int status, extra = 0;
                using (Buffers inputs = new Buffers(pending, 4))
                {
                    inputs.Set(0, Data, 0, held);
                    status = DecryptMessage(ref context, ref inputs.Descriptor, 0, IntPtr.Zero);
                    if (status == Closed) { ended = true; return false; }
                    if (status == Incomplete) { if (!Fill()) return false; continue; }
                    if (status != Renegotiate) Good(status);
                    for (int i = 0; i < 4; i++)
                    {
                        Buffer part = inputs.Get(i);
                        if (part.Type == Extra) extra = part.Length;
                        if (part.Type == Data && part.Length > 0 && part.Length <= 32768)
                        {
                            ready = new byte[part.Length];
                            used = 0;
                            Marshal.Copy(part.Pointer, ready, 0, ready.Length);
                        }
                    }
                }
                Keep(extra);
                if (status == Renegotiate)
                {
                    Handshake(false);
                    Peer(delegate(IntPtr certificate, string host) { CheckCertificate(certificate, host, IntPtr.Zero); });
                }
                if (used < ready.Length) return true;
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0 || used >= ready.Length && !Unwrap()) return 0;
            int read = Math.Min(count, ready.Length - used);
            System.Buffer.BlockCopy(ready, used, buffer, offset, read);
            used += read;
            return read;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            while (count > 0)
            {
                int length = Math.Min(sizes.Message, count);
                byte[] record = new byte[sizes.Header + length + sizes.Trailer];
                System.Buffer.BlockCopy(buffer, offset, record, sizes.Header, length);
                using (Buffers parts = new Buffers(record, 4))
                {
                    parts.Set(0, Header, 0, sizes.Header);
                    parts.Set(1, Data, sizes.Header, length);
                    parts.Set(2, Trailer, sizes.Header + length, sizes.Trailer);
                    Good(EncryptMessage(ref context, 0, ref parts.Descriptor, 0));
                    wire.Write(record, 0, parts.Get(0).Length + parts.Get(1).Length + parts.Get(2).Length);
                }
                offset += length;
                count -= length;
            }
        }

        private static void Good(int status)
        {
            if (status != 0) throw new AuthenticationException("Schannel returned 0x" + status.ToString("X8") + ".");
        }

        public override void Flush() { wire.Flush(); }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override void SetLength(long length) { throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }

        protected override void Dispose(bool disposing)
        {
            if (hasContext) { hasContext = false; DeleteSecurityContext(ref context); }
            if (hasCredentials) { hasCredentials = false; FreeCredentialsHandle(ref credentials); }
            base.Dispose(disposing);
        }

        private sealed class Buffers : IDisposable
        {
            private static readonly int Width = Marshal.SizeOf(typeof(Buffer));
            private GCHandle pinned;
            internal BufferDescriptor Descriptor;

            internal Buffers(byte[] bytes, int count)
            {
                Descriptor = new BufferDescriptor { Count = count, Items = Marshal.AllocHGlobal(count * Width) };
                if (bytes != null) pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                for (int i = 0; i < count; i++) Set(i, Empty);
            }

            internal void Set(int index, int type, int offset = 0, int length = 0)
            {
                IntPtr data = pinned.IsAllocated ? IntPtr.Add(pinned.AddrOfPinnedObject(), offset) : IntPtr.Zero;
                Marshal.StructureToPtr(new Buffer { Type = type, Length = length, Pointer = data }, IntPtr.Add(Descriptor.Items, index * Width), false);
            }

            internal Buffer Get(int index) { return (Buffer)Marshal.PtrToStructure(IntPtr.Add(Descriptor.Items, index * Width), typeof(Buffer)); }

            public void Dispose()
            {
                if (pinned.IsAllocated) pinned.Free();
                Marshal.FreeHGlobal(Descriptor.Items);
            }
        }

        [StructLayout(LayoutKind.Sequential)] private struct Handle { internal IntPtr Low, High; }
        [StructLayout(LayoutKind.Sequential)] private struct Buffer { internal int Length, Type; internal IntPtr Pointer; }
        [StructLayout(LayoutKind.Sequential)] private struct BufferDescriptor { internal int Version, Count; internal IntPtr Items; }
        [StructLayout(LayoutKind.Sequential)] private struct Sizes { internal int Header, Trailer, Message, Buffers, Block; }
        [StructLayout(LayoutKind.Sequential)] private struct Certificate { internal int Encoding; internal IntPtr Encoded; internal int Length; internal IntPtr Info, Store; }
        [StructLayout(LayoutKind.Sequential)] private struct Usage { internal int Count; internal IntPtr Identifiers; }
        [StructLayout(LayoutKind.Sequential)] private struct UsageMatch { internal int Type; internal Usage Usage; }
        [StructLayout(LayoutKind.Sequential)] private struct ChainOptions { internal int Size; internal UsageMatch Usage; }
        [StructLayout(LayoutKind.Sequential)] private struct SslPolicy { internal int Size, Auth, Checks; internal IntPtr Name; }
        [StructLayout(LayoutKind.Sequential)] private struct PolicyOptions { internal int Size, Flags; internal IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] private struct PolicyStatus { internal int Size, Error, Chain, Element; internal IntPtr Extra; }

        [StructLayout(LayoutKind.Sequential)] private struct Credentials
        {
            internal int Version, Count;
            internal IntPtr Certs, Store;
            internal int Mappers;
            internal IntPtr MapperList;
            internal int Algorithms;
            internal IntPtr AlgorithmList;
            internal int Protocols, Min, Max, Life, Flags, Format;
        }

        [DllImport("secur32.dll", EntryPoint = "AcquireCredentialsHandleW", CharSet = CharSet.Unicode)]
        private static extern int AcquireCredentialsHandle(string principal, string package, int use, IntPtr logon, ref Credentials options, IntPtr getKey, IntPtr argument, out Handle credentials, out long expiry);
        [DllImport("secur32.dll", EntryPoint = "InitializeSecurityContextW", CharSet = CharSet.Unicode)]
        private static extern int InitializeFirst(ref Handle credentials, IntPtr previous, string target, int requirements, int reserved, int format, IntPtr input, int reserved2, out Handle context, ref BufferDescriptor output, out int attributes, out long expiry);
        [DllImport("secur32.dll", EntryPoint = "InitializeSecurityContextW", CharSet = CharSet.Unicode)]
        private static extern int InitializeNext(ref Handle credentials, ref Handle previous, string target, int requirements, int reserved, int format, ref BufferDescriptor input, int reserved2, out Handle context, ref BufferDescriptor output, out int attributes, out long expiry);
        [DllImport("secur32.dll", EntryPoint = "QueryContextAttributesW")] private static extern int QueryStream(ref Handle context, int attr, out Sizes streamSizes);
        [DllImport("secur32.dll", EntryPoint = "QueryContextAttributesW")] private static extern int QueryPeer(ref Handle context, int attr, out IntPtr certificate);
        [DllImport("secur32.dll")] private static extern int EncryptMessage(ref Handle context, int quality, ref BufferDescriptor buffers, int sequence);
        [DllImport("secur32.dll")] private static extern int DecryptMessage(ref Handle context, ref BufferDescriptor buffers, int sequence, IntPtr quality);
        [DllImport("secur32.dll")] private static extern int DeleteSecurityContext(ref Handle context);
        [DllImport("secur32.dll")] private static extern int FreeCredentialsHandle(ref Handle credentials);
        [DllImport("secur32.dll")] private static extern int FreeContextBuffer(IntPtr buffer);
        [DllImport("crypt32.dll")] private static extern bool CertFreeCertificateContext(IntPtr certificate);
        [DllImport("crypt32.dll")] private static extern void CertFreeCertificateChain(IntPtr chain);
        [DllImport("crypt32.dll")] private static extern bool CertGetCertificateChain(IntPtr engine, IntPtr certificate, IntPtr time, IntPtr store, ref ChainOptions options, int flags, IntPtr reserved, out IntPtr chain);
        [DllImport("crypt32.dll")] private static extern bool CertVerifyCertificateChainPolicy(IntPtr policy, IntPtr chain, ref PolicyOptions options, ref PolicyStatus status);
    }
}
