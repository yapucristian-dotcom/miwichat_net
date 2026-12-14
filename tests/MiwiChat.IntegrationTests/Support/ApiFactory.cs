using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace MiwiChat.IntegrationTests.Support;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = TestJwt.Issuer,
                ["Jwt:Audience"] = TestJwt.Audience,
                ["Jwt:SigningKey"] = TestJwt.SigningKey,
                ["Jwt:RequireHttpsMetadata"] = "false",
                ["Database:Provider"] = "Postgres",
                ["Database:ConnectionString"] = "Host=127.0.0.1;Port=5432;Database=miwichat;Username=postgres;Password=postgres",
                ["Database:ApplySchema"] = "false",
                ["Redis:ConnectionString"] = "127.0.0.1:6379,abortConnect=false,connectTimeout=200",
                ["Cors:AllowedOrigins:0"] = "http://localhost:5173",
                ["Swagger:Enabled"] = "false"
            });
        });
    }
}
