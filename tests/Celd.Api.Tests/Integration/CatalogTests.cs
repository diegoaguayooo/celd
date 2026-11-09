using System.Net;
using System.Net.Http.Json;
using Celd.Api.Contracts;
using Celd.Api.Errors;
using Celd.Api.Tests.Infrastructure;
using Xunit;

namespace Celd.Api.Tests.Integration;

[Collection("postgres")]
public class CatalogTests(PostgresFixture fixture)
{
    private static async Task<List<EquipmentSummary>> ListAsync(ApiClient client, string query = "") =>
        (await client.Http.GetFromJsonAsync<List<EquipmentSummary>>("/api/equipment" + query))!;

    [Fact(DisplayName = "IT-CAT-01 lista pública, búsqueda sin mayúsculas, filtro de categoría, combinación y vacío")]
    public async Task List_search_and_filter()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var visitor = app.NewClient();

        var all = await ListAsync(visitor);
        Assert.True(all.Count >= 6);
        Assert.All(all, i => Assert.True(i.Available));
        Assert.Equal(all.Count, all.Select(i => i.AssetCode).Distinct().Count());

        var lower = await ListAsync(visitor, "?search=camera");
        var upper = await ListAsync(visitor, "?search=CAMERA");
        Assert.Equal(2, lower.Count);
        Assert.Equal(lower.Select(i => i.Id), upper.Select(i => i.Id));

        Assert.Equal(2, (await ListAsync(visitor, "?category=laptop")).Count);
        var combined = await ListAsync(visitor, "?search=air&category=Laptop");
        Assert.Equal("LAP-02", Assert.Single(combined).AssetCode);

        Assert.Empty(await ListAsync(visitor, "?search=zzz-no-match"));
        Assert.Empty(await ListAsync(visitor, "?search=%25"));   // "%" literal, no comodín

        // La disponibilidad refleja el estado persistido (BR-RES-007, DR-006).
        var student = await app.LoginAsync("student1");
        await student.ReserveOkAsync(await app.ItemIdAsync("CAM-01"));
        var after = await ListAsync(visitor);
        Assert.False(after.Single(i => i.AssetCode == "CAM-01").Available);
        Assert.True(after.Single(i => i.AssetCode == "CAM-02").Available);
    }

    [Fact(DisplayName = "IT-CAT-02 detalle público; item inexistente → 404 ProblemDetails")]
    public async Task Detail_and_not_found()
    {
        await using var app = await CeldApp.StartAsync(fixture);
        var visitor = app.NewClient();
        var id = await app.ItemIdAsync("PRJ-01");

        var detail = await visitor.Http.GetFromJsonAsync<EquipmentDetail>($"/api/equipment/{id}");
        Assert.Equal("PRJ-01", detail!.AssetCode);
        Assert.False(string.IsNullOrWhiteSpace(detail.Description));
        Assert.True(detail.Available);

        await Asserts.ProblemAsync(await visitor.GetAsync($"/api/equipment/{Guid.NewGuid()}"), HttpStatusCode.NotFound, Problems.NotFound);
    }
}
