using Rock_Rivals_BackEnd.Models.DTOs;
using Rock_Rivals_BackEnd.Models.Identity;

namespace Rock_Rivals_BackEnd.Services.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> RefreshTokenAsync(string refreshToken);
    Task LogoutAsync(string userId);
    Task<UserInfo?> GetUserByIdAsync(string userId);
    Task<UserInfo?> GetUserByEmailAsync(string email);
    Task<string> GenerateJwtTokenAsync(ApplicationUser user);
    Task<AuthResponse> GoogleTokenLoginAsync(string idToken);
    Task<AuthResponse> AppleTokenLoginAsync(string idToken);
    Task<UserInfo> UpdateProfileAsync(string userId, UpdateProfileRequest request);
    Task<bool> DeleteAccountAsync(string userId, string password);
    Task<bool> ChangePasswordAsync(string userId, ChangePasswordRequest request);
}
