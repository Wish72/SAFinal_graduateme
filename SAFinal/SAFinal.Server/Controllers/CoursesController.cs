using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CoursesController(CourseCatalog catalog) : ControllerBase
{
    /// <summary>GET /api/courses：最新學期的學期資訊、系所清單與全部開課（含上課節次）。</summary>
    [HttpGet]
    [ResponseCache(Duration = 600)]
    public ContentResult Get() => Content(catalog.Json, "application/json; charset=utf-8");
}
