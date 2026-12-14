using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;

namespace OmniAgent.Helpers;

public static class IPHelper
{
    public static (List<IPAddress> whitelistIps, List<IPNetwork> whitelistNetworks) ParseIpAddresses(params string?[]? ipAddresses)
    {
        var whitelistIps = new List<IPAddress>();
        var whitelistNetworks = new List<IPNetwork>();

        if (ipAddresses == null)
        {
            return (whitelistIps, whitelistNetworks);
        }

        foreach (var allowedIpAddress in ipAddresses)
        {
            var ipRangeSplits = allowedIpAddress?.Split('/');
            var ip = ipRangeSplits?.ElementAtOrDefault(0);

            if (string.IsNullOrWhiteSpace(ip) || !IPAddress.TryParse(ip, out var ipAddress))
            {
                continue;
            }

            var ipBlock = Convert.ToInt32(ipRangeSplits?.ElementAtOrDefault(1));

            if (ipBlock > 0)
            {
                whitelistNetworks.Add(new IPNetwork(ipAddress, ipBlock));
            }
            else
            {
                whitelistIps.Add(ipAddress);
            }
        }

        return (whitelistIps, whitelistNetworks);
    }

    public static bool CheckKnownAddress(string? address, List<IPAddress>? whitelistIps = null, List<IPNetwork>? whitelistNetworks = null)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return false;
        }

        return IPAddress.TryParse(address, out var ipAddress)
               && CheckKnownAddress(ipAddress, whitelistIps, whitelistNetworks);
    }

    public static bool CheckKnownAddress(IPAddress address, List<IPAddress>? whitelistIps = null, List<IPNetwork>? whitelistNetworks = null)
    {
        if (!(whitelistIps?.Count > 0) && !(whitelistNetworks?.Count > 0))
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            var ipv4Address = address.MapToIPv4();
            if (CheckKnownAddress(ipv4Address, whitelistIps, whitelistNetworks))
            {
                return true;
            }
        }

        if (whitelistIps?.Contains(address) == true)
        {
            return true;
        }

        foreach (var network in whitelistNetworks ?? [])
        {
            if (network.Contains(address))
            {
                return true;
            }
        }

        return false;
    }
}