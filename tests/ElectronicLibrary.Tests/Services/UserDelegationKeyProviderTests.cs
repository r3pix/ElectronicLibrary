using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using ElectronicLibrary.Infrastructure.Services;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace ElectronicLibrary.Tests.Services;

public class UserDelegationKeyProviderTests
{
    private readonly BlobServiceClient _blobService = Substitute.For<BlobServiceClient>();
    private readonly FakeTime _time = new(new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero));
    private int _issued;

    public UserDelegationKeyProviderTests() =>
        _blobService.GetUserDelegationKeyAsync(Arg.Any<DateTimeOffset?>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _issued++;
                // The overload taking (objectId, tenantId, startsOn, expiresOn, service, version, value).
                DateTimeOffset startsOn = call.ArgAt<DateTimeOffset?>(0)!.Value, expiresOn = call.ArgAt<DateTimeOffset>(1);
                var key = BlobsModelFactory.UserDelegationKey("oid", "tid", startsOn, expiresOn, "b", "2026-06-06", $"key-{_issued}");
                return Response.FromValue(key, Substitute.For<Response>());
            });

    [Fact]
    public async Task GetAsync_ReusesTheKeyForManySignatures()
    {
        var provider = new UserDelegationKeyProvider(_blobService, _time);

        var keys = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => provider.GetAsync()));

        keys.Select(k => k.Value).Distinct().Should().ContainSingle();
        _issued.Should().Be(1);
    }

    [Fact]
    public async Task GetAsync_RenewsTheKeyBeforeItExpires()
    {
        var provider = new UserDelegationKeyProvider(_blobService, _time);
        var first = await provider.GetAsync();

        _time.Advance(TimeSpan.FromHours(4));
        (await provider.GetAsync()).Value.Should().Be(first.Value);

        _time.Advance(TimeSpan.FromHours(1.5));
        var renewed = await provider.GetAsync();

        renewed.Value.Should().NotBe(first.Value);
        renewed.SignedExpiresOn.Should().BeAfter(_time.GetUtcNow().AddHours(5));
    }

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
