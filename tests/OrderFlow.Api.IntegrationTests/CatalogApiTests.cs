using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrderFlow.Modules.Catalog.Persistence;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Api.IntegrationTests;

public sealed class CatalogApiTests : IAsyncLifetime
{
    private readonly string _schema = "test_" + Guid.NewGuid().ToString("N");
    private readonly string _baseConnection = TestDatabase.ConnectionString();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string Connection => new NpgsqlConnectionStringBuilder(_baseConnection) { SearchPath = _schema, Pooling = false }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(_baseConnection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand($"CREATE SCHEMA {_schema}", connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        _factory = CreateFactory(Connection);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync(TestContext.Current.CancellationToken);
        }
        _client = _factory.CreateClient();
    }

    private static WebApplicationFactory<Program> CreateFactory(string connection) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Catalog", connection);
        });

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await using var connection = new NpgsqlConnection(_baseConnection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand($"DROP SCHEMA {_schema} CASCADE", connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Create_returns_normalized_persisted_product_and_location()
    {
        var response = await _client.PostAsJsonAsync("/api/products", new { sku = " abc-1 ", name = " Keyboard ", price = 199.90m }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("ABC-1", product.GetProperty("sku").GetString());
        Assert.Equal("Keyboard", product.GetProperty("name").GetString());
        Assert.Equal(199.90m, product.GetProperty("price").GetDecimal());
        var fetched = await _client.GetAsync(response.Headers.Location, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        Assert.Equal(product.GetProperty("id").GetGuid(), (await fetched.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Empty_catalog_returns_empty_page()
    {
        var response = await _client.GetAsync("/api/products", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, page.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task List_is_paged_in_sku_order()
    {
        foreach (var sku in new[] { "C", "A", "B" })
            Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/products", new { sku, name = sku, price = 1m }, cancellationToken: TestContext.Current.CancellationToken)).StatusCode);
        var page = await _client.GetFromJsonAsync<JsonElement>("/api/products?page=2&pageSize=1&unused=value", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal("B", page.GetProperty("items")[0].GetProperty("sku").GetString());
        var beyond = await _client.GetFromJsonAsync<JsonElement>("/api/products?page=20&pageSize=1", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, beyond.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"sku\":null,\"name\":null,\"price\":null}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":0}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":1.001}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":100000000}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":\"1.00\"}")]
    [InlineData("{invalid")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":1.000000000000000000000000000001}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":99999999.9900000000000000000001}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"Name\",\"price\":1e-3}")]
    [InlineData("{\"sku\":\"ABC\",\"name\":\"A\\u0000B\",\"price\":1}")]
    public async Task Invalid_request_returns_problem_and_does_not_persist(string json)
    {
        var response = await _client.PostAsync("/api/products", new StringContent(json, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var page = await _client.GetFromJsonAsync<JsonElement>("/api/products", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=abc")]
    [InlineData("page=2147483647&pageSize=100")]
    public async Task Invalid_pagination_returns_400(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/products?" + query, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Missing_product_returns_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/products/{Guid.NewGuid()}", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_equivalent_skus_create_exactly_one_row()
    {
        var results = await Task.WhenAll(
            _client.PostAsJsonAsync("/api/products", new { sku = " abc ", name = "First", price = 1m }, cancellationToken: TestContext.Current.CancellationToken),
            _client.PostAsJsonAsync("/api/products", new { sku = "ABC", name = "Second", price = 2m }, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
        var page = await _client.GetFromJsonAsync<JsonElement>("/api/products", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Readiness_requires_current_migrations_and_existing_tables()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var command = new NpgsqlCommand("DROP TABLE products CASCADE", connection))
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Readiness_rejects_empty_schema()
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var command = new NpgsqlCommand("DROP TABLE IF EXISTS products CASCADE; DROP TABLE IF EXISTS \"__EFMigrationsHistory\"", connection))
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Readiness_rejects_outdated_migration_history()
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var command = new NpgsqlCommand("DELETE FROM \"__EFMigrationsHistory\"", connection))
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Database_outage_preserves_liveness_and_sanitizes_errors(bool includePassword)
    {
        var unreachable = new NpgsqlConnectionStringBuilder(Connection) { Port = 1, Timeout = 1, Pooling = false, Password = includePassword ? "synthetic-sanitization-sentinel" : null };
        await using var factory = CreateFactory(unreachable.ConnectionString);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode);
        var response = await client.GetAsync("/api/products", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (unreachable.Password is { Length: > 0 } password)
            Assert.False(body.Contains(password, StringComparison.Ordinal), "Responses must not include configured secrets.");
        Assert.DoesNotContain("Npgsql", body);
    }

    [Theory]
    [InlineData("1e-2", "0.01")]
    [InlineData("10e-3", "0.01")]
    [InlineData("123e-2", "1.23")]
    [InlineData("1.2300000000000000000000000000000000", "1.23")]
    public async Task Exact_numeric_values_are_preserved(string jsonPrice, string expectedPrice)
    {
        var json = "{\"sku\":\"NUMERIC\",\"name\":\"Numeric probe\",\"price\":" + jsonPrice + "}";
        var response = await _client.PostAsync("/api/products", new StringContent(json, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(decimal.Parse(expectedPrice, System.Globalization.CultureInfo.InvariantCulture), product.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Openapi_describes_products_and_errors()
    {
        var response = await _client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: TestContext.Current.CancellationToken);
        var post = doc.GetProperty("paths").GetProperty("/api/products").GetProperty("post");
        Assert.True(post.GetProperty("responses").TryGetProperty("409", out _));
        Assert.True(post.GetProperty("responses").TryGetProperty("400", out _));
    }
}

internal static class TestDatabase
{
    public static string ConnectionString()
    {
        var value = Environment.GetEnvironmentVariable("ORDERFLOW_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set ORDERFLOW_TEST_CONNECTION to the isolated PostgreSQL test service.");
        var builder = new NpgsqlConnectionStringBuilder(value);
        var expectedPort = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" ? 5432 : 55433;
        if (builder.Database != "orderflow_test" || builder.Username != "orderflow_test" ||
            builder.Host is not ("localhost" or "127.0.0.1") || builder.Port != expectedPort)
            throw new InvalidOperationException("Refusing non-OrderFlow-test database. No development or remote database is allowed.");
        return builder.ConnectionString;
    }
}
