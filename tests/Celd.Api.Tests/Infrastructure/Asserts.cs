using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Celd.Api.Tests.Infrastructure;

public static class Asserts
{
    /// <summary>FR-ERR-001: código HTTP + ProblemDetails con el "type" estable de la categoría.</summary>
    public static async Task<ProblemDetails> ProblemAsync(HttpResponseMessage response, HttpStatusCode status, string type)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal((int)status, problem!.Status);
        Assert.Equal(type, problem.Type);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
        return problem;
    }
}
