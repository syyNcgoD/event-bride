using System.Net;
using FluentAssertions;
using Moq;
using Moq.Protected;
using Polly;
using Polly.CircuitBreaker;
using Xunit;

namespace Booking.UnitTests;

public class PollyV8CircuitBreakerTests
{
    [Fact]
    public async Task ResiliencePipeline_WhenBreakerThresholdReached_OpensCircuitAndBlocksCalls()
    {
        // Arrange
        var mockHttpMessageHandler = new Mock<HttpMessageHandler>();
        mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.InternalServerError
            });

        var httpClient = new HttpClient(mockHttpMessageHandler.Object);

        var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = 0.5,
                SamplingDuration = TimeSpan.FromSeconds(10),
                MinimumThroughput = 2,
                BreakDuration = TimeSpan.FromSeconds(30),
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .HandleResult(r => r.StatusCode == HttpStatusCode.InternalServerError)
            })
            .Build();

        // Act: Execute 2 failing calls to trip the circuit breaker
        for (int i = 0; i < 2; i++)
        {
            var response = await pipeline.ExecuteAsync(async ct => 
                await httpClient.GetAsync("https://api.eventservice.local/tickets", ct));
            
            response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        }

        // Assert: 3rd call must throw BrokenCircuitException immediately without making an HTTP request
        Func<Task> act = async () =>
        {
            await pipeline.ExecuteAsync(async ct => 
                await httpClient.GetAsync("https://api.eventservice.local/tickets", ct));
        };

        await act.Should().ThrowAsync<BrokenCircuitException>();

        // Verify underlying HTTP handler was only invoked 2 times
        mockHttpMessageHandler.Protected().Verify(
            "SendAsync",
            Times.Exactly(2),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }
}
