using System.Net.Sockets;
using DAL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace Tests.DAL;

[TestFixture]
public class DatabaseMigratorTests
{
    // Port 1 is closed, so the connection is refused at once: the same transient error as a
    // PostgreSQL that is still starting.
    private const string UnreachablePostgres = "Host=127.0.0.1;Port=1;Database=x;Username=x;Password=x;Timeout=2";

    private Mock<ILogger> _logger = null!;

    [SetUp]
    public void SetUp()
    {
        _logger = new Mock<ILogger>();
        _logger.Setup(static l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
    }

    [Test]
    public async Task MigrateAsync_InMemoryDatabase_LeavesItAlone()
    {
        await using var context = new TourPlannerContext(new DbContextOptionsBuilder<TourPlannerContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

        await DatabaseMigrator.MigrateAsync(context.Database, 3, TimeSpan.Zero, _logger.Object);

        VerifyRetryWarnings(Times.Never());
    }

    [Test]
    public async Task MigrateAsync_UnreachablePostgres_RetriesThenThrows()
    {
        await using var context = new TourPlannerContext(new DbContextOptionsBuilder<TourPlannerContext>()
            .UseNpgsql(UnreachablePostgres)
            .Options);

        Assert.That(
            () => DatabaseMigrator.MigrateAsync(context.Database, 3, TimeSpan.Zero, _logger.Object),
            Throws.InstanceOf<NpgsqlException>());
        VerifyRetryWarnings(Times.Exactly(2));
    }

    [Test]
    public async Task RetryWhileUnavailableAsync_TransientFailureThenSuccess_Retries()
    {
        var calls = 0;

        await DatabaseMigrator.RetryWhileUnavailableAsync(
            _ => ++calls == 1 ? Task.FromException(TransientFailure()) : Task.CompletedTask,
            3, TimeSpan.Zero, _logger.Object, CancellationToken.None);

        Assert.That(calls, Is.EqualTo(2));
        VerifyRetryWarnings(Times.Once());
    }

    [Test]
    public void RetryWhileUnavailableAsync_NonTransientFailure_ThrowsWithoutRetry()
    {
        var calls = 0;

        Assert.That(
            () => DatabaseMigrator.RetryWhileUnavailableAsync(
                _ =>
                {
                    calls++;
                    return Task.FromException(new InvalidOperationException("broken migration"));
                },
                3, TimeSpan.Zero, _logger.Object, CancellationToken.None),
            Throws.InvalidOperationException);
        Assert.That(calls, Is.EqualTo(1));
        VerifyRetryWarnings(Times.Never());
    }

    private static IEnumerable<TestCaseData> TransientCases()
    {
        yield return new TestCaseData(null, false).SetName("IsTransient_Null_False");
        yield return new TestCaseData(TransientFailure(), true).SetName("IsTransient_RefusedConnection_True");
        yield return new TestCaseData(new NpgsqlException("syntax error"), false).SetName("IsTransient_PermanentDbError_False");
        yield return new TestCaseData(new InvalidOperationException("retries exhausted", TransientFailure()), true)
            .SetName("IsTransient_WrappedTransientError_True");
        yield return new TestCaseData(new InvalidOperationException("other"), false).SetName("IsTransient_OtherError_False");
    }

    [TestCaseSource(nameof(TransientCases))]
    public void IsTransient_ClassifiesFailures(Exception? exception, bool expected)
    {
        Assert.That(DatabaseMigrator.IsTransient(exception), Is.EqualTo(expected));
    }

    private static NpgsqlException TransientFailure()
    {
        return new NpgsqlException("Failed to connect", new SocketException((int)SocketError.ConnectionRefused));
    }

    private void VerifyRetryWarnings(Times times)
    {
        _logger.Verify(
            static l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }
}
