using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MonProfAI.Application.Interfaces;
using MonProfAI.Infrastructure.Data;
using MonProfAI.Infrastructure.Services;
using Xunit;

namespace MonProfAI.Tests.PhotoDrops;

public class PhotoDropStoreTests
{
    private static readonly PhotoDropImage Photo = new("image/png", [1, 2, 3]);

    [Fact]
    public void ADrop_TakesOnePhoto_IsTakenOnce_ByItsOwner_AndExpires()
    {
        var now = new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc);
        var store = new PhotoDropStore(() => now);
        var me = Guid.NewGuid();
        var (token, _) = store.Open(me);

        Assert.Equal(PhotoDropState.Waiting, store.Take(me, token, out _));
        Assert.True(store.Put(token, Photo));
        Assert.False(store.Put(token, Photo));
        Assert.Equal(PhotoDropState.Gone, store.Take(Guid.NewGuid(), token, out _));
        Assert.Equal(PhotoDropState.Received, store.Take(me, token, out var image));
        Assert.Equal(Photo, image);
        Assert.Equal(PhotoDropState.Gone, store.Take(me, token, out _));

        var (late, _) = store.Open(me);
        now += PhotoDropStore.Lifetime;
        Assert.False(store.Put(late, Photo));
        Assert.Equal(PhotoDropState.Gone, store.Take(me, late, out _));
        Assert.False(store.Put("unknown", Photo));
    }

    [Fact]
    public void TooManyOpenDrops_TheOldestGoes()
    {
        var now = DateTime.UtcNow;
        var store = new PhotoDropStore(() => now += TimeSpan.FromSeconds(1));
        var me = Guid.NewGuid();
        var tokens = Enumerable.Range(0, PhotoDropStore.MaxOpenPerUser + 1).Select(_ => store.Open(me).Token).ToList();
        Assert.Equal(43, tokens[0].Length);
        Assert.False(store.Put(tokens[0], Photo));
        Assert.All(tokens.Skip(1), t => Assert.True(store.Put(t, Photo)));
    }
}

/// <summary>The phone sends the photo without logging in; the computer takes it. Real API.</summary>
public class PhotoDropEndpointTests : IDisposable
{
    private const string JwtSecret = "your-super-secret-key-change-this-in-production-at-least-32-characters-long!";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private readonly WebApplicationFactory<Program> _factory;

    public PhotoDropEndpointTests()
    {
        var databaseName = Guid.NewGuid().ToString();
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Ai:RateLimit:PermitLimit", "100");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<MonProfAIDbContext>>();
                services.AddDbContext<MonProfAIDbContext>(o => o.UseInMemoryDatabase(databaseName));
            });
        });
    }

    public void Dispose() => _factory.Dispose();

    private async Task<HttpClient> Student()
    {
        var client = _factory.CreateClient();
        var (token, _) = await new AuthService(JwtSecret).GenerateTokensAsync(Guid.NewGuid());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static Task<HttpResponseMessage> Send(HttpClient phone, string token, byte[] bytes, string type = "image/png")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(file, "file", "photo.png");
        return phone.PostAsync($"/api/photo-drops/{token}/photo", form);
    }

    [Fact]
    public async Task ThePhoneSendsThePhoto_AndTheComputerTakesItOnce()
    {
        var computer = await Student();
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().PostAsync("/api/photo-drops", null)).StatusCode);
        var drop = await (await computer.PostAsync("/api/photo-drops", null)).Content.ReadFromJsonAsync<JsonElement>();
        var token = drop.GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.NoContent, (await computer.GetAsync($"/api/photo-drops/{token}")).StatusCode);

        var phone = _factory.CreateClient();
        var notAPhoto = await Send(phone, token, "bonjour"u8.ToArray(), "text/plain");
        Assert.Equal(HttpStatusCode.BadRequest, notAPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(phone, token, Png)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(phone, token, Png)).StatusCode);

        // Another student cannot take it.
        Assert.Equal(HttpStatusCode.NotFound, (await (await Student()).GetAsync($"/api/photo-drops/{token}")).StatusCode);

        var taken = await computer.GetAsync($"/api/photo-drops/{token}");
        Assert.Equal(HttpStatusCode.OK, taken.StatusCode);
        Assert.Equal("image/png", taken.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await taken.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await computer.GetAsync($"/api/photo-drops/{token}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Send(phone, "short", Png)).StatusCode);
    }
}
