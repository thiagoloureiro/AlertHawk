using System.ComponentModel.DataAnnotations;

namespace AlertHawk.Authentication.Domain.Entities;

public class PasswordResetRedeem
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    public string NewPassword { get; set; } = string.Empty;
}
