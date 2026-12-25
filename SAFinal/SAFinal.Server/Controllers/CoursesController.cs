using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CoursesController(CourseCatalog catalog, GeneralEdCatalog generalEd) : ControllerBase
{
    /// <summary>GET /api/courses：最新學期的學期資訊、系所清單與全部開課（含上課節次）。</summary>
    [HttpGet]
    [ResponseCache(Duration = 600)]
    public ContentResult Get() => Content(catalog.Json, "application/json; charset=utf-8");

    /// <summary>GET /api/courses/general-ed：通識領域對照（開課序號 → 領域）與兩套通識架構的領域、課名清單、每學期上限。免登入。</summary>
    [HttpGet("general-ed")]
    [ResponseCache(Duration = 600)]
    public GeneralEdResponse GetGeneralEd() => generalEd.Response;
}
