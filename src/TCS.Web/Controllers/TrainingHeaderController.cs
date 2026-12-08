using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TCS.Core.DTOs.Requests;
using TCS.Core.Interfaces;
using TCS.Web.Filters;

namespace TCS.Web.Controllers;

[ApiController]
[Route("api/training-headers")]
[Authorize]
public class TrainingHeaderApiController : ControllerBase
{
    private readonly ITrainingService _svc;
    public TrainingHeaderApiController(ITrainingService svc) => _svc = svc;

    // 「檢視附件」動作：決定能否看到／篩選／寫入雲端證照檔案 ID（守門邏輯在 TrainingService）
    private bool CanViewAttachment => User.HasAction(TcsActions.ViewAttachment);

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? employeeId,
        [FromQuery] string? licenseType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] TrainingSearchQuery? query = null,
        CancellationToken ct = default)
        => Ok(await _svc.GetHeadersAsync(employeeId, licenseType, page, pageSize, query, CanViewAttachment, ct));

    [HttpGet("{employeeId}/{licenseType}")]
    public async Task<IActionResult> GetById(string employeeId, string licenseType, CancellationToken ct = default)
    {
        try { return Ok(await _svc.GetHeaderAsync(employeeId, licenseType, CanViewAttachment, ct)); }
        catch (KeyNotFoundException) { return NotFound(); }
    }

    [HttpPost]
    [RequireAction("新增")]
    public async Task<IActionResult> Create([FromBody] CreateTrainingHeaderRequest req, CancellationToken ct = default)
    {
        try { return StatusCode(201, await _svc.CreateHeaderAsync(req, CanViewAttachment, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }   // 證照檔案格式錯誤
    }

    [HttpPut("{employeeId}/{licenseType}")]
    [RequireAction("修改")]
    public async Task<IActionResult> Update(string employeeId, string licenseType, [FromBody] UpdateTrainingHeaderRequest req, CancellationToken ct = default)
    {
        try { return Ok(await _svc.UpdateHeaderAsync(req, CanViewAttachment, ct)); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }   // 證照檔案格式錯誤
    }

    [HttpDelete("{employeeId}/{licenseType}")]
    [RequireAction("刪除")]
    public async Task<IActionResult> Delete(string employeeId, string licenseType, CancellationToken ct = default)
    {
        try { await _svc.DeleteHeaderAsync(employeeId, licenseType, ct); return NoContent(); }
        catch (KeyNotFoundException) { return NotFound(); }
    }
}
