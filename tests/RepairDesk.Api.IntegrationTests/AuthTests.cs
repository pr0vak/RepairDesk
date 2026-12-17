using RepairDesk.Api.Contracts.Auth;
using RepairDesk.Api.IntegrationTests.Infrastructure;
using System.Net;
using System.Net.Http.Json;

namespace RepairDesk.Api.IntegrationTests;

public class AuthTests(RepairDeskWebApplicationFactory factory) : IClassFixture<RepairDeskWebApplicationFactory>
{
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsAccessToken()
    {
        using var client = factory.CreateClient();

        var request = new LoginRequest
        {
            Login = "anna",
            Password = TestUsers.AnnaPassword
        };

        using var response = await client.PostAsJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<LoginResponse>();

        Assert.NotNull(result);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
    }

    [Theory]
    [InlineData("anna", "WrongPassword123!")]
    [InlineData("unknown", "Password123!")]
    public async Task Login_WithInvalidCredentials_ReturnsUnauthorized(string login, string password)
    {
        using var client = factory.CreateClient();

        var request = new LoginRequest
        {
            Login = login,
            Password = password
        };

        using var response = await client.PostAsJsonAsync("/api/auth/login", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
