using System.Security.Claims;
using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IProfileService
{
    Task<MemberProfileResponse?> GetCurrentProfileAsync(ClaimsPrincipal principal);

    Task<ProfileOperationResult> UpdateCurrentProfileAsync(
        ClaimsPrincipal principal,
        UpdateProfileRequest request);

    Task<ProfileOperationResult> ChangePasswordAsync(
        ClaimsPrincipal principal,
        ChangePasswordRequest request);
}
