using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductSortParserTests
{
    [Theory]
    [InlineData(null, ProductSort.Newest)]
    [InlineData("", ProductSort.Newest)]
    [InlineData("   ", ProductSort.Newest)]
    [InlineData("newest", ProductSort.Newest)]
    [InlineData("price_asc", ProductSort.PriceAsc)]
    [InlineData("price_desc", ProductSort.PriceDesc)]
    [InlineData("rating", ProductSort.RatingDesc)]
    [InlineData("PRICE_ASC", ProductSort.PriceAsc)]
    [InlineData("  price_desc  ", ProductSort.PriceDesc)]
    public void TryParse_AcceptsTheContractValues(string? value, ProductSort expected)
    {
        var parsed = ProductSortParser.TryParse(value, out var sort);

        Assert.True(parsed);
        Assert.Equal(expected, sort);
    }

    [Theory]
    [InlineData("banana")]
    [InlineData("price")]
    [InlineData("price-asc")]
    [InlineData("rating_desc")]
    [InlineData("name_asc")]
    [InlineData("name_desc")]
    [InlineData("newest;drop table")]
    public void TryParse_RejectsEverythingOutsideTheContract(string value)
    {
        var parsed = ProductSortParser.TryParse(value, out _);

        Assert.False(parsed);
    }
}