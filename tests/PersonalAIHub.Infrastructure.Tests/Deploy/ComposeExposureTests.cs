using System.Text.Json;

namespace PersonalAIHub.Infrastructure.Tests.Deploy;

public sealed class ComposeExposureTests
{
    private static IReadOnlyList<string> Check(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return ComposeExposureRules.Evaluate(doc.RootElement, ComposeExposureRules.Default);
    }

    private static string Stack(string service, string? ports = null, string? networks = "{\"backend\":null}", string? mode = null, string topNetworks = "{\"backend\":{\"internal\":true}}")
    {
        var parts = new List<string>();
        if (ports is not null)
        {
            parts.Add($"\"ports\":{ports}");
        }

        if (networks is not null)
        {
            parts.Add($"\"networks\":{networks}");
        }

        if (mode is not null)
        {
            parts.Add($"\"network_mode\":\"{mode}\"");
        }

        return $"{{\"services\":{{\"{service}\":{{{string.Join(',', parts)}}}}},\"networks\":{topNetworks}}}";
    }

    [Fact]
    public void Service_publishing_a_port_is_a_violation()
    {
        var v = Check(Stack("postgres", "[{\"host_ip\":\"127.0.0.1\",\"published\":\"5432\",\"target\":5432,\"protocol\":\"tcp\"}]"));

        var message = Assert.Single(v);
        Assert.Contains("postgres", message);
        Assert.Contains("5432", message);
    }

    [Fact]
    public void Ollama_on_all_interfaces_is_a_violation()
    {
        var v = Check(Stack("ollama", "[{\"host_ip\":\"0.0.0.0\",\"published\":\"11434\",\"target\":11434,\"protocol\":\"tcp\"}]"));

        var message = Assert.Single(v);
        Assert.Contains("ollama", message);
        Assert.Contains("0.0.0.0:11434", message);
    }

    [Theory]
    [InlineData("{\"host_ip\":\"\",\"published\":\"11434\",\"target\":11434,\"protocol\":\"tcp\"}")]
    [InlineData("{\"published\":\"11434\",\"target\":11434,\"protocol\":\"tcp\"}")]
    public void Ollama_with_empty_or_missing_host_ip_is_a_violation(string port)
    {
        var v = Check(Stack("ollama", $"[{port}]"));

        Assert.Contains("0.0.0.0:11434", Assert.Single(v));
    }

    [Fact]
    public void Ollama_on_another_host_port_is_a_violation()
    {
        var v = Check(Stack("ollama", "[{\"host_ip\":\"127.0.0.1\",\"published\":\"11435\",\"target\":11434,\"protocol\":\"tcp\"}]"));

        var message = Assert.Single(v);
        Assert.Contains("ollama", message);
        Assert.Contains("11435", message);
    }

    [Fact]
    public void Ollama_on_another_protocol_is_a_violation()
    {
        var v = Check(Stack("ollama", "[{\"host_ip\":\"127.0.0.1\",\"published\":\"11434\",\"target\":11434,\"protocol\":\"udp\"}]"));

        Assert.Contains("udp", Assert.Single(v));
    }

    [Fact]
    public void Service_on_a_non_internal_network_is_a_violation()
    {
        var v = Check(Stack("qdrant", networks: "{\"extra\":null}", topNetworks: "{\"extra\":{}}"));

        var message = Assert.Single(v);
        Assert.Contains("qdrant", message);
        Assert.Contains("extra", message);
    }

    [Fact]
    public void Service_with_no_networks_key_joins_default_and_is_a_violation()
    {
        var v = Check(Stack("qdrant", networks: null));

        var message = Assert.Single(v);
        Assert.Contains("qdrant", message);
        Assert.Contains("default", message);
    }

    [Fact]
    public void Host_network_mode_is_a_violation()
    {
        var v = Check(Stack("qdrant", mode: "host"));

        Assert.Contains(v, m => m.Contains("qdrant") && m.Contains("network_mode: host"));
    }

    [Theory]
    [InlineData("api")]
    [InlineData("web")]
    public void Api_and_web_get_no_exception(string service)
    {
        var port = Check(Stack(service, "[{\"host_ip\":\"127.0.0.1\",\"published\":\"11434\",\"target\":11434,\"protocol\":\"tcp\"}]"));
        var network = Check(Stack(service, networks: "{\"access\":null}", topNetworks: "{\"access\":{}}"));

        Assert.Contains(service, Assert.Single(port));
        Assert.Contains(service, Assert.Single(network));
    }

    [Theory]
    [InlineData("\"11434\"")]
    [InlineData("11434")]
    public void Exact_override_shape_has_no_violations(string published)
    {
        var json = """
            {"services":{
              "postgres":{"networks":{"backend":null}},
              "qdrant":{"networks":{"backend":null}},
              "ollama":{"networks":{"access":null,"backend":null},
                "ports":[{"mode":"ingress","host_ip":"127.0.0.1","target":11434,"published":PUBLISHED,"protocol":"tcp"}]}},
             "networks":{"access":{"driver":"bridge"},"backend":{"internal":true}}}
            """.Replace("PUBLISHED", published);

        Assert.Empty(Check(json));
    }

    [Fact]
    public void Default_allowlist_has_only_the_two_ollama_entries()
    {
        var allow = ComposeExposureRules.Default;

        Assert.Equal(new PortAllow("ollama", "127.0.0.1", 11434, 11434, "tcp"), Assert.Single(allow.Ports));
        Assert.Equal(new NetworkAllow("ollama", "access"), Assert.Single(allow.Networks));
        Assert.DoesNotContain(allow.Ports, p => p.Service is "api" or "web");
        Assert.DoesNotContain(allow.Networks, p => p.Service is "api" or "web");
    }

    [Fact]
    public void Missing_docker_is_reported_as_could_not_run()
    {
        var ex = Record.Exception(() => Backup.BackupTestSupport.Run("pah-no-such-executable", ["compose"]));

        Assert.IsType<System.ComponentModel.Win32Exception>(ex);
    }

    private static JsonDocument RenderOrFail(bool withOverride)
    {
        try
        {
            return ComposeRenderer.Render(withOverride);
        }
        catch (ComposeUnavailableException ex)
        {
            Assert.Fail(ex.Message);
            throw;
        }
    }

    private static List<string> Networks(JsonElement service) =>
        service.TryGetProperty("networks", out var n) ? n.EnumerateObject().Select(x => x.Name).Order().ToList() : [];

    [Fact]
    public void Real_core_file_exposes_nothing()
    {
        using var doc = RenderOrFail(withOverride: false);
        var root = doc.RootElement;

        Assert.Empty(ComposeExposureRules.Evaluate(root, ComposeExposureRules.Default));
        Assert.True(root.GetProperty("networks").GetProperty("backend").GetProperty("internal").GetBoolean());
        foreach (var service in root.GetProperty("services").EnumerateObject())
        {
            Assert.False(service.Value.TryGetProperty("ports", out var p) && p.GetArrayLength() > 0, service.Name);
            Assert.False(service.Value.TryGetProperty("network_mode", out _), service.Name);
            Assert.Equal(["backend"], Networks(service.Value));
        }
    }

    [Fact]
    public void Real_core_plus_override_exposes_only_the_two_ollama_exceptions()
    {
        using var doc = RenderOrFail(withOverride: true);
        var root = doc.RootElement;

        Assert.Empty(ComposeExposureRules.Evaluate(root, ComposeExposureRules.Default));

        var published = root.GetProperty("services").EnumerateObject()
            .SelectMany(s => s.Value.TryGetProperty("ports", out var p) ? p.EnumerateArray().Select(e => (s.Name, Port: e)) : [])
            .ToList();
        var only = Assert.Single(published);
        Assert.Equal("ollama", only.Name);
        Assert.Equal("127.0.0.1", only.Port.GetProperty("host_ip").GetString());
        Assert.Equal("11434", only.Port.GetProperty("published").ToString());
        Assert.Equal(11434, only.Port.GetProperty("target").GetInt32());
        Assert.Equal("tcp", only.Port.GetProperty("protocol").GetString());

        var services = root.GetProperty("services");
        Assert.Equal(["access", "backend"], Networks(services.GetProperty("ollama")));
        Assert.Equal(["backend"], Networks(services.GetProperty("postgres")));
        Assert.Equal(["backend"], Networks(services.GetProperty("qdrant")));

        var nonInternal = root.GetProperty("networks").EnumerateObject()
            .Where(n => !(n.Value.TryGetProperty("internal", out var i) && i.ValueKind == JsonValueKind.True))
            .Select(n => n.Name)
            .ToList();
        Assert.Equal(["access"], nonInternal);
    }
}
