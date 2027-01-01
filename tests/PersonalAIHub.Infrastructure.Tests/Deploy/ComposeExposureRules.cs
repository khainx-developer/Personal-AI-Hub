using System.Globalization;
using System.Text.Json;

namespace PersonalAIHub.Infrastructure.Tests.Deploy;

internal sealed record PortAllow(string Service, string HostIp, int Published, int Target, string Protocol);

internal sealed record NetworkAllow(string Service, string Network);

internal sealed record Allowlist(IReadOnlyList<PortAllow> Ports, IReadOnlyList<NetworkAllow> Networks);

/// <summary>
/// Checks a rendered Compose stack (`docker compose config --format json`) against ADR 0018:
/// no service publishes a host port or joins a non-internal network unless the allowlist names it.
/// </summary>
internal static class ComposeExposureRules
{
    /// <summary>
    /// The two Ollama exceptions, both present only with dev.ollama-port.compose.yml: the loopback port
    /// 127.0.0.1:11434 and outbound internet through the non-internal `access` network.
    /// `api` and `web` have no entry and must never get one without a human edit and an ADR change.
    /// </summary>
    public static Allowlist Default { get; } = new(
        [new PortAllow("ollama", "127.0.0.1", 11434, 11434, "tcp")],
        [new NetworkAllow("ollama", "access")]);

    public static IReadOnlyList<string> Evaluate(JsonElement rendered, Allowlist allow)
    {
        var violations = new List<string>();
        if (!rendered.TryGetProperty("services", out var services) || services.ValueKind != JsonValueKind.Object)
        {
            return violations;
        }

        var networks = rendered.TryGetProperty("networks", out var n) && n.ValueKind == JsonValueKind.Object ? n : (JsonElement?)null;

        foreach (var service in services.EnumerateObject())
        {
            var name = service.Name;
            var body = service.Value;

            if (body.TryGetProperty("network_mode", out var mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() == "host")
            {
                violations.Add($"service '{name}' uses network_mode: host");
            }

            if (body.TryGetProperty("ports", out var ports) && ports.ValueKind == JsonValueKind.Array)
            {
                foreach (var port in ports.EnumerateArray())
                {
                    var hostIp = port.TryGetProperty("host_ip", out var ip) && ip.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(ip.GetString())
                        ? ip.GetString()!
                        : "0.0.0.0";
                    var published = Number(port, "published");
                    var target = Number(port, "target");
                    var protocol = port.TryGetProperty("protocol", out var p) && p.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(p.GetString())
                        ? p.GetString()!
                        : "tcp";

                    var allowed = allow.Ports.Any(a =>
                        a.Service == name && a.HostIp == hostIp && a.Published == published && a.Target == target && a.Protocol == protocol);
                    if (!allowed)
                    {
                        violations.Add($"service '{name}' publishes port {hostIp}:{published}->{target}/{protocol} with no allowlist entry");
                    }
                }
            }

            foreach (var network in JoinedNetworks(body))
            {
                var internalNet = networks is { } all
                    && all.TryGetProperty(network, out var def)
                    && def.ValueKind == JsonValueKind.Object
                    && def.TryGetProperty("internal", out var flag)
                    && flag.ValueKind == JsonValueKind.True;
                if (!internalNet && !allow.Networks.Any(a => a.Service == name && a.Network == network))
                {
                    violations.Add($"service '{name}' joins non-internal network '{network}' with no allowlist entry");
                }
            }
        }

        return violations;
    }

    private static IEnumerable<string> JoinedNetworks(JsonElement service)
    {
        if (!service.TryGetProperty("networks", out var nets))
        {
            return ["default"];
        }

        return nets.ValueKind switch
        {
            JsonValueKind.Object => nets.EnumerateObject().Select(x => x.Name).ToList(),
            JsonValueKind.Array => nets.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList(),
            _ => ["default"],
        };
    }

    // Published is a string in real output and a number in hand-written fixtures; a range or missing value maps to -1 so it never matches.
    private static int Number(JsonElement port, string property)
    {
        if (!port.TryGetProperty(property, out var value))
        {
            return -1;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var i) => i,
            JsonValueKind.String when int.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var i) => i,
            _ => -1,
        };
    }
}
