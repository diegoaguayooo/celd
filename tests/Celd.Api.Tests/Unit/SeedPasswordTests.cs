using Celd.Api.Data;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Celd.Api.Tests.Unit;

public class SeedPasswordTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact(DisplayName = "UT-CFG-02 (ADR-004) contraseñas demo configuradas de menos de 12 caracteres se reportan; vacías o ausentes no")]
    public void Weak_seed_passwords_are_reported()
    {
        var config = Config(new()
        {
            ["Seed:Student1Password"] = "corta",
            ["Seed:Student2Password"] = "pino-cacao-faro-trigo-47",
            ["Seed:StaffPassword"] = "",
        });

        Assert.Equal(new[] { "Seed:Student1Password" }, Seed.WeakPasswordKeys(config));
        Assert.Empty(Seed.WeakPasswordKeys(Config(new())));
        Assert.Equal(12, Seed.MinPasswordLength);
    }
}
