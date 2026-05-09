using Courier.API;
using Courier.API.DTOs;
using Courier.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly AppDbContext _context;
    private readonly IConfiguration _config;

    public AuthController(
        AuthService authService,
        AppDbContext context,
        IConfiguration config)
    {
        _authService = authService;
        _context = context;
        _config = config;
    }

    // ========================= LOGIN =========================
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);

        if (result == null)
            return Unauthorized(new
            {
                message = "Invalid email or password"
            });

        return Ok(result);
    }

    // ========================= REFRESH TOKEN =========================
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(TokenDto dto)
    {
        var token = await _authService.RefreshTokenAsync(dto.RefreshToken);

        if (token == null)
            return Unauthorized(new
            {
                message = "Invalid refresh token"
            });

        return Ok(new
        {
            token
        });
    }

    // ========================= LOGOUT =========================
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var userId = User.FindFirst("userId")?.Value;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var user = await _context.Users.FindAsync(int.Parse(userId));

        if (user == null)
            return NotFound("User not found");

        user.RefreshToken = null;
        user.RefreshTokenExpiry = null;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Logged out successfully"
        });
    }

    // ========================= FORGOT PASSWORD =========================
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordDto model,
        [FromServices] EmailService emailService)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == model.Email);

        if (user == null)
            return NotFound(new
            {
                message = "User not found"
            });

        var token = Guid.NewGuid().ToString();

        user.ResetToken = token;
        user.ResetTokenExpiry = DateTime.UtcNow.AddHours(1);

        await _context.SaveChangesAsync();

        var frontendUrl = _config["Frontend:BaseUrl"];

        if (string.IsNullOrEmpty(frontendUrl))
        {
            return StatusCode(500, new
            {
                message = "Frontend URL not configured"
            });
        }

        var resetLink = $"{frontendUrl}/reset-password?token={token}";

        await emailService.SendEmail(
            user.Email,
            "Reset Password",
            $"Click here to reset your password:<br/><br/>" +
            $"<a href='{resetLink}'>Reset Password</a>"
        );

        return Ok(new
        {
            message = "Reset email sent successfully 📩"
        });
    }

    // ========================= RESET PASSWORD =========================
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordDto model)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u =>
            u.ResetToken == model.Token &&
            u.ResetTokenExpiry > DateTime.UtcNow);

        if (user == null)
            return BadRequest(new
            {
                message = "Invalid or expired token"
            });

        // 🔐 Hash new password
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.NewPassword);

        // 🔥 Clear reset token
        user.ResetToken = null;
        user.ResetTokenExpiry = null;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Password reset successful ✅"
        });
    }
}