using System.Security;
using Microsoft.AspNetCore.Mvc;
using VietFilm.Utilities;

namespace VietFilm.Controllers;

[ApiController]
public sealed class MediaController : ControllerBase
{

    [HttpGet("media/favicon.svg")]
    public IActionResult Favicon() => Svg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'><rect width='64' height='64' rx='14' fill='#e63946'/><path d='M13 14h11l8 27 8-27h11L38 51H26z' fill='#fff'/></svg>");

    [HttpGet("media/poster/{slug}.svg")]
    public IActionResult Poster(string slug)
    {
        var t = Theme(slug);
        return Svg($"""<svg xmlns="http://www.w3.org/2000/svg" width="600" height="900" viewBox="0 0 600 900"><defs><linearGradient id="g"><stop stop-color="{t[0]}"/><stop offset="1" stop-color="{t[1]}"/></linearGradient></defs><rect width="600" height="900" fill="url(#g)"/><circle cx="465" cy="175" r="210" fill="none" stroke="#fff" stroke-opacity=".11"/><circle cx="465" cy="175" r="145" fill="none" stroke="#fff" stroke-opacity=".08" stroke-width="34"/><path d="M0 675 C135 605 220 745 360 675 S520 615 600 670 V900 H0Z" fill="#05070b" fill-opacity=".63"/><text x="54" y="660" fill="#fff" font-family="Arial" font-size="24" font-weight="700">VIETFILM</text><text x="54" y="730" fill="#fff" font-family="Arial" font-size="48" font-weight="800">{t[2]}</text><text x="56" y="780" fill="#fff" fill-opacity=".74" font-family="Arial" font-size="20">{t[3]}</text><rect x="54" y="820" width="78" height="7" rx="3" fill="{t[1]}"/></svg>""");
    }

    [HttpGet("media/banner/{slug}.svg")]
    public IActionResult Banner(string slug)
    {
        var t = Theme(slug);
        return Svg($"""<svg xmlns="http://www.w3.org/2000/svg" width="1800" height="760"><defs><linearGradient id="g"><stop stop-color="{t[0]}"/><stop offset=".58" stop-color="{t[1]}"/><stop offset="1" stop-color="#090b10"/></linearGradient></defs><rect width="1800" height="760" fill="url(#g)"/><circle cx="1360" cy="250" r="330" fill="none" stroke="#fff" stroke-opacity=".11"/><circle cx="1360" cy="250" r="235" fill="none" stroke="#fff" stroke-opacity=".06" stroke-width="58"/><path d="M800 760 C1080 480 1400 720 1800 420 V760Z" fill="#05070b" fill-opacity=".35"/><text x="1190" y="635" fill="#fff" fill-opacity=".16" font-family="Arial" font-size="92" font-weight="800">{t[2]}</text></svg>""");
    }

    private static string[] Theme(string slug)
    {
        var safeSlug = TextHelper.Slugify(TextHelper.Clean(slug, 80));
        var rawTitle = string.IsNullOrWhiteSpace(safeSlug) ? "PHIM VIỆT" : safeSlug.Replace("-", " ").ToUpperInvariant();
        var title = SecurityElement.Escape(rawTitle) ?? "PHIM VIỆT";
        return ["#182235", "#385985", title, "VIETFILM"];
    }
    private ContentResult Svg(string content)
    {
        Response.Headers.CacheControl = "public,max-age=86400";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'";
        return Content(content, "image/svg+xml; charset=utf-8");
    }
}
