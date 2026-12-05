using CondoPaymentManager.Core;

namespace CondoPaymentManager.Tests;

public sealed class PaymentManagementTests
{
    [Theory]
    [InlineData(1, 23)]
    [InlineData(7, 22)]
    public void SchedulesAtMidnightInRomeAcrossSeasonalOffsets(int month, int utcHour)
    {
        var dueDate = new DateOnly(2030, month, 15);
        var expected = new DateTimeOffset(2030, month, 14, utcHour, 0, 0, TimeSpan.Zero);

        var scheduledAt = PaymentManagementService.GetScheduledAt(dueDate);

        Assert.Equal(expected, scheduledAt);
        Assert.Equal(TimeSpan.Zero, scheduledAt.Offset);
    }
}
