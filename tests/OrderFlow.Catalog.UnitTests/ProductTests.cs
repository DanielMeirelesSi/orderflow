using OrderFlow.Modules.Catalog.Products;

namespace OrderFlow.Catalog.UnitTests;

public class ProductTests
{
    [Fact]
    public void Create_normalizes_sku_and_name_and_generates_identity()
    {
        var product = Product.Create("  abc-123_x ", "  Mechanical keyboard  ", 199.90m);
        Assert.Equal("ABC-123_X", product.Sku);
        Assert.Equal("Mechanical keyboard", product.Name);
        Assert.Equal(199.90m, product.Price);
        Assert.NotEqual(Guid.Empty, product.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-ABC")]
    [InlineData("ABC DEF")]
    [InlineData("ÁBC")]
    [InlineData("A/B")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567")]
    public void Create_rejects_invalid_sku(string? sku)
    {
        var error = Assert.Throws<ProductValidationException>(() => Product.Create(sku, "Keyboard", 1m));
        Assert.Contains("sku", error.Errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A\0B")]
    public void Create_rejects_invalid_name(string? name)
    {
        var error = Assert.Throws<ProductValidationException>(() => Product.Create("ABC", name, 1m));
        Assert.Contains("name", error.Errors.Keys);
    }

    [Fact]
    public void Create_rejects_name_above_120_code_units()
    {
        var error = Assert.Throws<ProductValidationException>(() => Product.Create("ABC", new string('x', 121), 1m));
        Assert.Contains("name", error.Errors.Keys);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("1.001")]
    [InlineData("100000000")]
    public void Create_rejects_invalid_price(string value)
    {
        var price = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var error = Assert.Throws<ProductValidationException>(() => Product.Create("ABC", "Keyboard", price));
        Assert.Contains("price", error.Errors.Keys);
    }

    [Fact]
    public void Create_rejects_missing_price()
    {
        var error = Assert.Throws<ProductValidationException>(() => Product.Create("ABC", "Keyboard", null));
        Assert.Contains("price", error.Errors.Keys);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("99999999.99")]
    [InlineData("1.2300")]
    public void Create_accepts_price_boundaries_without_rounding(string value)
    {
        var price = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var product = Product.Create(new string('A', 32), new string('x', 120), price);
        Assert.Equal(price, product.Price);
    }

    [Fact]
    public void Create_reports_all_invalid_fields()
    {
        var error = Assert.Throws<ProductValidationException>(() => Product.Create(null, null, null));
        Assert.Equal(3, error.Errors.Count);
    }
}
