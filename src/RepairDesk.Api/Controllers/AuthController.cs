using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairDesk.Api.Contracts.Auth;
using RepairDesk.Api.Data;
using RepairDesk.Api.Models;
using RepairDesk.Api.Services;

namespace RepairDesk.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(RepairDeskDbContext dbContext, IPasswordHasher<User> passwordHasher,
    JwtTokenService tokenService) : ControllerBase
{
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest loginRequest)
    {
        var userFromDb = await dbContext.Users.SingleOrDefaultAsync(u => u.Login == loginRequest.Login);

        if (userFromDb == null)
        {
            return Unauthorized();
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(userFromDb, userFromDb.PasswordHash,
            loginRequest.Password);

        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return Unauthorized();
        }

        return Ok(new LoginResponse
        {
            AccessToken = tokenService.CreateToken(userFromDb)
        });
    }
}
