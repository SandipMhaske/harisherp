using HarishERP.AuthServer.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using System.Security.Cryptography;

namespace HarishERP.AuthServer.Controllers;

public partial class AuthController
{
    // ================================================================
    // CAPTCHA (Simple Math-Based)
    // ================================================================

    /// <summary>
    /// Generate a simple math CAPTCHA challenge.
    /// Returns a question and a token to verify the answer.
    /// </summary>
    [HttpGet("captcha/generate")]
    [AllowAnonymous]
    public IActionResult GenerateCaptcha()
    {
        var num1 = Random.Shared.Next(1, 20);
        var num2 = Random.Shared.Next(1, 20);
        var operators = new[] { "+", "-", "*" };
        var op = operators[Random.Shared.Next(operators.Length)];

        int answer = op switch
        {
            "+" => num1 + num2,
            "-" => num1 - num2,
            "*" => num1 * num2,
            _ => num1 + num2
        };

        // Ensure non-negative answer for subtraction
        if (op == "-" && answer < 0)
        {
            (num1, num2) = (num2, num1);
            answer = num1 - num2;
        }

        var question = $"{num1} {op} {num2} = ?";

        // Generate a token (hash of answer + timestamp)
        var timestamp = DateTime.UtcNow.Ticks.ToString();
        var tokenData = $"{answer}:{timestamp}";
        var token = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(tokenData + "harisherp-captcha-secret")));

        // Store answer in a cookie (hashed)
        var cookieOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = false,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddMinutes(5)
        };
        HttpContext.Response.Cookies.Append("captcha_answer", tokenData, cookieOptions);

        _logger.LogInformation("CAPTCHA generated: {Question}", question);

        return Ok(new
        {
            success = true,
            question,
            token,
            expiresIn = 300
        });
    }

    /// <summary>
    /// Verify a CAPTCHA answer.
    /// </summary>
    [HttpPost("captcha/verify")]
    [AllowAnonymous]
    public IActionResult VerifyCaptcha([FromBody] VerifyCaptchaRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Answer))
            return BadRequest(new { error = "Answer is required" });

        var storedData = Request.Cookies["captcha_answer"];
        if (string.IsNullOrWhiteSpace(storedData))
            return BadRequest(new { error = "CAPTCHA expired or not found" });

        var parts = storedData.Split(':');
        if (parts.Length != 2)
            return BadRequest(new { error = "Invalid CAPTCHA data" });

        var expectedAnswer = parts[0];
        var timestamp = long.Parse(parts[1]);

        // Check expiry (5 minutes)
        var captchaTime = new DateTime(timestamp, DateTimeKind.Utc);
        if (DateTime.UtcNow - captchaTime > TimeSpan.FromMinutes(5))
            return BadRequest(new { error = "CAPTCHA expired" });

        if (request.Answer.Trim() != expectedAnswer)
            return BadRequest(new { error = "Incorrect CAPTCHA answer" });

        // Clear the cookie
        HttpContext.Response.Cookies.Delete("captcha_answer");

        return Ok(new { success = true, message = "CAPTCHA verified" });
    }
}

public class VerifyCaptchaRequest
{
    public string Answer { get; set; } = string.Empty;
}