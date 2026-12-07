using System.Net;
using System.Net.Http.Json;
using API.Endpoints;
using Contracts.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tests.API.Integration;

/// <summary>
/// The first thing a new user does: register, then log in from a fresh client and read /me.
/// </summary>
internal static class AuthFlow
{
    public static async Task RegisterThenLoginAsync(WebApplicationFactory<Program> app)
    {
        var credentials = new { Email = $"user-{Guid.NewGuid():N}@example.com", Password = "secret1" };

        using var registerClient = app.CreateClient();
        using var register = await registerClient.PostAsJsonAsync(ApiRoute.Auth.RegisterPath, credentials);
        Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.OK), await register.Content.ReadAsStringAsync());

        using var loginClient = app.CreateClient();
        using var login = await loginClient.PostAsJsonAsync(ApiRoute.Auth.LoginPath, credentials);
        Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK), await login.Content.ReadAsStringAsync());
        var user = await login.Content.ReadFromJsonAsync<UserInfo>();

        using var me = await loginClient.GetAsync(ApiRoute.Auth.MePath);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(user?.Email, Is.EqualTo(credentials.Email));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
    }
}
