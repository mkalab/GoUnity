using GoServer.Models;
using GoServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace GoServer.Controllers;

[ApiController]
[Route("api/account")]
public class AccountController(UserService userSvc) : ControllerBase
{
    [HttpPost("create")]
    public async Task<IActionResult> Create([FromBody] CreateAccountRequest req)
    {
        if (req == null || string.IsNullOrWhiteSpace(req.Username) ||
            req.Username.Length < 3 || req.Username.Length > 15 ||
            !System.Text.RegularExpressions.Regex.IsMatch(req.Username, "^[a-zA-Z0-9]+$"))
        {
            return BadRequest("Tên cần 3-15 ký tự, chỉ chứa chữ và số");
        }

        try
        {
            var (player, passcode) = await userSvc.CreateAccountAsync(req.Username);
            return Ok(new
            {
                id = player.Id,
                username = player.Username,
                rating = player.Rating,
                passcode
            });
        }
        catch (UsernameTakenException)
        {
            return Conflict("Tên đã tồn tại");
        }
    }

    [HttpGet("{userId:guid}")]
    public async Task<IActionResult> GetProfile(Guid userId)
    {
        var player = await userSvc.GetByIdAsync(userId);
        return player == null ? NotFound("Tài khoản không tồn tại") : Ok(player);
    }

    [HttpPost("{userId:guid}/recovery-code")]
    public async Task<IActionResult> GenerateRecoveryCode(Guid userId)
    {
        if (!await userSvc.ValidateUserIdAsync(userId))
            return NotFound("Tài khoản không tồn tại");

        var code = await userSvc.GenerateRecoveryCodeAsync(userId);
        return Ok(new { recoveryCode = code });
    }

    [HttpPost("recover")]
    public async Task<IActionResult> Recover([FromBody] RecoverAccountRequest req)
    {
        var player = await userSvc.RecoverAccountAsync(req.RecoveryCode);
        return player == null
            ? Unauthorized("Recovery code không đúng hoặc đã hết hiệu lực")
            : Ok(player);
    }

    [HttpPut("{userId:guid}/avatar")]
    public async Task<IActionResult> UpdateAvatar(Guid userId, [FromBody] UpdateAvatarRequest req)
    {
        if (!await userSvc.ValidateUserIdAsync(userId))
            return NotFound("Tài khoản không tồn tại");

        try
        {
            await userSvc.UpdateAvatarAsync(userId, req.AvatarId);
            return Ok();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}