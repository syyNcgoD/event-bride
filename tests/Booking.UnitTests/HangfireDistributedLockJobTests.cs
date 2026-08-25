using Booking.Application.BackgroundJobs;
using Booking.Domain.Entities;
using Booking.Domain.Interfaces;
using Common.Caching;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Booking.UnitTests;

public class HangfireDistributedLockJobTests
{
    [Fact]
    public async Task ProcessExpiredReservationsAsync_WhenExecuted_ReleasesInventoryAndExpiresOrdersOnce()
    {
        // Arrange
        var orderRepositoryMock = new Mock<IOrderRepository>();
        var inventoryServiceMock = new Mock<ITicketInventoryService>();
        var loggerMock = new Mock<ILogger<ReservationCleanupJob>>();

        var expiredOrders = new List<Order>
        {
            new Order
            {
                Id = 1,
                Status = OrderStatus.Pending,
                Items = new List<OrderItem>
                {
                    new OrderItem { TicketTypeId = 101, Quantity = 2 }
                }
            }
        };

        orderRepositoryMock
            .Setup(r => r.GetExpiringOrdersAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(expiredOrders);

        inventoryServiceMock
            .Setup(s => s.ReleaseTicketsAsync(101, 2))
            .ReturnsAsync(true);

        var job = new ReservationCleanupJob(orderRepositoryMock.Object, inventoryServiceMock.Object, loggerMock.Object);

        // Act
        await job.ProcessExpiredReservationsAsync();

        // Assert
        inventoryServiceMock.Verify(s => s.ReleaseTicketsAsync(101, 2), Times.Once);
        orderRepositoryMock.Verify(r => r.UpdateAsync(It.Is<Order>(o => o.Status == OrderStatus.Expired)), Times.Once);
    }
}
