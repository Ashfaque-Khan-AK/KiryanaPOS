using KiryanaPOS.Domain.Common;

namespace KiryanaPOS.UnitTests;

public sealed class WeightedAverageCostTests
{
    private const long CostPerKgAt30_000Paisa = 30_000L * WeightedAverageCost.MicroPaisaPerPaisa;

    [Fact]
    public void First_receipt_establishes_average_from_actual_total_cost()
    {
        // 10 kg received for Rs 2,500 (250,000 paisa) = 25,000 paisa per kg.
        var average = WeightedAverageCost.ApplyReceipt(
            existingQuantityMilli: 0,
            existingAverageMicroPaisa: 0,
            receivedQuantityMilli: 10_000,
            receivedTotalCostPaisa: 250_000);

        Assert.Equal(25_000L * WeightedAverageCost.MicroPaisaPerPaisa, average);
        Assert.Equal(250_000, WeightedAverageCost.ValuePaisa(10_000, average));
    }

    [Fact]
    public void Receipt_blends_existing_value_and_actual_receipt_cost()
    {
        // 10 kg on hand valued at 250,000 paisa plus 5 kg received for 150,000 paisa:
        // 400,000 / 15 kg = 26,666.666... paisa per kg.
        var newAverage = WeightedAverageCost.ApplyReceipt(
            existingQuantityMilli: 10_000,
            existingAverageMicroPaisa: 25_000L * WeightedAverageCost.MicroPaisaPerPaisa,
            receivedQuantityMilli: 5_000,
            receivedTotalCostPaisa: 150_000);

        Assert.Equal(26_666_666_667, newAverage);
        Assert.Equal(400_000, WeightedAverageCost.ValuePaisa(15_000, newAverage));
        Assert.Equal(133_333, WeightedAverageCost.ValuePaisa(5_000, newAverage));
    }

    [Fact]
    public void Issue_uses_current_average_and_keeps_it_until_stock_reaches_zero()
    {
        const long average = 25_000L * WeightedAverageCost.MicroPaisaPerPaisa;

        var issueValue = WeightedAverageCost.ValuePaisa(3_000, average);
        Assert.Equal(75_000, issueValue);

        var afterPartialIssue = WeightedAverageCost.AverageAfterIssue(10_000, average, 3_000);
        Assert.Equal(average, afterPartialIssue);

        var afterFullIssue = WeightedAverageCost.AverageAfterIssue(10_000, average, 10_000);
        Assert.Equal(0, afterFullIssue);
    }

    [Fact]
    public void Zero_stock_resets_average_so_the_next_receipt_sets_a_fresh_cost()
    {
        // All old stock was issued; 5 kg now arrives for Rs 1,500 (150,000 paisa).
        var newAverage = WeightedAverageCost.ApplyReceipt(
            existingQuantityMilli: 0,
            existingAverageMicroPaisa: 0,
            receivedQuantityMilli: 5_000,
            receivedTotalCostPaisa: 150_000);

        Assert.Equal(CostPerKgAt30_000Paisa, newAverage);
        Assert.Equal(150_000, WeightedAverageCost.ValuePaisa(5_000, newAverage));
    }

    [Fact]
    public void Free_sample_received_at_zero_cost_dilutes_the_weighted_average()
    {
        var newAverage = WeightedAverageCost.ApplyReceipt(
            existingQuantityMilli: 10_000,
            existingAverageMicroPaisa: 25_000L * WeightedAverageCost.MicroPaisaPerPaisa,
            receivedQuantityMilli: 10_000,
            receivedTotalCostPaisa: 0);

        Assert.Equal(12_500_000_000, newAverage);
        Assert.Equal(125_000, WeightedAverageCost.ValuePaisa(10_000, newAverage));
    }

    [Fact]
    public void Invalid_stock_quantities_and_negative_costs_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WeightedAverageCost.ApplyReceipt(-1, 0, 1_000, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WeightedAverageCost.ApplyReceipt(0, -1, 1_000, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WeightedAverageCost.ApplyReceipt(0, 0, 0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WeightedAverageCost.ApplyReceipt(0, 0, 1_000, -1));
        Assert.Throws<InvalidOperationException>(() =>
            WeightedAverageCost.AverageAfterIssue(1_000, 25_000_000_000, 1_001));
    }
}
