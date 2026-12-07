using DAL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Tests.API.Integration;

[TestFixture]
public class InMemoryHostTests
{
    private TourPlannerApplication _app = null!;

    [SetUp]
    public void SetUp()
    {
        _app = new TourPlannerApplication();
    }

    [TearDown]
    public void TearDown()
    {
        _app.Dispose();
    }

    [Test]
    public void TestHost_ResolvesInMemoryContext()
    {
        using var scope = _app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TourPlannerContext>();

        Assert.That(context.Database.IsInMemory(), Is.True);
    }

    [Test]
    public async Task RegisterThenLogin_NewUser_Succeeds()
    {
        await AuthFlow.RegisterThenLoginAsync(_app);
    }
}
