using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SAFinal.Server.Models;
using SAFinal.Server.Services;

namespace SAFinal.Server.Controllers;

[ApiController]
[Authorize]
[Route("api/enrollments")]
public class EnrollmentsController(EnrollmentService enrollments, UserManager<Student> users) : StudentControllerBase(users)
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await enrollments.ListAsync(await CurrentStudentAsync(), ct));

    [HttpPost]
    public async Task<IActionResult> Create(EnrollmentCreateRequest req, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await enrollments.CreateAsync(await CurrentStudentAsync(), req, ct));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, EnrollmentUpdateRequest req, CancellationToken ct) =>
        Ok(await enrollments.UpdateAsync(await CurrentStudentAsync(), id, req, ct));

    [HttpPut("{id:int}/credit-transfer")]
    public async Task<IActionResult> SetCreditTransfer(int id, CreditTransferRequest req, CancellationToken ct) =>
        Ok(await enrollments.SetCreditTransferAsync(await CurrentStudentAsync(), id, req, ct));

    [HttpDelete("{id:int}/credit-transfer")]
    public async Task<IActionResult> ClearCreditTransfer(int id, CancellationToken ct) =>
        Ok(await enrollments.ClearCreditTransferAsync(await CurrentStudentAsync(), id, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await enrollments.DeleteAsync(await CurrentStudentAsync(), id, ct);
        return NoContent();
    }
}
