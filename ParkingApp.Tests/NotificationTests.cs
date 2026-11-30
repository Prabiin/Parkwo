using System.Text.Json;
using ParkingApp.Application.Jobs.BookingReminders;
using ParkingApp.Application.Notifications;
using ParkingApp.Application.Notifications.Campaigns;
using ParkingApp.Domain;
using ParkingApp.Domain.Common.Enums;

namespace ParkingApp.Tests;

/// <summary>
/// The parts of push notifications that decide behaviour without a database:
/// the retry rule, the inbox read rule, the payload every push carries, and
/// the wording riders and staff actually see.
/// </summary>
public class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 4, 15, 0, TimeSpan.Zero); // 10:00 AM Kathmandu

    private static Notification NewNotification()
        => Notification.ForUser(Guid.NewGuid(), NotificationTypeEnum.BookingConfirmed, "t", "b", null, Now);

    [Fact]
    public void A_new_notification_is_unread_and_queued_for_push()
    {
        var n = NewNotification();

        Assert.False(n.IsRead);
        Assert.Equal(PushStatusEnum.Pending, n.PushStatus);
        Assert.Equal(0, n.PushAttempts);
    }

    [Fact]
    public void A_failed_push_is_retried_until_the_attempt_limit_then_left_failed()
    {
        var n = NewNotification();

        for (var i = 1; i < Notification.MaxPushAttempts; i++)
        {
            n.MarkPushFailed("FCM unavailable", Now);
            Assert.Equal(PushStatusEnum.Pending, n.PushStatus);
        }

        n.MarkPushFailed("FCM unavailable", Now);
        Assert.Equal(PushStatusEnum.Failed, n.PushStatus);
        Assert.Equal(Notification.MaxPushAttempts, n.PushAttempts);
    }

    [Fact]
    public void A_sent_push_clears_the_claim_and_the_error()
    {
        var n = NewNotification();
        n.MarkPushFailed("boom", Now);

        n.MarkPushSent(Now);

        Assert.Equal(PushStatusEnum.Sent, n.PushStatus);
        Assert.Null(n.PushError);
        Assert.Null(n.PushClaimId);
    }

    [Fact]
    public void Marking_read_twice_keeps_the_first_read_time()
    {
        var n = NewNotification();

        n.MarkRead(Now);
        n.MarkRead(Now.AddHours(1));

        Assert.Equal(Now, n.ReadAtUtc);
    }

    [Fact]
    public void Every_payload_carries_the_type_so_the_app_can_route_a_tap()
    {
        var json = NotificationWriter.Serialize(new NotificationMessage(
            NotificationTypeEnum.StaffNewBooking, "t", "b",
            new Dictionary<string, string> { ["bookingId"] = "abc" }));

        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;

        Assert.Equal("20", data["type"]);
        Assert.Equal("abc", data["bookingId"]);
    }

    [Fact]
    public void A_staff_new_booking_alert_names_the_vehicle_and_the_window_in_local_time()
    {
        var booking = Booking.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), VehicleTypeEnum.TwoWheeler,
            Now, Now.AddHours(2), 40, 2, 8, 10);

        var message = NotificationMessages.StaffNewBooking(booking, "BA 2 PA 1234");

        Assert.Equal(NotificationTypeEnum.StaffNewBooking, message.Type);
        Assert.Contains("two-wheeler BA 2 PA 1234", message.Body);
        Assert.Contains("10:00 AM–12:00 PM", message.Body);
        Assert.Equal(booking.Id.ToString(), message.Data!["bookingId"]);
    }

    [Fact]
    public void An_overstay_message_shows_the_amount_in_rupees()
    {
        var booking = Booking.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), VehicleTypeEnum.FourWheeler,
            Now, Now.AddHours(1), 100, 1, 20, 10);
        booking.Activate(Now, Guid.NewGuid());
        booking.Complete(Now.AddMinutes(95), Guid.NewGuid());
        booking.RecordOverstayCharge(1, 10_000);

        var message = NotificationMessages.OverstayChargeDue(booking, "City Lot");

        Assert.Contains("35 minutes", message.Body);
        Assert.Contains("NPR 100", message.Body);
    }

    [Fact]
    public void A_rejected_license_message_carries_the_reason()
    {
        var message = NotificationMessages.LicenseReviewed(
            DrivingLicenseFor(), ApprovalStatusEnum.Rejected, "Photo is blurry");

        Assert.Equal("License rejected", message.Title);
        Assert.Contains("Photo is blurry", message.Body);
    }

    [Fact]
    public void Ending_reminders_fire_once_at_15_10_5_then_at_the_end_of_the_window()
    {
        var leads = new[] { 15, 10, 5 };

        Assert.Equal(0, BookingReminderService.DueStage(20, leads));
        Assert.Equal(1, BookingReminderService.DueStage(15, leads));
        Assert.Equal(2, BookingReminderService.DueStage(10, leads));
        Assert.Equal(3, BookingReminderService.DueStage(5, leads));
        Assert.Equal(4, BookingReminderService.DueStage(-1, leads));
    }

    [Fact]
    public void A_booking_never_revisits_an_earlier_ending_stage()
    {
        var booking = Booking.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), VehicleTypeEnum.TwoWheeler,
            Now, Now.AddHours(2), 40, 2, 8, 10);

        booking.MarkEndReminderSent(3, Now);
        booking.MarkEndReminderSent(2, Now.AddMinutes(1));

        Assert.Equal(3, booking.EndReminderStage);
        Assert.Equal(Now, booking.EndReminderSentAtUtc);
    }

    [Fact]
    public void A_campaign_push_carries_the_campaign_id_and_its_deep_link_data()
    {
        var campaignId = Guid.NewGuid();
        var message = NotificationMessages.Promotion("Weekend offer", "Save 20%", "{\"promoCode\":\"WEEK20\"}", campaignId);

        Assert.Equal(NotificationTypeEnum.Promotion, message.Type);
        Assert.Equal(campaignId.ToString(), message.Data!["campaignId"]);
        Assert.Equal("WEEK20", message.Data["promoCode"]);

        var json = NotificationWriter.Serialize(message);
        Assert.Equal(campaignId.ToString(), JsonSerializer.Deserialize<Dictionary<string, string>>(json)!["campaignId"]);
    }

    [Fact]
    public void A_scheduled_campaign_can_be_queued_now_but_a_sent_one_cannot_be_cancelled()
    {
        var campaign = NotificationCampaign.Create("t", "b", null, CampaignAudienceEnum.AllUsers, null,
            Now.AddHours(1), Now, Guid.NewGuid());

        Assert.Equal(CampaignStatusEnum.Scheduled, campaign.Status);

        campaign.QueueNow(Now);
        Assert.Equal(CampaignStatusEnum.Draft, campaign.Status);
        Assert.Null(campaign.ScheduledAtUtc);

        campaign.MarkSending(2, Now);
        campaign.MarkSent(Now);
        campaign.Cancel(Now);

        Assert.Equal(CampaignStatusEnum.Sent, campaign.Status);
    }

    [Fact]
    public void A_targeted_campaign_requires_explicit_recipient_ids()
    {
        var validator = new CreateNotificationCampaignCommandValidator();
        var result = validator.Validate(new CreateNotificationCampaignCommand(
            "t", "b", null, CampaignAudienceEnum.SelectedUsers, null, null));

        Assert.Contains(result.Errors, e => e.PropertyName == "TargetIds");
    }

    private static DrivingLicense DrivingLicenseFor()
        => (DrivingLicense)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(DrivingLicense));
}
