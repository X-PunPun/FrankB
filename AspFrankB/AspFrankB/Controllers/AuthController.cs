using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace AspFrankB.Controllers
{
    /// <summary>
    /// Controlador de autenticación (adaptador de entrada).
    /// Valida credenciales y emite un token JWT firmado con HMAC-SHA256
    /// para proteger los endpoints de rates.
    /// </summary>

    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _config;

        public AuthController(IConfiguration config)
        {
            _config = config;
        }

        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginDto login)
        {
            if (login.Username != "admin" || login.Password != "admin123")
                return Unauthorized(new { message = "Usuario o contraseña incorrectos" });

            var secretKey = _config["Jwt:SecretKey"]
                ?? "CLAVE_LOCAL_DESARROLLO_CAMBIAR_EN_PRODUCCION_123456";
            var keyBytes = Encoding.UTF8.GetBytes(secretKey);

            var claims = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, login.Username),
                new Claim(ClaimTypes.Name, login.Username)
            ]);

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = claims,
                Expires = DateTime.UtcNow.AddMinutes(30),
                SigningCredentials = new SigningCredentials(
                    new SymmetricSecurityKey(keyBytes),
                    SecurityAlgorithms.HmacSha256Signature)
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);

            return Ok(new { token = tokenHandler.WriteToken(token) });
        }
    }

    public sealed class LoginDto
    {
        public required string Username { get; set; }
        public required string Password { get; set; }
    }
}