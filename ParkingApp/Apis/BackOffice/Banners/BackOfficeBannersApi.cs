using Microsoft.AspNetCore.Mvc;
using ParkingApp.Api.Infrastructure;
using ParkingApp.Application.Banners;
using ParkingApp.Application.Banners.Commands.Create;
using ParkingApp.Application.Banners.Commands.Delete;
using ParkingApp.Application.Banners.Commands.Update;
using ParkingApp.Application.Banners.Queries;
using ParkingApp.Application.Common;
using ParkingApp.Application.Common.Cqrs;

namespace ParkingApp.Api.Apis.BackOffice.Banners;

/// <summary>
/// BackOffice CRUD for the rider home-screen banners. Create and update are
/// single multipart requests carrying the fields and the picture together
/// (field name <c>file</c>); on update the picture is optional and the current
/// one is kept when none is sent.
/// </summary>
public class BackOfficeBannersApi : BackOfficeGroup
{
    public override void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("backoffice");

        group.MapGet("banners", List)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Banners", "List");
        group.MapGet("banners/{id:guid}", Detail)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Banners", "View");
        group.MapPost("banners", Create)
            .DisableAntiforgery()
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Banners", "Add");
        group.MapPut("banners/{id:guid}", Update)
            .DisableAntiforgery()
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Banners", "Edit");
        group.MapDelete("banners/{id:guid}", Delete)
            .RequireAuthorization(BackOfficePolicy)
            .RequireBackOfficePermission("Banners", "Delete");
    }

    private static async Task<IResult> List(ISender sender, IServiceProvider serviceProvider,
        bool? isActive, CancellationToken cancellationToken)
        => await ExecuteQuery<GetBannersQuery, GetBannersResponse>(sender,
            new GetBannersQuery(isActive), serviceProvider, cancellationToken);

    private static async Task<IResult> Detail(ISender sender, IServiceProvider serviceProvider,
        Guid id, CancellationToken cancellationToken)
        => await ExecuteQuery<GetBannerByIdQuery, BannerResponse>(sender,
            new GetBannerByIdQuery(id), serviceProvider, cancellationToken);

    private static async Task<IResult> Create([FromForm] BannerFormRequest request,
        ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => await ExecuteCommand<CreateBannerCommand, Guid>(sender,
            new CreateBannerCommand(
                request.Title,
                request.Description,
                request.LinkUrl,
                request.SortOrder,
                request.IsActive,
                request.StartsAtUtc,
                request.EndsAtUtc,
                ToUpload(request.File)),
            serviceProvider, cancellationToken);

    private static async Task<IResult> Update([FromForm] BannerFormRequest request, Guid id,
        ISender sender, IServiceProvider serviceProvider, CancellationToken cancellationToken)
        => await ExecuteCommand<UpdateBannerCommand, Unit>(sender,
            new UpdateBannerCommand(
                id,
                request.Title,
                request.Description,
                request.LinkUrl,
                request.SortOrder,
                request.IsActive,
                request.StartsAtUtc,
                request.EndsAtUtc,
                ToUpload(request.File)),
            serviceProvider, cancellationToken);

    private static async Task<IResult> Delete(ISender sender, IServiceProvider serviceProvider,
        Guid id, CancellationToken cancellationToken)
        => await ExecuteCommand<DeleteBannerCommand, Unit>(sender,
            new DeleteBannerCommand(id), serviceProvider, cancellationToken);

    private static BannerImageUpload? ToUpload(IFormFile? file)
        => file is null ? null : new BannerImageUpload(file.FileName, file.ContentType, file.Length, file.OpenReadStream());
}

/// <summary>
/// Wire shape of the multipart banner form, shared by create and update.
/// <c>file</c> is required on create and optional on update.
/// </summary>
public sealed class BannerFormRequest
{
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? LinkUrl { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset? StartsAtUtc { get; set; }

    public DateTimeOffset? EndsAtUtc { get; set; }

    public IFormFile? File { get; set; }
}
