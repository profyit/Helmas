using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushEndpointPolicy(IOptions<PushOptions> options, IPushAddressResolver resolver)
{
    public const int PointPrefixBytes = 1;
    public const int PublicKeyBytes = 65;
    public const int PrivateKeyBytes = 32;
    public const int AuthBytes = 16;
    public const byte UncompressedPoint = 4;
    private static readonly IPNetwork[] PrivateNetworks = [IPNetwork.Parse("0.0.0.0/8"), IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("100.64.0.0/10"), IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("169.254.0.0/16"), IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.0.0.0/24"), IPNetwork.Parse("192.0.2.0/24"), IPNetwork.Parse("192.168.0.0/16"), IPNetwork.Parse("198.18.0.0/15"),
        IPNetwork.Parse("198.51.100.0/24"), IPNetwork.Parse("203.0.113.0/24"), IPNetwork.Parse("224.0.0.0/3"),
        IPNetwork.Parse("2001:db8::/32"), IPNetwork.Parse("2001::/32"), IPNetwork.Parse("2002::/16")];
    private static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");
    public bool ValidUri(string endpoint) => endpoint.Length <= StorageLimits.PushEndpoint && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && ValidAuthority(uri) && AllowedProvider(uri);

    private static bool ValidAuthority(Uri uri) => uri.Port == 443 && uri.UserInfo.Length == 0
        && uri.Fragment.Length == 0 && uri.HostNameType == UriHostNameType.Dns;
    private bool AllowedProvider(Uri uri) => options.Value.AllowedProviderDomains.Any(domain =>
            uri.IdnHost.Equals(domain, StringComparison.OrdinalIgnoreCase) || uri.IdnHost.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return (address.AddressFamily == AddressFamily.InterNetwork || GlobalV6.Contains(address))
            && !PrivateNetworks.Any(network => network.BaseAddress.AddressFamily == address.AddressFamily && network.Contains(address));
    }
    public static bool ValidKeys(string publicKey, string auth)
    {
        if (publicKey.Length > StorageLimits.PushKey || auth.Length > StorageLimits.PushKey) return false;
        try
        {
            var bytes = WebEncoders.Base64UrlDecode(publicKey);
            if (!ValidKeyEncoding(bytes, auth)) return false;
            using var key = ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = bytes[PointPrefixBytes..(PointPrefixBytes + PrivateKeyBytes)], Y = bytes[(PointPrefixBytes + PrivateKeyBytes)..] }
            });
            return key.KeySize == PrivateKeyBytes * 8;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException or ArgumentException or PlatformNotSupportedException) { return false; }
    }

    private static bool ValidKeyEncoding(byte[] bytes, string auth) => bytes.Length == PublicKeyBytes
        && bytes[0] == UncompressedPoint && WebEncoders.Base64UrlDecode(auth).Length == AuthBytes;
    public async Task<bool> ResolvesPubliclyAsync(string endpoint, CancellationToken cancellationToken)
    {
        if (!ValidUri(endpoint)) return false;
        try { var addresses = await resolver.ResolveAsync(new Uri(endpoint).DnsSafeHost, cancellationToken); return ArePublicAddresses(addresses); }
        catch (SocketException) { return false; }
    }
    public ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken) => ConnectAsync(context.DnsEndPoint, cancellationToken);
    public async ValueTask<Stream> ConnectAsync(DnsEndPoint authority, CancellationToken cancellationToken)
    {
        var endpoint = new UriBuilder(Uri.UriSchemeHttps, authority.Host, authority.Port).Uri.AbsoluteUri;
        if (!ValidUri(endpoint)) throw new HttpRequestException("Untrusted push authority.");
        var addresses = await resolver.ResolveAsync(authority.Host, cancellationToken);
        if (!ArePublicAddresses(addresses)) throw new HttpRequestException("Nonpublic push address.");
        foreach (var address in addresses)
        {
            Socket? socket = null;
            try
            {
                socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                await socket.ConnectAsync(new IPEndPoint(address, authority.Port), cancellationToken);
                var stream = new NetworkStream(socket, ownsSocket: true);
                socket = null; // The returned NetworkStream now owns the socket.
                return stream;
            }
            catch (SocketException) { continue; }
            finally { socket?.Dispose(); }

        }
        throw new HttpRequestException("Push service connection failed.");
    }

    private static bool ArePublicAddresses(IPAddress[] addresses) => addresses.Length > 0 && addresses.All(IsPublic);
}
