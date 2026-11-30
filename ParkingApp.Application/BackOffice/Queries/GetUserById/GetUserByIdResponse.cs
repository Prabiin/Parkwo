using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Queries.GetUserById;

public record UserRoleResponse(
    Guid Id,
    string Name,
    bool IsSystem);

public record GetUserByIdResponse(
    Guid Id,
    string UserName,
    string FullName,
    string Email,
    BackOfficeAccountTypeEnum AccountType,
    Guid? CustomerProviderId,
    bool IsActive,
    bool MustChangePassword,
    DateTimeOffset? LastLoginAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc,
    UserRoleResponse? Role);