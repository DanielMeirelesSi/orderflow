using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrderFlow.Modules.Catalog.Persistence;
using OrderFlow.Modules.Inventory.Persistence;

namespace OrderFlow.Api.IntegrationTests;

public sealed class InventoryApiTests : IAsyncLifetime
{
    private readonly string _schema = "inventory_" + Guid.NewGuid().ToString("N");
    private readonly string _baseConnection = TestDatabase.ConnectionString();
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private string Connection => new NpgsqlConnectionStringBuilder(_baseConnection) { SearchPath = _schema, ApplicationName = _schema, Pooling = false }.ConnectionString;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var connection = new NpgsqlConnection(_baseConnection);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand($"CREATE SCHEMA {_schema}", connection);
        await command.ExecuteNonQueryAsync(Ct);
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Catalog", Connection);
        });
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(Ct);
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync(Ct);
        }
        _client = _factory.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await using var connection = new NpgsqlConnection(_baseConnection);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand($"DROP SCHEMA {_schema} CASCADE", connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<Guid> Product()
    {
        var response = await _client.PostAsJsonAsync("/api/products", new { sku = Guid.NewGuid().ToString("N"), name = "Stock test", price = 1m }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Existing_product_starts_with_zero_inventory()
    {
        var id = await Product();
        var response = await _client.GetAsync($"/api/inventory/products/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stock = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(id, stock.GetProperty("productId").GetGuid());
        Assert.Equal(0, stock.GetProperty("physical").GetInt32());
        Assert.Equal(0, stock.GetProperty("reserved").GetInt32());
        Assert.Equal(0, stock.GetProperty("available").GetInt32());
    }

    private async Task<HttpResponseMessage> Write(string path, object? body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString("N"));
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request, Ct);
    }

    private async Task Receipt(Guid product, int quantity)
        => Assert.Equal(HttpStatusCode.OK, (await Write($"/api/inventory/products/{product}/receipts", new { quantity })).StatusCode);

    private async Task<JsonElement> Reserve(Guid product, int quantity)
    {
        var response = await Write("/api/inventory/reservations", new { productId = product, quantity });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct));
    }

    private async Task Sql(string sql)
    {
        await using var connection = new NpgsqlConnection(Connection);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task Balance(Guid product, int physical, int reserved)
    {
        var stock = await _client.GetFromJsonAsync<JsonElement>($"/api/inventory/products/{product}", Ct);
        Assert.Equal(physical, stock.GetProperty("physical").GetInt32());
        Assert.Equal(reserved, stock.GetProperty("reserved").GetInt32());
        Assert.Equal(physical - reserved, stock.GetProperty("available").GetInt32());
        Assert.Equal(0, await Scalar("SELECT count(*) FROM inventory_stock WHERE physical < 0 OR reserved < 0 OR reserved > physical"));
        Assert.Equal(reserved, await Scalar($"SELECT COALESCE(sum(quantity),0) FROM inventory_reservations WHERE product_id='{product}' AND status='active'"));
        Assert.Equal(physical, await Scalar($"SELECT COALESCE(sum(physical_delta),0) FROM inventory_movements WHERE product_id='{product}'"));
        Assert.Equal(reserved, await Scalar($"SELECT COALESCE(sum(reserved_delta),0) FROM inventory_movements WHERE product_id='{product}'"));
    }

    private async Task<HttpResponseMessage[]> Race(string lockSql, int participants, Func<Task<HttpResponseMessage>[]> requests)
    {
        await using var blocker = new NpgsqlConnection(Connection);
        await blocker.OpenAsync(Ct);
        await using var transaction = await blocker.BeginTransactionAsync(Ct);
        await using (var command = new NpgsqlCommand(lockSql, blocker, transaction))
            await command.ExecuteNonQueryAsync(Ct);
        var tasks = requests();
        var timer = Stopwatch.StartNew();
        long blocked = 0;
        while (timer.Elapsed < TimeSpan.FromSeconds(20))
        {
            blocked = await Scalar($"SELECT count(DISTINCT pid) FROM pg_stat_activity WHERE application_name='{_schema}' AND wait_event_type='Lock'");
            if (blocked >= participants) break;
            await Task.Delay(20, Ct);
        }
        await transaction.CommitAsync(Ct);
        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(30), Ct);
        Assert.True(blocked >= participants, $"Expected {participants} independent blocked PostgreSQL sessions; observed {blocked}.");
        return results;
    }

    [Theory]
    [InlineData(5, 4, 2, 1, 4)]
    [InlineData(1, 1, 16, 1, 1)]
    [InlineData(12, 3, 4, 4, 12)]
    public async Task Concurrent_reservations_respect_available_units(int physical, int quantity, int participants, int successes, int reserved)
    {
        var product = await Product();
        await Receipt(product, physical);
        var responses = await Race($"SELECT product_id FROM inventory_stock WHERE product_id='{product}' FOR UPDATE", participants,
            () => Enumerable.Range(0, participants).Select(_ => Write("/api/inventory/reservations", new { productId = product, quantity })).ToArray());
        Assert.Equal(successes, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(participants - successes, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        await Balance(product, physical, reserved);
        Assert.Equal(successes + 1, await Scalar("SELECT count(*) FROM inventory_movements"));
    }

    [Fact]
    public async Task Simultaneous_duplicate_reservations_replay_one_effect_and_original_response()
    {
        var product = await Product();
        await Receipt(product, 3);
        var key = Guid.NewGuid().ToString("N");
        var responses = await Race($"SELECT product_id FROM inventory_stock WHERE product_id='{product}' FOR UPDATE", 12,
            () => Enumerable.Range(0, 12).Select(_ => Write("/api/inventory/reservations", new { productId = product, quantity = 2 }, key)).ToArray());
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var bodies = await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync(Ct)));
        Assert.Single(bodies.Distinct());
        Assert.Single(responses.Select(r => r.Headers.Location?.ToString()).Distinct());
        var id = JsonDocument.Parse(bodies[0]).RootElement.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Write($"/api/inventory/reservations/{id}/confirm", null)).StatusCode);
        var replay = await Write("/api/inventory/reservations", new { productId = product, quantity = 2 }, key);
        Assert.Equal(bodies[0], await replay.Content.ReadAsStringAsync(Ct));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM inventory_reservations"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM inventory_movements"));
        await Balance(product, 1, 0);
    }

    [Fact]
    public async Task Simultaneous_receipts_with_same_key_are_applied_once()
    {
        var product = await Product();
        await Receipt(product, 1);
        var responses = await Race($"SELECT product_id FROM inventory_stock WHERE product_id='{product}' FOR UPDATE", 8,
            () => Enumerable.Range(0, 8).Select(_ => Write($"/api/inventory/products/{product}/receipts", new { quantity = 4 }, "receipt-race")).ToArray());
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Single((await Task.WhenAll(responses.Select(r => r.Content.ReadAsStringAsync(Ct)))).Distinct());
        await Balance(product, 5, 0);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM inventory_movements"));
    }

    [Fact]
    public async Task Concurrent_key_reuse_with_different_quantity_conflicts()
    {
        var product = await Product();
        await Receipt(product, 5);
        var responses = await Race($"SELECT product_id FROM inventory_stock WHERE product_id='{product}' FOR UPDATE", 2,
            () => new[] { Write("/api/inventory/reservations", new { productId = product, quantity = 1 }, "same"), Write("/api/inventory/reservations", new { productId = product, quantity = 2 }, "same") });
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var winner = await responses.Single(r => r.StatusCode == HttpStatusCode.Created).Content.ReadFromJsonAsync<JsonElement>(Ct);
        await Balance(product, 5, winner.GetProperty("quantity").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Write($"/api/inventory/products/{product}/receipts", new { quantity = 1 }, "same")).StatusCode);
        var other = await Product();
        Assert.Equal(HttpStatusCode.Conflict, (await Write("/api/inventory/reservations", new { productId = other, quantity = winner.GetProperty("quantity").GetInt32() }, "same")).StatusCode);
    }

    [Fact]
    public async Task Concurrent_confirm_and_cancel_have_one_winner_and_atomic_history()
    {
        var product = await Product();
        await Receipt(product, 5);
        var reservation = await Reserve(product, 3);
        var id = reservation.GetProperty("id").GetGuid();
        var responses = await Race($"SELECT id FROM inventory_reservations WHERE id='{id}' FOR UPDATE", 2,
            () => new[] { Write($"/api/inventory/reservations/{id}/confirm", null), Write($"/api/inventory/reservations/{id}/cancel", null) });
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        var winner = await responses.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<JsonElement>(Ct);
        var confirmed = winner.GetProperty("status").GetString() == "confirmed";
        await Balance(product, confirmed ? 2 : 5, 0);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM inventory_movements"));
    }

    [Theory]
    [InlineData("confirm", "cancel", 2)]
    [InlineData("cancel", "confirm", 5)]
    public async Task Repeated_terminal_operations_never_repeat_stock_effects(string action, string incompatible, int physical)
    {
        var product = await Product();
        await Receipt(product, 5);
        var id = (await Reserve(product, 3)).GetProperty("id").GetGuid();
        var responses = await Race($"SELECT id FROM inventory_reservations WHERE id='{id}' FOR UPDATE", 6,
            () => Enumerable.Range(0, 6).Select(index => Write($"/api/inventory/reservations/{id}/{action}", null, index < 3 ? "terminal" : null)).ToArray());
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(HttpStatusCode.Conflict, (await Write($"/api/inventory/reservations/{id}/{incompatible}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Write($"/api/inventory/reservations/{id}/{incompatible}", null, "terminal")).StatusCode);
        await Balance(product, physical, 0);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM inventory_movements"));
    }

    [Fact]
    public async Task Movement_failure_rolls_back_balance_reservation_and_idempotency_claim()
    {
        var product = await Product();
        await Receipt(product, 4);
        await Sql("CREATE FUNCTION reject_movement() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'synthetic failure'; END $$; CREATE TRIGGER reject_movement BEFORE INSERT ON inventory_movements FOR EACH ROW EXECUTE FUNCTION reject_movement()");
        var response = await Write("/api/inventory/reservations", new { productId = product, quantity = 3 }, "rollback");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("synthetic failure", await response.Content.ReadAsStringAsync(Ct));
        await Balance(product, 4, 0);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM inventory_reservations"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM inventory_operations WHERE key='rollback'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM inventory_movements"));
        await Sql("DROP TRIGGER reject_movement ON inventory_movements");
        Assert.Equal(HttpStatusCode.Created, (await Write("/api/inventory/reservations", new { productId = product, quantity = 3 }, "rollback")).StatusCode);
        await Balance(product, 4, 3);
    }

    [Fact]
    public async Task Insufficient_stock_failure_does_not_consume_idempotency_key()
    {
        var product = await Product();
        Assert.Equal(HttpStatusCode.Conflict, (await Write("/api/inventory/reservations", new { productId = product, quantity = 1 }, "retry")).StatusCode);
        await Receipt(product, 1);
        Assert.Equal(HttpStatusCode.Created, (await Write("/api/inventory/reservations", new { productId = product, quantity = 1 }, "retry")).StatusCode);
        await Balance(product, 1, 1);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("{\"quantity\":null}")]
    [InlineData("{\"quantity\":0}")]
    [InlineData("{\"quantity\":-1}")]
    [InlineData("{\"quantity\":1.5}")]
    [InlineData("{\"quantity\":\"1\"}")]
    [InlineData("{\"quantity\":2147483648}")]
    public async Task Invalid_quantity_has_no_effect(string json)
    {
        var product = await Product();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/inventory/products/{product}/receipts") { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        request.Headers.Add("Idempotency-Key", "invalid");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request, Ct)).StatusCode);
        await Balance(product, 0, 0);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM inventory_operations"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bad key")]
    [InlineData("invalid/segment")]
    public async Task Invalid_or_missing_key_rejects_mutation(string? key)
    {
        var product = await Product();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/inventory/products/{product}/receipts") { Content = JsonContent.Create(new { quantity = 1 }) };
        if (key is not null) request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(request, Ct)).StatusCode);
        await Balance(product, 0, 0);
    }

    [Fact]
    public async Task Capacity_overflow_is_rejected_without_partial_receipt()
    {
        var product = await Product();
        await Receipt(product, int.MaxValue);
        Assert.Equal(HttpStatusCode.Conflict, (await Write($"/api/inventory/products/{product}/receipts", new { quantity = 1 })).StatusCode);
        await Balance(product, int.MaxValue, 0);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM inventory_movements"));
    }

    [Fact]
    public async Task Unknown_products_and_reservations_return_404()
    {
        var id = Guid.NewGuid();
        foreach (var suffix in new[] { "", "/reservations", "/movements" })
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/inventory/products/{id}{suffix}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write($"/api/inventory/products/{id}/receipts", new { quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Write("/api/inventory/reservations", new { productId = id, quantity = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/inventory/reservations/{id}", Ct)).StatusCode);
        foreach (var action in new[] { "confirm", "cancel" })
            Assert.Equal(HttpStatusCode.NotFound, (await Write($"/api/inventory/reservations/{id}/{action}", null)).StatusCode);
    }

    [Fact]
    public async Task History_is_paged_and_documents_persisted_transitions()
    {
        var product = await Product();
        await Receipt(product, 4);
        var id = (await Reserve(product, 2)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Write($"/api/inventory/reservations/{id}/cancel", null)).StatusCode);
        var history = await _client.GetFromJsonAsync<JsonElement>($"/api/inventory/products/{product}/movements?page=2&pageSize=1", Ct);
        Assert.Equal(3, history.GetProperty("totalCount").GetInt32());
        Assert.Equal("reserved", history.GetProperty("items")[0].GetProperty("kind").GetString());
        var reservations = await _client.GetFromJsonAsync<JsonElement>($"/api/inventory/products/{product}/reservations", Ct);
        Assert.Equal("cancelled", reservations.GetProperty("items")[0].GetProperty("status").GetString());
        foreach (var path in new[] { "movements", "reservations" })
            foreach (var query in new[] { "page=0", "pageSize=101", "page=2147483647&pageSize=100" })
                Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/inventory/products/{product}/{path}?{query}", Ct)).StatusCode);
        await Balance(product, 4, 0);
    }

    [Fact]
    public async Task Openapi_includes_inventory_commands_and_conflicts()
    {
        var doc = await _client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Ct);
        var command = doc.GetProperty("paths").GetProperty("/api/inventory/reservations").GetProperty("post");
        Assert.True(command.GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(command.GetProperty("responses").TryGetProperty("409", out _));
        Assert.Contains(command.GetProperty("parameters").EnumerateArray(), parameter =>
            parameter.GetProperty("name").GetString() == "Idempotency-Key" && parameter.GetProperty("required").GetBoolean());
        foreach (var name in new[] { "ReceiptRequest", "ReservationRequest" })
        {
            var schema = doc.GetProperty("components").GetProperty("schemas").GetProperty(name);
            Assert.Contains(schema.GetProperty("required").EnumerateArray(), field => field.GetString() == "quantity");
            var quantity = schema.GetProperty("properties").GetProperty("quantity");
            Assert.Equal(JsonValueKind.String, quantity.GetProperty("type").ValueKind);
            Assert.Equal("integer", quantity.GetProperty("type").GetString());
            Assert.Equal(1, quantity.GetProperty("minimum").GetInt32());
            Assert.Equal(int.MaxValue, quantity.GetProperty("maximum").GetInt32());
        }
    }

    [Theory]
    [InlineData("inventory_stock", "reserved")]
    [InlineData("inventory_reservations", "status")]
    [InlineData("inventory_movements", "physical_delta")]
    [InlineData("inventory_operations", "response_body")]
    public async Task Missing_inventory_column_fails_readiness_but_not_liveness(string table, string column)
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready", Ct)).StatusCode);
        await Sql($"ALTER TABLE {table} DROP COLUMN {column} CASCADE");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/live", Ct)).StatusCode);
    }

    [Fact]
    public async Task Foundation_upgrade_preserves_products_and_enables_inventory_only_after_migration()
    {
        await Sql("DROP TABLE inventory_movements; DROP TABLE inventory_reservations; DROP TABLE inventory_stock; DROP TABLE inventory_operations; DROP TABLE \"__InventoryMigrationsHistory\"");
        var id = await Product();
        var before = await _client.GetStringAsync($"/api/products/{id}", Ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", Ct)).StatusCode);
        await using (var scope = _factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<InventoryDbContext>().Database.MigrateAsync(Ct);
        Assert.Equal(before, await _client.GetStringAsync($"/api/products/{id}", Ct));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health/ready", Ct)).StatusCode);
        await Receipt(id, 7);
        await Reserve(id, 2);
        await Balance(id, 7, 2);
        await Sql("DELETE FROM \"__InventoryMigrationsHistory\"");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await _client.GetAsync("/health/ready", Ct)).StatusCode);
    }

    [Fact]
    public async Task Database_constraints_reject_invalid_balance_and_missing_product_identity()
    {
        var product = await Product();
        await Receipt(product, 2);
        var error = await Assert.ThrowsAsync<PostgresException>(() => Sql($"UPDATE inventory_stock SET reserved=3 WHERE product_id='{product}'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        var missing = await Assert.ThrowsAsync<PostgresException>(() => Sql($"INSERT INTO inventory_stock(product_id,physical,reserved) VALUES('{Guid.NewGuid()}',0,0)"));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, missing.SqlState);
        await Balance(product, 2, 0);
    }

    [Fact]
    public async Task Single_connection_pool_supports_receipt_reservation_and_replay()
    {
        var product = await Product();
        var pooled = new NpgsqlConnectionStringBuilder(Connection) { Pooling = true, MaxPoolSize = 1, Timeout = 1, CommandTimeout = 3 }.ConnectionString;
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:Catalog", pooled);
        });
        using var client = factory.CreateClient();
        using var receipt = new HttpRequestMessage(HttpMethod.Post, $"/api/inventory/products/{product}/receipts") { Content = JsonContent.Create(new { quantity = 3 }) };
        receipt.Headers.Add("Idempotency-Key", "single-receipt");
        var received = await client.SendAsync(receipt, Ct);
        Assert.Equal(HttpStatusCode.OK, received.StatusCode);
        var original = await received.Content.ReadAsStringAsync(Ct);
        using var reserve = new HttpRequestMessage(HttpMethod.Post, "/api/inventory/reservations") { Content = JsonContent.Create(new { productId = product, quantity = 2 }) };
        reserve.Headers.Add("Idempotency-Key", "single-reserve");
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(reserve, Ct)).StatusCode);
        using var duplicate = new HttpRequestMessage(HttpMethod.Post, $"/api/inventory/products/{product}/receipts") { Content = JsonContent.Create(new { quantity = 3 }) };
        duplicate.Headers.Add("Idempotency-Key", "single-receipt");
        var replay = await client.SendAsync(duplicate, Ct);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync(Ct));
        await Balance(product, 3, 2);
    }

    [Fact]
    public async Task Cached_response_and_key_conflict_do_not_depend_on_catalog_lookup()
    {
        var product = await Product();
        var response = await Write($"/api/inventory/products/{product}/receipts", new { quantity = 3 }, "historical");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var original = await response.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.Conflict, (await Write($"/api/inventory/products/{Guid.NewGuid()}/receipts", new { quantity = 3 }, "historical")).StatusCode);
        await Sql("ALTER TABLE products RENAME TO unavailable_products");
        var replay = await Write($"/api/inventory/products/{product}/receipts", new { quantity = 3 }, "historical");
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Write($"/api/inventory/products/{product}/receipts", new { quantity = 1 })).StatusCode);
    }

    [Fact]
    public async Task Reservation_without_product_identity_is_invalid_instead_of_missing()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Write("/api/inventory/reservations", new { quantity = 1 })).StatusCode);
    }

    [Theory]
    [InlineData("movements")]
    [InlineData("reservations")]
    public async Task History_count_and_rows_share_one_snapshot_during_concurrent_write(string kind)
    {
        var product = await Product();
        if (kind == "reservations") await Receipt(product, 2);
        var pause = new HistoryPauseInterceptor("inventory_" + kind);
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddDbContext<InventoryDbContext>(options => options.AddInterceptors(pause))));
        using var client = factory.CreateClient();
        var request = client.GetAsync($"/api/inventory/products/{product}/{kind}", Ct);
        try
        {
            await pause.CountRead.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
            if (kind == "reservations") await Reserve(product, 1); else await Receipt(product, 2);
        }
        finally { pause.Continue.TrySetResult(true); }
        var response = await request;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, page.GetProperty("items").GetArrayLength());
        var next = await client.GetFromJsonAsync<JsonElement>($"/api/inventory/products/{product}/{kind}", Ct);
        Assert.Equal(1, next.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, next.GetProperty("items").GetArrayLength());
    }
}

internal sealed class HistoryPauseInterceptor(string table) : DbCommandInterceptor
{
    private int _paused;
    internal TaskCompletionSource<bool> CountRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource<bool> Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("count(*)", StringComparison.OrdinalIgnoreCase) && command.CommandText.Contains(table, StringComparison.Ordinal) && Interlocked.Exchange(ref _paused, 1) == 0)
        {
            CountRead.TrySetResult(true);
            await Continue.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }
        return result;
    }
}
