using ParkingApp.Application.Jobs.Birthday;
using ParkingApp.Application.Jobs.Withdrawals;
using ParkingApp.Infrastructure;
using ParkingApp.Job.Jobs;

// Parkwo background jobs. Runs as its own process beside the API (same
// database, same secrets), so a slow or failing job can never take a request
// thread. Add new jobs as further hosted services below.
var builder = Host.CreateApplicationBuilder(args);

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

var host = builder.Build();
host.Run();
