using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain.BackOffice.Role;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.UpdateUser;

public sealed record UpdateUserCommand(
    Guid UserId,
    string? UserName,
    string? FullName,
    string? Email,
    bool? IsActive,
    Guid? RoleId,
    BackOfficeAccountTypeEnum? AccountType,
    Guid? CustomerProviderId)
    : IRequestResult<UpdateUserCommand, Unit>;

public sealed class UpdateUserCommandValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.UserName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.UserName));

        RuleFor(x => x.FullName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.FullName));

        RuleFor(x => x.Email)
            .MaximumLength(500)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.RoleId)
            .NotEmpty()
            .When(x => x.RoleId.HasValue);

        RuleFor(x => x.AccountType)
            .IsInEnum()
            .When(x => x.AccountType.HasValue);

        RuleFor(x => x.CustomerProviderId)
            .NotEmpty()
            .When(x => x.AccountType == BackOfficeAccountTypeEnum.ClientUser);

        RuleFor(x => x.CustomerProviderId)
            .Null()
            .When(x => x.AccountType == BackOfficeAccountTypeEnum.ParkwoStaff);
    }
}

public sealed class UpdateUserCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<UpdateUserCommand, Unit>
{
    public async Task<Result<Unit>> Handle(
        UpdateUserCommand request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<Unit>();
        var providerId = scope.Value!.ProviderId;

        var user = await context.BackOfficeUsers
            .Include(u => u.UserRole)
            .Where(u => providerId == null || u.CustomerProviderId == providerId)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == request.UserId, cancellationToken);

        if (user is null)
            return Result<Unit>.Failure("User not found.", 404);

        // Update username if provided
        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            var normalizedUserName = request.UserName.Trim().ToLower();
            var existingUser = await context.BackOfficeUsers
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.UserName.ToLower() == normalizedUserName && u.Id != request.UserId, cancellationToken);

            if (existingUser is not null)
                return Result<Unit>.Failure("Username already exists.", 400);

            user.UserName = normalizedUserName;
        }

        // Update full name if provided
        if (!string.IsNullOrWhiteSpace(request.FullName))
        {
            user.FullName = request.FullName.Trim();
        }

        // Update email if provided
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var normalizedEmail = request.Email.Trim().ToLower();
            var existingEmail = await context.BackOfficeUsers
                .FirstOrDefaultAsync(u => !u.IsDeleted && u.Email.ToLower() == normalizedEmail && u.Id != request.UserId, cancellationToken);

            if (existingEmail is not null)
                return Result<Unit>.Failure("Email already exists.", 400);

            user.Email = normalizedEmail;
        }

        // Update IsActive if provided
        if (request.IsActive.HasValue)
        {
            user.IsActive = request.IsActive.Value;
        }

        var targetAccountType = request.AccountType ?? user.AccountType;
        var targetCustomerProviderId = request.AccountType.HasValue
            ? (targetAccountType == BackOfficeAccountTypeEnum.ClientUser
                ? request.CustomerProviderId ?? user.CustomerProviderId
                : null)
            : (targetAccountType == BackOfficeAccountTypeEnum.ClientUser
                ? request.CustomerProviderId ?? user.CustomerProviderId
                : user.CustomerProviderId);

        // A client cannot make a user Parkwo staff or move them to another provider.
        if (providerId is not null
            && (targetAccountType != BackOfficeAccountTypeEnum.ClientUser || targetCustomerProviderId != providerId))
            return Result<Unit>.Failure("You can only manage users of your own provider.", 400);

        if (targetAccountType == BackOfficeAccountTypeEnum.ClientUser)
        {
            if (targetCustomerProviderId is null || targetCustomerProviderId == Guid.Empty)
                return Result<Unit>.Failure("Client users require a customer provider ID.", 400);

            if (!await context.ParkingProviders.AnyAsync(p => p.Id == targetCustomerProviderId, cancellationToken))
                return Result<Unit>.Failure("Invalid client provider ID.", 400);
        }

        if (request.AccountType.HasValue || request.CustomerProviderId.HasValue)
        {
            user.AccountType = targetAccountType;
            user.CustomerProviderId = targetAccountType == BackOfficeAccountTypeEnum.ClientUser
                ? targetCustomerProviderId
                : null;
        }

        // Update role if provided (1:1)
        if (request.RoleId.HasValue)
        {
            // Validate role ID exists and has not been deleted. An inactive role
            // is still assignable; a deleted one never can be.
            var role = await context.BackOfficeRoles
                .FirstOrDefaultAsync(r => r.Id == request.RoleId.Value, cancellationToken);

            if (role is null)
                return Result<Unit>.Failure("Invalid role ID.", 400);

            if (role.IsDeleted)
                return Result<Unit>.Failure("This role has been deleted and cannot be assigned.", 400);

            if (user.UserRole is null)
            {
                user.UserRole = new BackOfficeUserRole
                {
                    RoleId = request.RoleId.Value,
                    CreatedAtUtc = DateTimeOffset.UtcNow
                };
            }
            else
            {
                user.UserRole.RoleId = request.RoleId.Value;
            }
        }

        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        user.UpdatedBy = currentUser.UserId;

        await auditWriter.RecordAsync(
            "Update",
            "BackOfficeUser",
            user.Id,
            $"Updated BackOffice user '{user.UserName}'.",
            cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        return Result<Unit>.Success(Unit.Value);
    }
}