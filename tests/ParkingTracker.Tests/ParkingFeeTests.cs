using System.Globalization;
using Xunit;

namespace ParkingTracker.Tests;

public class ParkingFeeTests
{
    // decimal не можна передати в атрибут: беремо рядки з InvariantCulture.
    private static decimal D(string s) => decimal.Parse(s, CultureInfo.InvariantCulture);

    private readonly decimal _rate = 20.00m;

    [Theory]
    [InlineData(0, "0")]
    [InlineData(1, "20")]
    [InlineData(30, "20")]
    [InlineData(60, "20")]
    [InlineData(61, "40")]
    [InlineData(125, "60")]
    [InlineData(1440, "480")]
    public void Calculate_DurationBoundaries_ReturnsFeeForStartedHours(int minutes, string expectedFee)
    {
        // Arrange
        var expected = D(expectedFee);

        // Act
        var actual = ParkingFee.Calculate(minutes, _rate);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Calculate_FractionalRate_KeepsDecimalPrecision()
    {
        // Arrange
        var rate = D("12.35");

        // Act
        var actual = ParkingFee.Calculate(90, rate);

        // Assert
        Assert.Equal(D("24.70"), actual);
    }

    [Fact]
    public void Calculate_NegativeDuration_ThrowsValidationException()
    {
        // Act
        var ex = Assert.Throws<ValidationException>(() => ParkingFee.Calculate(-1, _rate));

        // Assert
        Assert.Equal("Тривалість паркування не може бути від'ємною.", ex.Message);
    }

    [Fact]
    public void Calculate_DurationOverMaximum_ThrowsValidationException()
    {
        // Act
        var ex = Assert.Throws<ValidationException>(() => ParkingFee.Calculate(1441, _rate));

        // Assert
        Assert.Equal("Перевищено максимальну тривалість паркувальної сесії (24 години).", ex.Message);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    public void Calculate_NonPositiveRate_ThrowsValidationException(string rate)
    {
        // Arrange
        var invalidRate = D(rate);

        // Act
        var ex = Assert.Throws<ValidationException>(() => ParkingFee.Calculate(60, invalidRate));

        // Assert
        Assert.Equal("Тариф має бути більшим за нуль.", ex.Message);
    }
}
