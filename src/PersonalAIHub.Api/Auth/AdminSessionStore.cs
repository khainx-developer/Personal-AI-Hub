using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace PersonalAIHub.Api.Auth;

internal sealed class AdminSessionStore(TimeProvider time)
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);
    public const int MaxSessions = 100;

    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastSeen = new(StringComparer.Ordinal);
    private readonly Lock _writeLock = new();

    public int Count => _lastSeen.Count;

    public string Create()
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();

        lock (_writeLock)
        {
            foreach (var (key, seen) in _lastSeen)
            {
                if (now - seen > IdleTimeout)
                {
                    _lastSeen.TryRemove(key, out _);
                }
            }

            while (_lastSeen.Count >= MaxSessions)
            {
                var oldest = _lastSeen.MinBy(kv => kv.Value).Key;
                _lastSeen.TryRemove(oldest, out _);
            }

            _lastSeen[token] = now;
        }

        return token;
    }

    public bool Remove(string token)
    {
        lock (_writeLock)
        {
            return _lastSeen.TryRemove(token, out _);
        }
    }

    public bool IsValid(string token)
    {
        // The refresh shares _writeLock with Create's eviction, so a token that was just evicted
        // cannot be written back and push the store past MaxSessions.
        lock (_writeLock)
        {
            if (!_lastSeen.TryGetValue(token, out var seen))
            {
                return false;
            }

            var now = time.GetUtcNow();
            if (now - seen > IdleTimeout)
            {
                _lastSeen.TryRemove(token, out _);
                return false;
            }

            _lastSeen[token] = now;
            return true;
        }
    }
}
