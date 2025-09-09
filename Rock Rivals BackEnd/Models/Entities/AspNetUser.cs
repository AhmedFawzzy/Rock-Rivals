using System.ComponentModel.DataAnnotations;

namespace Rock_Rivals_BackEnd.Models.Entities;

public class AspNetUser
{
    [Key]
    [StringLength(128)]
    public string Id { get; set; } = string.Empty;
    
    [StringLength(256)]
    public string? Email { get; set; }
    
    public bool EmailConfirmed { get; set; }
    
    public string? PasswordHash { get; set; }
    
    public string? SecurityStamp { get; set; }
    
    public string? PhoneNumber { get; set; }
    
    public bool PhoneNumberConfirmed { get; set; }
    
    public bool TwoFactorEnabled { get; set; }
    
    public DateTime? LockoutEndDateUtc { get; set; }
    
    public bool LockoutEnabled { get; set; }
    
    public int AccessFailedCount { get; set; }
    
    [Required]
    [StringLength(256)]
    public string UserName { get; set; } = string.Empty;
    
    public Guid? Sid { get; set; }
    
    [StringLength(50)]
    public string? RoleName { get; set; }
    
    [StringLength(50)]
    public string? FullNameEn { get; set; }
    
    [StringLength(50)]
    public string? FullNameAr { get; set; }
    
    [StringLength(50)]
    public string? FirstNameEn { get; set; }
    
    [StringLength(50)]
    public string? FirstNameAr { get; set; }
    
    [StringLength(50)]
    public string? LastNameEn { get; set; }
    
    [StringLength(50)]
    public string? LastNameAr { get; set; }
    
    [StringLength(50)]
    public string? FacebookId { get; set; }
    
    [StringLength(500)]
    public string? AddressEn { get; set; }
    
    [StringLength(500)]
    public string? AddressAr { get; set; }
    
    [StringLength(50)]
    public string? City { get; set; }
    
    public int? CountryId { get; set; }
    
    public int IsDeleted { get; set; }
    
    public int IsApproved { get; set; }
    
    [StringLength(200)]
    public string? RegisteredEmail { get; set; }
    
    [StringLength(50)]
    public string? AlternateEmail { get; set; }
    
    [StringLength(50)]
    public string? Phone { get; set; }
    
    [StringLength(50)]
    public string? Mobile { get; set; }
    
    public DateTime EntryDate { get; set; }
    
    public int? EntryUserId { get; set; }
    
    public Guid? EntryUser { get; set; }
    
    public DateTime? UpdateDate { get; set; }
    
    public Guid? UpdateUser { get; set; }
    
    public int? UpdateUserId { get; set; }
    
    [StringLength(1000)]
    public string? ShippingName { get; set; }
    
    public string? ShippingFirstname { get; set; }
    
    public string? ShippingLastname { get; set; }
    
    public string? ShippingAddress { get; set; }
    
    [StringLength(500)]
    public string? ShippingCity { get; set; }
    
    public int? ShippingCountryId { get; set; }
    
    public int? IsFacebookLogin { get; set; }
    
    public bool? IsShippingAddressSame { get; set; }
    
    public int? UserCurrency { get; set; }
    
    public int? IsGoogleUser { get; set; }
    
    [StringLength(100)]
    public string? GoogleUserId { get; set; }
    
    public int IsDataCompleted { get; set; }
    
    public string? GoogleAccountPwd { get; set; }
    
    public bool IsMobile { get; set; }
    
    public bool IsMobileEmailVerified { get; set; }
    
    public int ShippingCityId { get; set; }
    
    public int IsGuest { get; set; }
    
    [StringLength(128)]
    public string? RefreshToken { get; set; }
    
    public DateTime? RefreshTokenExpiryTime { get; set; }
    
    public DateTime? DateOfBirth { get; set; }
    
    [StringLength(150)]
    public string? AppleId { get; set; }
    
    public DateTime? LastLoginAt { get; set; }
    
    public int? IsActive { get; set; }
    
    public int? IsAppleUser { get; set; }
}
