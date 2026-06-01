using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace QuizBee.Web.Services;

public sealed class GuestUrlBuilder(IConfiguration configuration)
{
    public string BuildJoinUrl(HttpRequest request, string pin)
    {
        var configuredBaseUrl = configuration["GuestAccess:BaseUrl"]?.Trim().TrimEnd('/');
        var autoDetectLan = configuration.GetValue("GuestAccess:AutoDetectLan", false);
        var baseUrl = configuredBaseUrl;

        if (string.IsNullOrWhiteSpace(baseUrl) && autoDetectLan && IsLoopbackHost(request.Host.Host))
        {
            var lanAddress = FindLanAddress();
            if (lanAddress is not null)
            {
                var port = request.Host.Port is null ? "" : $":{request.Host.Port}";
                baseUrl = $"{request.Scheme}://{lanAddress}{port}{request.PathBase}";
            }
        }

        baseUrl ??= $"{request.Scheme}://{request.Host}{request.PathBase}";

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            throw new InvalidOperationException("GuestAccess:BaseUrl must be an absolute URL.");

        return $"{baseUrl}/play/{Uri.EscapeDataString(pin)}";
    }

    private static bool IsLoopbackHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
        IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);

    private static string? FindLanAddress() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                        x.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .OrderByDescending(x => x.GetIPProperties().GatewayAddresses.Count > 0)
            .SelectMany(x => x.GetIPProperties().UnicastAddresses)
            .Select(x => x.Address)
            .FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork && IsPrivateAddress(x))
            ?.ToString();

    private static bool IsPrivateAddress(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 ||
               bytes[0] == 172 && bytes[1] is >= 16 and <= 31 ||
               bytes[0] == 192 && bytes[1] == 168;
    }
}
