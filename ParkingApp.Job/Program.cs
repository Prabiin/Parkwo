using ParkingApp.Application.Jobs.Birthday;
using ParkingApp.Application.Jobs.BookingReminders;
using ParkingApp.Application.Jobs.Notifications;
using ParkingApp.Application.Jobs.Withdrawals;
using ParkingApp.Infrastructure;
using ParkingApp.Job.Jobs;

// Parkwo background jobs. Runs as its own process beside the API (same
// database, same secrets), so a slow or failing job can never take a request
// thread. Add new jobs as further hosted services below.
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddRouting();

// Same registrations as the API (DbContext, email sender, bank gateway,
// settings), so it needs the same secrets: see README "Secrets".
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);

// Birthday emails: daily at Jobs:BirthdayEmail:RunAt (Kathmandu time).
builder.Services.AddScoped<BirthdayGreetingService>();
builder.Services.AddSingleton(builder.Configuration.GetSection(BirthdayEmailJobOptions.SectionName).Get<BirthdayEmailJobOptions>()
                              ?? new BirthdayEmailJobOptions());
builder.Services.AddHostedService<BirthdayEmailJob>();

// Owner withdrawals: every Jobs:WithdrawalProcessing:IntervalMinutes (default 60).
builder.Services.AddScoped<WithdrawalProcessingService>();
builder.Services.AddSingleton(builder.Configuration.GetSection(WithdrawalProcessingJobOptions.SectionName).Get<WithdrawalProcessingJobOptions>()
                              ?? new WithdrawalProcessingJobOptions());
builder.Services.AddHostedService<WithdrawalProcessingJob>();

// Push notifications: the API queues them (Notifications table); this sends
// them through Firebase every Jobs:NotificationDispatch:IntervalSeconds (default 5).
builder.Services.AddScoped<NotificationDispatchService>();
builder.Services.AddSingleton(builder.Configuration.GetSection(NotificationDispatchJobOptions.SectionName).Get<NotificationDispatchJobOptions>()
                              ?? new NotificationDispatchJobOptions());
builder.Services.AddHostedService<NotificationDispatchJob>();

// BackOffice campaigns: resolve audiences into notification rows every
// Jobs:CampaignDispatch:IntervalSeconds (default 30). Push delivery stays with
// NotificationDispatchJob, which multicasts campaign rows in groups.
builder.Services.AddScoped<CampaignDispatchService>();
builder.Services.AddSingleton(builder.Configuration.GetSection(CampaignDispatchOptions.SectionName).Get<CampaignDispatchOptions>()
                              ?? new CampaignDispatchOptions());
builder.Services.AddHostedService<CampaignDispatchJob>();

// Booking reminders ("starts soon", "rider arriving", "time almost up"): every minute.
builder.Services.AddScoped<BookingReminderService>();
builder.Services.AddSingleton(builder.Configuration.GetSection(BookingReminderOptions.SectionName).Get<BookingReminderOptions>()
                              ?? new BookingReminderOptions());
builder.Services.AddHostedService<BookingReminderJob>();

var host = builder.Build();
host.Run();
