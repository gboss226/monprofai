using System.Collections.Concurrent;
using System.Security.Cryptography;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Infrastructure.Services;

/// <summary>In memory: a drop lives <see cref="Lifetime"/>, a student has at most <see cref="MaxOpenPerUser"/> open.</summary>
public sealed class PhotoDropStore : IPhotoDropStore
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    public const int MaxOpenPerUser = 3;

    private sealed class Drop(Guid userId, DateTime expiresAt)
    {
        public Guid UserId { get; } = userId;
        public DateTime ExpiresAt { get; } = expiresAt;
        public PhotoDropImage? Image { get; set; }
    }

    private readonly ConcurrentDictionary<string, Drop> _drops = new();
    private readonly Func<DateTime> _now;

    public PhotoDropStore() : this(() => DateTime.UtcNow) { }

    public PhotoDropStore(Func<DateTime> now) => _now = now;

    public (string Token, DateTime ExpiresAt) Open(Guid userId)
    {
        var now = _now();
        foreach (var (key, drop) in _drops)
            if (drop.ExpiresAt <= now)
                _drops.TryRemove(key, out _);

        // The oldest ones go when he opens too many.
        foreach (var (key, _) in _drops.Where(d => d.Value.UserId == userId).OrderByDescending(d => d.Value.ExpiresAt).Skip(MaxOpenPerUser - 1).ToList())
            _drops.TryRemove(key, out _);

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var expiresAt = now + Lifetime;
        _drops[token] = new Drop(userId, expiresAt);
        return (token, expiresAt);
    }

    public bool Put(string token, PhotoDropImage image)
    {
        if (!_drops.TryGetValue(token, out var drop) || drop.ExpiresAt <= _now())
            return false;
        lock (drop)
        {
            if (drop.Image is not null)
                return false;
            drop.Image = image;
            return true;
        }
    }

    public PhotoDropState Take(Guid userId, string token, out PhotoDropImage? image)
    {
        image = null;
        if (!_drops.TryGetValue(token, out var drop) || drop.UserId != userId || drop.ExpiresAt <= _now())
            return PhotoDropState.Gone;
        lock (drop)
        {
            if (drop.Image is null)
                return PhotoDropState.Waiting;
            image = drop.Image;
        }
        _drops.TryRemove(token, out _);
        return PhotoDropState.Received;
    }
}
