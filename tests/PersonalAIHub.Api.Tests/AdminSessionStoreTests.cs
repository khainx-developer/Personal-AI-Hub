using PersonalAIHub.Api.Auth;

namespace PersonalAIHub.Api.Tests;

public sealed class AdminSessionStoreTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    [Fact]
    public void Token_is_valid_right_after_create()
    {
        var store = new AdminSessionStore(new ManualTimeProvider());

        Assert.True(store.IsValid(store.Create()));
    }

    [Fact]
    public void Unknown_token_is_invalid()
    {
        Assert.False(new AdminSessionStore(new ManualTimeProvider()).IsValid("nope"));
    }

    [Fact]
    public void Token_is_invalid_after_eight_hours_of_inactivity()
    {
        var time = new ManualTimeProvider();
        var store = new AdminSessionStore(time);
        var token = store.Create();

        time.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(1));

        Assert.False(store.IsValid(token));
    }

    [Fact]
    public void Use_inside_the_window_slides_the_expiry()
    {
        var time = new ManualTimeProvider();
        var store = new AdminSessionStore(time);
        var token = store.Create();

        time.Advance(TimeSpan.FromHours(7));
        Assert.True(store.IsValid(token));
        time.Advance(TimeSpan.FromHours(7));

        Assert.True(store.IsValid(token));
    }

    [Fact]
    public void Expired_tokens_are_purged_on_write()
    {
        var time = new ManualTimeProvider();
        var store = new AdminSessionStore(time);
        store.Create();
        store.Create();
        time.Advance(TimeSpan.FromHours(9));

        store.Create();

        Assert.Equal(1, store.Count);
    }

    [Fact]
    public void Token_count_is_capped()
    {
        var time = new ManualTimeProvider();
        var store = new AdminSessionStore(time);
        var first = store.Create();
        for (var i = 0; i < AdminSessionStore.MaxSessions + 10; i++)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            store.Create();
        }

        Assert.Equal(AdminSessionStore.MaxSessions, store.Count);
        Assert.False(store.IsValid(first));
    }

    [Fact]
    public async Task Count_stays_within_the_cap_under_concurrent_create_and_is_valid()
    {
        var store = new AdminSessionStore(new ManualTimeProvider());
        var seeded = Enumerable.Range(0, AdminSessionStore.MaxSessions).Select(_ => store.Create()).ToArray();
        var overCap = 0;

        var workers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 300; i++)
            {
                store.Create();
                foreach (var token in seeded)
                {
                    store.IsValid(token);
                }

                if (store.Count > AdminSessionStore.MaxSessions)
                {
                    Interlocked.Increment(ref overCap);
                }
            }
        }));
        await Task.WhenAll(workers);

        Assert.Equal(0, overCap);
        Assert.True(store.Count <= AdminSessionStore.MaxSessions);
    }

    [Fact]
    public void Two_tokens_differ()
    {
        var store = new AdminSessionStore(new ManualTimeProvider());

        Assert.NotEqual(store.Create(), store.Create());
    }
}
