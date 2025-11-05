using Microsoft.AspNetCore.Identity;

namespace Rock_Rivals_BackEnd.Models.Identity;

public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    public bool IsActive { get; set; } = true;
    
    // Additional properties to match your database schema
    public string? FullNameEn { get; set; }
    public string? FullNameAr { get; set; }
    public string? FirstNameEn { get; set; }
    public string? FirstNameAr { get; set; }
    public string? LastNameEn { get; set; }
    public string? LastNameAr { get; set; }
    public string? FacebookId { get; set; }
    public string? AddressEn { get; set; }
    public string? AddressAr { get; set; }
    public string? City { get; set; }
    public int? CountryId { get; set; }
    public bool IsDeleted { get; set; } = false;
    public bool IsApproved { get; set; } = true;
    public string? RegisteredEmail { get; set; }
    public string? AlternateEmail { get; set; }
    public string? Phone { get; set; }
    public string? Mobile { get; set; }
    public DateTime EntryDate { get; set; } = DateTime.UtcNow;
    public int? EntryUserId { get; set; }
    public Guid? EntryUser { get; set; }
    public DateTime? UpdateDate { get; set; }
    public Guid? UpdateUser { get; set; }
    public int? UpdateUserId { get; set; }
    public string? ShippingName { get; set; }
    public string? ShippingFirstname { get; set; }
    public string? ShippingLastname { get; set; }
    public string? ShippingAddress { get; set; }
    public string? ShippingCity { get; set; }
    public int? ShippingCountryId { get; set; }
    public bool? IsFacebookLogin { get; set; }
    public bool? IsShippingAddressSame { get; set; }
    public int? UserCurrency { get; set; }
    public bool? IsGoogleUser { get; set; }
    public string? GoogleUserId { get; set; }
    public bool IsDataCompleted { get; set; } = true;
    public string? GoogleAccountPwd { get; set; }
    public bool IsMobile { get; set; } = false;
    public bool IsMobileEmailVerified { get; set; } = false;
    public int ShippingCityId { get; set; } = 0;
    public bool IsGuest { get; set; } = false;
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiryTime { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public string? AppleId { get; set; }
    public bool? IsAppleUser { get; set; }
    public string? RoleName { get; set; }
}
