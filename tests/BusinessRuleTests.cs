using MongoDB.Bson;
using VietFilm.Models;
using VietFilm.Services;
using Xunit;

namespace VietFilm.Tests;

public sealed class BusinessRuleTests
{
    [Fact]
    public void ParseExplain_IndexPlan_ReportsIxscanAndCounters()
    {
        var explain = BsonDocument.Parse("""
            {
              "queryPlanner": { "winningPlan": { "stage": "LIMIT", "inputStage": { "stage": "FETCH",
                  "inputStage": { "stage": "IXSCAN", "indexName": "published_1_viewCount_-1" } } } },
              "executionStats": { "nReturned": 10, "totalKeysExamined": 10, "totalDocsExamined": 10, "executionTimeMillis": 1 }
            }
            """);

        var stats = BenchmarkService.ParseExplain(explain);

        Assert.True(stats.UsesIndex);
        Assert.Equal("LIMIT → FETCH → IXSCAN", stats.Stages);
        Assert.Equal("published_1_viewCount_-1", stats.IndexName);
        Assert.Equal(10, stats.DocsExamined);
    }

    [Fact]
    public void ParseExplain_SbeCollscanPlan_ReportsNoIndex()
    {
        var explain = BsonDocument.Parse("""
            {
              "queryPlanner": { "winningPlan": { "queryPlan": { "stage": "SORT", "inputStage": { "stage": "COLLSCAN" } }, "slotBasedPlan": {} } },
              "executionStats": { "nReturned": 10, "totalKeysExamined": 0, "totalDocsExamined": 50000, "executionTimeMillis": 40 }
            }
            """);

        var stats = BenchmarkService.ParseExplain(explain);

        Assert.False(stats.UsesIndex);
        Assert.Equal("SORT → COLLSCAN", stats.Stages);
        Assert.Equal(50000, stats.DocsExamined);
    }

    [Fact]
    public void LatencyStats_ComputesNearestRankPercentiles()
    {
        var stats = LatencyStats.From([5, 1, 3, 2, 4, 6, 7, 8, 9, 10]);
        Assert.Equal(5.5, stats.AvgMs);
        Assert.Equal(5, stats.P50Ms);
        Assert.Equal(10, stats.P95Ms);
    }

    [Fact]
    public void Restore_OnlyReinsertsUsersMissingFromLiveDatabase()
    {
        var keep = new User { Id = ObjectId.GenerateNewId().ToString(), Email = "a@x.vn", Username = "a" };
        var deleted = new User { Id = ObjectId.GenerateNewId().ToString(), Email = "b@x.vn", Username = "b" };
        var emailTaken = new User { Id = ObjectId.GenerateNewId().ToString(), Email = "C@x.vn", Username = "c-old" };

        var missing = BackupService.SelectMissingUsers(
            [keep, deleted, emailTaken],
            new HashSet<string> { keep.Id },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a@x.vn", "c@x.vn", "new@x.vn" },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a", "c", "new" });

        Assert.Equal([deleted], missing);
    }

    [Fact]
    public void ForgotPassword_UsesSameMessageForAnyEmail()
    {
        Assert.StartsWith("Nếu email này đã đăng ký", VietFilm.Controllers.AuthController.ForgotPasswordSentMessage);
    }
}
