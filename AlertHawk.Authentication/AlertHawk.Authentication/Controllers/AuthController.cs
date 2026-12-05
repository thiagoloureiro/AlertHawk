using AlertHawk.Application.Interfaces;
using AlertHawk.Authentication.Domain.Custom;
using AlertHawk.Authentication.Domain.Entities;
using AlertHawk.Authentication.Infrastructure.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Swashbuckle.AspNetCore.Annotations;

namespace AlertHawk.Authentication.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IJwtTokenService _jwtTokenService;

        public AuthController(IUserService userService, IJwtTokenService jwtTokenService)
        {
            _userService = userService;
            _jwtTokenService = jwtTokenService;
        }

        [HttpPost("refreshToken")]
        [EnableRateLimiting("auth")]
        [SwaggerOperation(Summary = "Refresh User Token")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Message), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> RefreshUserToken()
        {
            try
            {
                var jwtToken = TokenUtils.GetJwtToken(Request.Headers["Authorization"].ToString());
                if (string.IsNullOrEmpty(jwtToken) ||
                    !_jwtTokenService.TryValidateToken(jwtToken, allowExpired: true, out _))
                {
                    return BadRequest(new Message("Invalid token."));
                }

                // Still require the token to be the one currently stored for the user (revocation / rotation).
                var user = await _userService.GetUserByToken(jwtToken);
                if (user is null)
                {
                    return BadRequest(new Message("Invalid token."));
                }

                var token = _jwtTokenService.GenerateToken(user);
                await _userService.UpdateUserToken(token, user.Username.ToLower());

                return Ok(new { token });
            }
            catch (Exception err)
            {
                SentrySdk.CaptureException(err);
                return StatusCode(StatusCodes.Status500InternalServerError, new Message("Something went wrong."));
            }
        }

        [HttpPost("login")]
        [EnableRateLimiting("auth")]
        [SwaggerOperation(Summary = "Authenticate User")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(Message), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> PostUserAuth([FromBody] UserAuth userAuth)
        {
            try
            {
                var enabledLoginAuth = Environment.GetEnvironmentVariable("ENABLED_LOGIN_AUTH") ?? "true";
                if (string.Equals(enabledLoginAuth, "false", StringComparison.InvariantCultureIgnoreCase))
                {
                    Console.WriteLine("BadRequest");
                    return BadRequest(new Message("Login is disabled."));
                }

                var user = await _userService.Login(userAuth.username, userAuth.Password);

                if (user is null)
                {
                    return BadRequest(new Message("Invalid credentials."));
                }

                var token = _jwtTokenService.GenerateToken(user);

                await _userService.UpdateUserToken(token, user.Username.ToLower());

                return Ok(new { token });
            }
            catch (Exception err)
            {
                SentrySdk.CaptureException(err);
                return StatusCode(StatusCodes.Status500InternalServerError, new Message("Something went wrong."));
            }
        }
    }
}
