using System.Net;
using ManagerAttendance.Configuration;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;

namespace ManagerAttendance.Common;

public static class LocationValidationHelper
{
    private const double EarthRadiusMeters = 6_371_000.0;

    public static double CalculateHaversineDistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);
        var rLat1 = DegreesToRadians(lat1);
        var rLat2 = DegreesToRadians(lat2);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(rLat1) * Math.Cos(rLat2) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMeters * c;
    }

    public static bool IsIpAllowed(string? clientIp, string? allowedIpCidrs)
    {
        if (string.IsNullOrWhiteSpace(clientIp) || string.IsNullOrWhiteSpace(allowedIpCidrs))
        {
            return false;
        }

        if (!TryNormalizeIp(clientIp, out var clientAddress))
        {
            return false;
        }

        var rules = allowedIpCidrs.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var rule in rules)
        {
            if (rule.Contains('/'))
            {
                if (MatchesCidr(clientAddress, rule))
                {
                    return true;
                }
            }
            else if (TryNormalizeIp(rule, out var singleAddress))
            {
                if (clientAddress.Equals(singleAddress) || IsLoopbackMatch(clientAddress, singleAddress))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static LocationValidationStatus EvaluateLocation(
        string? clientIp,
        double? latitude,
        double? longitude,
        IReadOnlyList<OfficeLocation> activeLocations,
        string? enforcementMode)
    {
        if (string.Equals(enforcementMode, AttendanceSecuritySettings.ModeDisabled, StringComparison.OrdinalIgnoreCase)
            || activeLocations.Count == 0)
        {
            return LocationValidationStatus.NotRequired;
        }

        var hasAnyIpWhitelist = false;
        foreach (var location in activeLocations)
        {
            if (!string.IsNullOrWhiteSpace(location.AllowedIpCidrs))
            {
                hasAnyIpWhitelist = true;
                if (IsIpAllowed(clientIp, location.AllowedIpCidrs))
                {
                    return LocationValidationStatus.Verified;
                }
            }
        }

        if (latitude.HasValue && longitude.HasValue)
        {
            foreach (var location in activeLocations)
            {
                var distance = CalculateHaversineDistanceMeters(
                    latitude.Value,
                    longitude.Value,
                    location.Latitude,
                    location.Longitude);

                if (distance <= location.AllowedRadiusMeters)
                {
                    return LocationValidationStatus.Verified;
                }
            }

            return LocationValidationStatus.OutsideGeofence;
        }

        if (hasAnyIpWhitelist && !string.IsNullOrWhiteSpace(clientIp))
        {
            return LocationValidationStatus.UntrustedIp;
        }

        return LocationValidationStatus.NotProvided;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;

    private static bool TryNormalizeIp(string rawIp, out IPAddress address)
    {
        var trimmed = rawIp.Trim();
        if (!IPAddress.TryParse(trimmed, out var parsed))
        {
            address = IPAddress.None;
            return false;
        }

        address = parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed;
        return true;
    }

    private static bool IsLoopbackMatch(IPAddress a, IPAddress b) =>
        IPAddress.IsLoopback(a) && IPAddress.IsLoopback(b);

    private static bool MatchesCidr(IPAddress clientAddress, string cidr)
    {
        var parts = cidr.Split('/', StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !TryNormalizeIp(parts[0], out var networkAddress) || !int.TryParse(parts[1], out var prefixLength))
        {
            return false;
        }

        if (clientAddress.AddressFamily != networkAddress.AddressFamily)
        {
            return false;
        }

        var clientBytes = clientAddress.GetAddressBytes();
        var networkBytes = networkAddress.GetAddressBytes();
        var maxBits = clientBytes.Length * 8;
        if (prefixLength < 0 || prefixLength > maxBits)
        {
            return false;
        }

        var fullBytes = prefixLength / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (clientBytes[i] != networkBytes[i])
            {
                return false;
            }
        }

        var remainingBits = prefixLength % 8;
        if (remainingBits > 0)
        {
            var mask = (byte)(0xFF << (8 - remainingBits));
            if ((clientBytes[fullBytes] & mask) != (networkBytes[fullBytes] & mask))
            {
                return false;
            }
        }

        return true;
    }
}
