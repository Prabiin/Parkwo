using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.BackOffice;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Helpers;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.BackOffice.Role;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Application.BackOffice.Commands.CreateUser;

/// <summary>
/// BackOffice creates an admin console account. The password is generated and
/// emailed to the user's address; <see cref="BackOfficeUser.MustChangePassword"/>
/// is left true, so the generated secret only ever opens the change-password
/// screen. The account is created whether or not the email goes out — a failed
/// send is recovered by resending the invite, which issues a fresh password.
/// </summary>
public sealed record CreateUserCommand(
    string UserName,
    string FullName,
    string Email,
    Guid RoleId,
    BackOfficeAccountTypeEnum AccountType = BackOfficeAccountTypeEnum.ParkwoStaff,
    Guid? CustomerProviderId = null)
    : IRequestResult<CreateUserCommand, CreateUserResponse>;

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.UserName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.FullName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Email)
            .NotEmpty()
            .MaximumLength(500)
            .EmailAddress();

        RuleFor(x => x.RoleId)
            .NotEmpty();

        RuleFor(x => x.AccountType)
            .IsInEnum();

        RuleFor(x => x.CustomerProviderId)
            .NotEmpty()
            .When(x => x.AccountType == BackOfficeAccountTypeEnum.ClientUser);

        RuleFor(x => x.CustomerProviderId)
            .Null()
            .When(x => x.AccountType == BackOfficeAccountTypeEnum.ParkwoStaff);
    }
}

public sealed class CreateUserCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    IEmailSender emailSender,
    ILogger<CreateUserCommandHandler> logger,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter auditWriter)
    : IRequestResultHandler<CreateUserCommand, CreateUserResponse>
{
    public async Task<Result<CreateUserResponse>> Handle(
        CreateUserCommand request,
        CancellationToken cancellationToken = default)
    {
        var scope = await BackOfficeUserScopeLoader.ResolveAsync(context, currentUser, cancellationToken);
        if (!scope.IsSuccess) return scope.Fail<CreateUserResponse>();
        var providerId = scope.Value!.ProviderId;

        // A client can only add client users of their own provider.
        if (providerId is not null
            && (request.AccountType != BackOfficeAccountTypeEnum.ClientUser || request.CustomerProviderId != providerId))
            return Result<CreateUserResponse>.Failure("You can only add users of your own provider.", 400);

        var normalizedUserName = request.UserName.Trim().ToLower();
        var normalizedEmail = request.Email.Trim().ToLower();

        // Check if username already exists
        var existingUser = await context.BackOfficeUsers
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.UserName.ToLower() == normalizedUserName, cancellationToken);

        if (existingUser is not null)
            return Result<CreateUserResponse>.Failure("Username already exists.", 400);

        // Check if email already exists
        var existingEmail = await context.BackOfficeUsers
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (existingEmail is not null)
            return Result<CreateUserResponse>.Failure("Email already exists.", 400);

        // Validate role ID exists and has not been deleted. An inactive role is
        // still assignable — the administrator may be staging a user for a role
        // that is temporarily paused — but a deleted role can never be used
        // again, so assigning one would create an account that cannot sign in.
        var role = await context.BackOfficeRoles
            .FirstOrDefaultAsync(r => r.Id == request.RoleId, cancellationToken);

        if (role is null)
            return Result<CreateUserResponse>.Failure("Invalid role ID.", 400);

                if (role.IsDeleted)
            return Result<CreateUserResponse>.Failure("This role has been deleted and cannot be assigned.", 400);

        if (request.AccountType == BackOfficeAccountTypeEnum.ClientUser
            && !await context.ParkingProviders.AnyAsync(p => p.Id == request.CustomerProviderId, cancellationToken))
        {
            return Result<CreateUserResponse>.Failure("Invalid client provider ID.", 400);
        }

        var password
 = PasswordGenerator.Generate();

        var user = new BackOfficeUser
        {
            UserName = normalizedUserName,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(password),
                        MustChangePassword = true,
            IsActive = true,
            AccountType = request.AccountType,
            CustomerProviderId = request.AccountType == BackOfficeAccountTypeEnum.ClientUser
                ? request.CustomerProviderId
                : null,
            CreatedAtUtc
 = DateTimeOffset.UtcNow,
            CreatedBy = currentUser.UserId
        };

        // Assign single role (1:1)
        user.UserRole = new BackOfficeUserRole
        {
            RoleId = request.RoleId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        // Persist first, then try to deliver. An undelivered password is NOT a
        // reason to throw the account away: the row is what the resend action
        // acts on, and recreating the same person would be refused as a
        // duplicate email. A failed send is recovered by resending the invite,
        // which issues a fresh password (only the hash is stored, so the lost
        // one cannot be recalled).
        context.BackOfficeUsers.Add(user);

        await auditWriter.RecordAsync(
            "Create",
            "BackOfficeUser",
            user.Id,
            $"Created BackOffice user '{user.UserName}' ({user.Email}).",
            cancellationToken);

        await context.SaveChangesAsync(cancellationToken);

        var deliveryStatus = await BackOfficeUserPasswordDelivery.SendAsync(
            emailSender,
            logger,
            user,
            "Your Parkwo admin account",
            BackOfficeUserEmailTemplates.Welcome(user.FullName, user.UserName, user.Email, password),
            cancellationToken);

        return Result<CreateUserResponse>.Success(
            new CreateUserResponse(
                user.Id,
                user.UserName,
                user.FullName,
                user.Email,
                user.MustChangePassword,
                !BackOfficeUserPasswordDelivery.IsFailed(deliveryStatus)));
    }
}
