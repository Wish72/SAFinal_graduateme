using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/thresholds")]
public class ThresholdsController(ThresholdRecordService thresholds, UserManager<Student> users) : StudentControllerBase(users)
{
    [HttpGet("requirements")]
    public async Task<IActionResult> Requirements(CancellationToken ct) =>
        Ok(await thresholds.GetRequirementsAsync(await CurrentStudentAsync(), ct));
}

[ApiController]
[Authorize]
[Route("api/threshold-records")]
public class ThresholdRecordsController(ThresholdRecordService thresholds, UserManager<Student> users) : StudentControllerBase(users)
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await thresholds.ListAsync(await CurrentStudentAsync(), ct));

    [HttpPost]
    public async Task<IActionResult> Create(ThresholdRecordRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await thresholds.CreateAsync(await CurrentStudentAsync(), req, ct));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ThresholdRecordRequest req, CancellationToken ct) =>
        Ok(await thresholds.UpdateAsync(await CurrentStudentAsync(), id, req, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await thresholds.DeleteAsync(await CurrentStudentAsync(), id, ct);
        return NoContent();
    }
}
