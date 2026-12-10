using FluentValidation;
using Microsoft.EntityFrameworkCore;
using ParkingApp.Application.BackOffice.Audit;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;

namespace ParkingApp.Application.Settings;

/// <summary>One setting as BackOffice shows it.</summary>
public sealed record SettingItemDto(
    string Key,
    string Label,
    string Description,
    string Type,
    string? Unit,
    decimal? Min,
    decimal? Max,
    int MaxLength,
    string DefaultValue,
    string Value,
    bool IsDefault,
    DateTimeOffset? UpdatedAtUtc,
    string? UpdatedBy);

public sealed record SettingGroupDto(string Name, IReadOnlyList<SettingItemDto> Items);

/// <summary>
/// A Settings page: its settings, grouped as on screen, in catalog order.
/// <see cref="AppliesToOperations"/> is false until the apps are switched over
/// to these values; until then saving changes nothing the riders, owners or
/// staff see, and <see cref="Note"/> says so for the screen to show.
/// </summary>
public sealed record SettingsPageResponse(
    string Page,
    bool AppliesToOperations,
    string? Note,
    IReadOnlyList<SettingGroupDto> Groups);

public sealed record SettingValueInput(string Key, string? Value);

// ---- Read ----

public sealed record GetSettingsPageQuery(string Page) : IRequestResult<GetSettingsPageQuery, SettingsPageResponse>;

public sealed class GetSettingsPageQueryHandler(IApplicationDbContext context)
    : IRequestResultHandler<GetSettingsPageQuery, SettingsPageResponse>
{
    public async Task<Result<SettingsPageResponse>> Handle(
        GetSettingsPageQuery request,
        CancellationToken cancellationToken = default)
        => Result<SettingsPageResponse>.Success(await SettingsPage.LoadAsync(context, request.Page, cancellationToken));
}

// ---- Create / update (one or many values, all or nothing) ----

public sealed record UpdateSettingsCommand(string Page, IReadOnlyList<SettingValueInput>? Values)
    : IRequestResult<UpdateSettingsCommand, SettingsPageResponse>;

public sealed class UpdateSettingsCommandValidator : AbstractValidator<UpdateSettingsCommand>
{
    public UpdateSettingsCommandValidator()
    {
        RuleFor(x => x.Values)
            .NotEmpty()
            .WithMessage("Send at least one setting to save.");

        RuleFor(x => x.Values)
            .Must(values => values!.Select(v => v.Key).Distinct(StringComparer.Ordinal).Count() == values!.Count)
            .WithMessage("Each setting can appear only once.")
            .When(x => x.Values is { Count: > 0 });
    }
}

public sealed class UpdateSettingsCommandHandler(
    IApplicationDbContext context,
    ICurrentUserService currentUser,
    IBackOfficeAuditWriter audit,
    ISystemSettings settings)
    : IRequestResultHandler<UpdateSettingsCommand, SettingsPageResponse>
{
    public async Task<Result<SettingsPageResponse>> Handle(
        UpdateSettingsCommand request,
        CancellationToken cancellationToken = default)
    {
        // Validate everything first: one bad value saves nothing, so a page
        // is never left half-updated.
        var errors = new List<string>();
        var accepted = new List<(SystemSettingDefinition Definition, string Value)>();

        foreach (var input in request.Values!)
        {
            if (!SystemSettingCatalog.ByKey.TryGetValue(input.Key ?? string.Empty, out var definition)
                || definition.Page != request.Page)
            {
                errors.Add($"\"{input.Key}\" is not a setting on this page.");
                continue;
            }

            var (value, error) = SystemSettingCatalog.Normalize(definition, input.Value);
            if (error is not null)
                errors.Add(error);
            else
                accepted.Add((definition, value!));
        }

        if (errors.Count > 0)
            return Result<SettingsPageResponse>.Failure(string.Join(" ", errors));

        var keys = accepted.Select(a => a.Definition.Key).ToList();
        var saved = await context.SystemSettings
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var changes = new List<string>();

        foreach (var (definition, value) in accepted)
        {
            saved.TryGetValue(definition.Key, out var row);
            var current = row?.Value ?? definition.DefaultValue;

            // Screens send the whole form; untouched fields are not changes,
            // and leaving them alone keeps them following the default.
            if (current == value)
                continue;

            if (row is null)
            {
                context.SystemSettings.Add(new SystemSetting
                {
                    Key = definition.Key,
                    Value = value,
                    UpdatedAtUtc = now,
                    UpdatedBy = currentUser.UserId
                });
            }
            else
            {
                row.Value = value;
                row.UpdatedAtUtc = now;
                row.UpdatedBy = currentUser.UserId;
            }

            changes.Add($"{definition.Label}: \"{current}\" → \"{value}\"");
        }

        if (changes.Count > 0)
        {
            await audit.RecordAsync("Update", nameof(SystemSetting), null,
                Truncate($"Changed {string.Join("; ", changes)}."), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            // This process sees the change at once; the other one (API or job)
            // within its refresh interval.
            await settings.RefreshAsync(cancellationToken);
        }

        return Result<SettingsPageResponse>.Success(await SettingsPage.LoadAsync(context, request.Page, cancellationToken));
    }

    private static string Truncate(string text) => text.Length <= 2000 ? text : text[..1997] + "...";
}

// ---- Delete (reset one setting to its default) ----

public sealed record ResetSettingCommand(string Page, string Key)
    : IRequestResult<ResetSettingCommand, SettingsPageResponse>;

public sealed class ResetSettingCommandHandler(
    IApplicationDbContext context,
    IBackOfficeAuditWriter audit,
    ISystemSettings settings)
    : IRequestResultHandler<ResetSettingCommand, SettingsPageResponse>
{
    public async Task<Result<SettingsPageResponse>> Handle(
        ResetSettingCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!SystemSettingCatalog.ByKey.TryGetValue(request.Key, out var definition) || definition.Page != request.Page)
            return Result<SettingsPageResponse>.Failure($"\"{request.Key}\" is not a setting on this page.", 404);

        var row = await context.SystemSettings.FirstOrDefaultAsync(s => s.Key == request.Key, cancellationToken);
        if (row is not null)
        {
            context.SystemSettings.Remove(row);
            await audit.RecordAsync("Delete", nameof(SystemSetting), null,
                $"Reset {definition.Label} from \"{row.Value}\" to the default \"{definition.DefaultValue}\".", cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await settings.RefreshAsync(cancellationToken);
        }

        return Result<SettingsPageResponse>.Success(await SettingsPage.LoadAsync(context, request.Page, cancellationToken));
    }
}

internal static class SettingsPage
{
    public static async Task<SettingsPageResponse> LoadAsync(
        IApplicationDbContext context, string page, CancellationToken cancellationToken)
    {
        var definitions = SystemSettingCatalog.ForPage(page).ToList();
        var keys = definitions.Select(d => d.Key).ToList();

        var rows = await context.SystemSettings
            .AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToListAsync(cancellationToken);

        var editorIds = rows.Where(r => r.UpdatedBy != null).Select(r => r.UpdatedBy!.Value).Distinct().ToList();
        var editors = await context.BackOfficeUsers
            .AsNoTracking()
            .Where(u => editorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UserName, cancellationToken);

        var byKey = rows.ToDictionary(r => r.Key, StringComparer.Ordinal);

        var groups = definitions
            .GroupBy(d => d.Group)
            .Select(g => new SettingGroupDto(g.Key, g.Select(d =>
            {
                byKey.TryGetValue(d.Key, out var row);
                // A stored value that no longer passes the checks is not used
                // (the apps fall back to the default), so show it that way.
                var valid = row is not null && SystemSettingCatalog.Normalize(d, row.Value).Error is null;
                return new SettingItemDto(
                    d.Key, d.Label, d.Description, d.Type.ToString(), d.Unit, d.Min, d.Max, d.MaxLength,
                    d.DefaultValue,
                    valid ? row!.Value : d.DefaultValue,
                    !valid,
                    row?.UpdatedAtUtc,
                    row?.UpdatedBy is { } id && editors.TryGetValue(id, out var name) ? name : null);
            }).ToList()))
            .ToList();

        return new SettingsPageResponse(page, SystemSettingCatalog.AppliesToOperations,
            SystemSettingCatalog.AppliesToOperations ? null : SystemSettingCatalog.NotInUseNote, groups);
    }
}
