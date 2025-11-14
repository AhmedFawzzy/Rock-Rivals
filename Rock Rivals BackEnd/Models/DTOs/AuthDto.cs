using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.DTOs;

public class LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Password { get; set; } = string.Empty;
}

public class RegisterRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [MinLength(2)]
    [MaxLength(50)]
    public string DisplayName { get; set; } = string.Empty;
}

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public UserInfo User { get; set; } = new();
}

public class UserInfo
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public DateTime? DateOfBirth { get; set; }
}

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;
}

public class UpdateProfileRequest
{
    [MinLength(2)]
    [MaxLength(50)]
    public string? DisplayName { get; set; }

    [MaxLength(50)]
    public string? FirstName { get; set; }

    [MaxLength(50)]
    public string? LastName { get; set; }

    [MaxLength(100)]
    public string? FullNameEn { get; set; }

    [MaxLength(100)]
    public string? FullNameAr { get; set; }

    [MaxLength(50)]
    public string? FirstNameEn { get; set; }

    [MaxLength(50)]
    public string? FirstNameAr { get; set; }

    [MaxLength(50)]
    public string? LastNameEn { get; set; }

    [MaxLength(50)]
    public string? LastNameAr { get; set; }

    [MaxLength(200)]
    public string? AddressEn { get; set; }

    [MaxLength(200)]
    public string? AddressAr { get; set; }

    [MaxLength(50)]
    public string? City { get; set; }

    public int? CountryId { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(20)]
    public string? Mobile { get; set; }

    [MaxLength(100)]
    public string? ShippingName { get; set; }

    [MaxLength(50)]
    public string? ShippingFirstname { get; set; }

    [MaxLength(50)]
    public string? ShippingLastname { get; set; }

    [MaxLength(200)]
    public string? ShippingAddress { get; set; }

    [MaxLength(50)]
    public string? ShippingCity { get; set; }

    public int? ShippingCountryId { get; set; }

    public bool? IsShippingAddressSame { get; set; }

    public int? UserCurrency { get; set; }
}

public class ChangePasswordRequest
{
    [Required]
    [MinLength(6)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;

    [Required]
    [Compare(nameof(NewPassword))]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class DeleteAccountRequest
{
    [Required]
    [MinLength(6)]
    public string Password { get; set; } = string.Empty;
}
