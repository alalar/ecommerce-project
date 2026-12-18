using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Api.Services;

public sealed class OrderReservationCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<OrderReservationCleanupService> logger,
    IOptions<CheckoutOptions> checkoutOptions) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orderService = scope.ServiceProvider.GetRequiredService<IOrderService>();
            await orderService.ExpirePendingReservationsAsync(stoppingToken);
            logger.LogDebug("Expired pending checkout reservations were processed.");

            await Task.Delay(
                TimeSpan.FromSeconds(checkoutOptions.Value.ReservationCleanupIntervalSeconds),
                stoppingToken);
        }
    }
}
