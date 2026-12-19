using Microsoft.AspNetCore.Mvc;
using Hagigabestyle.API.Services;

namespace Hagigabestyle.API.Controllers;

[ApiController]
public class SeoController : ControllerBase
{
    private readonly SeoService _seo;

    public SeoController(SeoService seo) => _seo = seo;

    [HttpGet("/robots.txt")]
    public IActionResult Robots()
    {
        return Content(_seo.BuildRobotsTxt(), "text/plain; charset=utf-8");
    }

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap()
    {
        var xml = await _seo.BuildSitemapXmlAsync();
        return Content(xml, "application/xml; charset=utf-8");
    }
}
