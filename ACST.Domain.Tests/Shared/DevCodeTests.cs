using ACST.Shared;
using Xunit;

namespace ACST.Domain.Tests.Shared;

public sealed class DevCodeTests
{
    [Theory]
    [InlineData(-5, 1)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void NormalizePageNumber_ShouldClampInvalidValuesToOne(int input, int expected)
    {
        // Arrange & Act
        var result = input.NormalizePageNumber();

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 10)]
    [InlineData(25, 25)]
    [InlineData(500, 100)]
    public void NormalizePageSize_ShouldClampToValidRange(int input, int expected)
    {
        // Arrange & Act
        var result = input.NormalizePageSize();

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void GetSkipCount_ShouldComputeNormalizedOffset()
    {
        // Arrange
        const int pageNumber = 3;
        const int pageSize = 20;

        // Act
        var skip = pageNumber.GetSkipCount(pageSize);

        // Assert
        Assert.Equal(40, skip);
    }

    [Fact]
    public void NormalizeEmail_ShouldTrimAndLowercase()
    {
        // Arrange
        const string raw = "  User@Example.COM  ";

        // Act
        var normalized = raw.NormalizeEmail();

        // Assert
        Assert.Equal("user@example.com", normalized);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Pagination_WithNonPositivePageSize_ShouldReturnZeroTotalPages(int pageSize)
    {
        // Arrange & Act
        var pagination = new Pagination(1, pageSize, totalCount: 50);

        // Assert
        Assert.Equal(0, pagination.TotalPages);
    }
}
