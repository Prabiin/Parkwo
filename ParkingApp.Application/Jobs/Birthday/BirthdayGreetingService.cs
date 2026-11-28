using ParkingApp.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ParkingApp.Application.Common.Interfaces;

namespace ParkingApp.Application.Jobs.Birthday;

/// <summary>
/// Sends one birthday email to every rider whose birthday is <c>today</c>
/// (Kathmandu date) and who has an email on file. Safe to run more than once a
/// day: a rider is marked after a successful send and skipped afterwards, and
/// a failed send is simply retried by the next run.
/// </summary>
public sealed class BirthdayGreetingService(
    IApplicationDbContext context,
    IEmailSender emailSender,
    INotificationWriter notifications,
    ILogger<BirthdayGreetingService> logger)
{
    public async Task<int> RunAsync(DateOnly today, CancellationToken cancellationToken = default)
    {
        var (month, day) = BirthdaysCelebratedOn(today);

        var query = context.Users
            .Where(u => u.Email != null
                        && u.DateOfBirth != null
                        && (u.LastBirthdayGreetingYear == null || u.LastBirthdayGreetingYear < today.Year));

        // 29 February birthdays are celebrated on 28 February in non-leap years.
        query = month == 2 && day == 28 && !DateTime.IsLeapYear(today.Year)
            ? query.Where(u => u.DateOfBirth!.Value.Month == 2
                               && (u.DateOfBirth!.Value.Day == 28 || u.DateOfBirth!.Value.Day == 29))
            : query.Where(u => u.DateOfBirth!.Value.Month == month && u.DateOfBirth!.Value.Day == day);

        var users = await query.ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var user in users)
        {
            try
            {
                await emailSender.SendAsync(
                    user.Email!,
                    "Happy birthday from Parkwo",
                    BuildBody(user.FullName),
                    cancellationToken);

                user.LastBirthdayGreetingYear = today.Year;
                notifications.ToUser(user.Id, NotificationMessages.BirthdayGreeting(user.FullName));
                await context.SaveChangesAsync(cancellationToken);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad address must not stop everyone else's greeting.
                logger.LogWarning(ex, "Birthday email to user {UserId} failed; it will be retried on the next run.", user.Id);
            }
        }

        logger.LogInformation("Birthday job for {Date}: {Sent} of {Due} emails sent.", today, sent, users.Count);
        return sent;
    }

    public static (int Month, int Day) BirthdaysCelebratedOn(DateOnly today) => (today.Month, today.Day);

    public static string BuildBody(string? fullName)
    {
        var firstName = string.IsNullOrWhiteSpace(fullName)
            ? "there"
            : fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

        return $"""
            Hi {firstName},

            Happy birthday from all of us at Parkwo! We hope your day is full of easy rides and open parking spaces.

            Thanks for parking with us.

            — Team Parkwo
            """;
    }
}
