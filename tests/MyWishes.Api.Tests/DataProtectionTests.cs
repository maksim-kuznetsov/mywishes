using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace MyWishes.Api.Tests;

public class DataProtectionTests
{
    [Fact]
    public void Keys_are_persisted_to_configured_path()
    {
        var keysDir = Directory.CreateTempSubdirectory("mywishes-keys").FullName;
        try
        {
            using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(b => b
                    .UseEnvironment("Development")
                    .UseSetting("ConnectionStrings:Default",
                        "Host=localhost;Port=5432;Database=x;Username=x;Password=x")
                    .UseSetting("DataProtection:KeysPath", keysDir));

            var provider = factory.Services.GetRequiredService<IDataProtectionProvider>();
            provider.CreateProtector("test").Protect("payload");

            Assert.NotEmpty(Directory.GetFiles(keysDir, "*.xml"));
        }
        finally
        {
            Directory.Delete(keysDir, recursive: true);
        }
    }
}
