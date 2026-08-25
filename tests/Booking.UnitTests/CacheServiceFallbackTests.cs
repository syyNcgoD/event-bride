using Common.Caching;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace Booking.UnitTests;

public class CacheServiceFallbackTests
{
    [Fact]
    public async Task GetOrSetAsync_WhenDistributedCacheFails_FallsBackToFactoryAndLogsWarning()
    {
        // Arrange
        var cacheKey = "test-event-key";
        var expectedData = "Cached Event Data";

        var distributedCacheMock = new Mock<IDistributedCache>();
        distributedCacheMock
            .Setup(d => d.GetAsync(cacheKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Redis cluster unreachable"));

        var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var loggerMock = new Mock<ILogger<CacheService>>();

        var cacheService = new CacheService(distributedCacheMock.Object, memoryCache, loggerMock.Object);

        // Act
        var result = await cacheService.GetOrSetAsync(cacheKey, () => Task.FromResult(expectedData), TimeSpan.FromMinutes(5));

        // Assert
        result.Should().Be(expectedData);

        // Verify Warning level log was triggered for cache GET failure
        loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Cache GET failed")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.AtLeastOnce);
    }
}
