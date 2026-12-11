using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using VietFilm.Controllers;
using VietFilm.Models;
using VietFilm.Services;
using Xunit;

namespace VietFilm.Tests;

public sealed class AuditRegressionTests
{
    [Fact]
    public void BuildPublishedIdsFilter_RendersObjectIdsNotStrings()
    {
        var oid = ObjectId.GenerateNewId();
        var filter = MovieService.BuildPublishedIdsFilter([oid.ToString(), "invalid-id"]);
        var reg = BsonSerializer.SerializerRegistry;
        var json = filter.Render(new RenderArgs<Movie>(reg.GetSerializer<Movie>(), reg)).ToJson();

        Assert.Contains($"\"$oid\" : \"{oid}\"", json);
        Assert.DoesNotContain("invalid-id", json);
        Assert.Contains("\"published\" : true", json);
    }

    [Fact]
    public void MediaController_Poster_BlocksSvgXssAndSetsSecurityHeaders()
    {
        var controller = new MediaController
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = Assert.IsType<ContentResult>(controller.Poster("bad</text><script>alert(1)</script>"));
        var svg = result.Content ?? "";

        Assert.DoesNotContain("<script>", svg, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert(1)", svg, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Contains("default-src 'none'", controller.Response.Headers["Content-Security-Policy"].ToString());
    }

    [Fact]
    public void GraphService_SplitDirectors_SplitsCoDirectorsForGraphLinks()
    {
        var directors = GraphService.SplitDirectors("Trấn Thành, Vũ Ngọc Đãng");
        Assert.Equal(["Trấn Thành", "Vũ Ngọc Đãng"], directors);
    }
}
