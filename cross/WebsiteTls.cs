using System.IO;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace CapriDesktop
{
    internal sealed class WebsiteTls : SslStream
    {
        internal WebsiteTls(Stream wire, string host) : this(wire, host, null) { }

        internal WebsiteTls(Stream wire, string host, X509Certificate2Collection roots) : base(wire)
        {
            var chain = new X509ChainPolicy
            {
                DisableCertificateDownloads = true,
                RevocationMode = X509RevocationMode.NoCheck
            };
            if (roots != null)
            {
                chain.TrustMode = X509ChainTrustMode.CustomRootTrust;
                chain.CustomTrustStore.AddRange(roots);
            }
            try
            {
                AuthenticateAsClient(new SslClientAuthenticationOptions
                {
                    TargetHost = host,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    CertificateChainPolicy = chain
                });
            }
            catch
            {
                Dispose();
                throw;
            }
        }
    }
}
