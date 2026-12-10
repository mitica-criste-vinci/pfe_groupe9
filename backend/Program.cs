using Kineline.Api.Features.Waitlists;
using System.Security.Claims;
using System.Text;
using Kineline.Api.Auth;
using Kineline.Api.Configuration;
using Kineline.Api.Data;
using Kineline.Api.Features.Attendance;
using Kineline.Api.Features.Closures;
using Kineline.Api.Features.Email;
using Kineline.Api.Features.ClosurePeriods;
using Kineline.Api.Features.Admin;
using Kineline.Api.Features.Notifications;
using Kineline.Api.Features.SubscriptionExtensions;
using Kineline.Api.Filters;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

DotEnvConfiguration.Load();
// « dotnet run -- --seed-demo » : remplit la base avec le scénario de démo puis s’arrête.
var seedDemo = args.Contains("--seed-demo");
var seedWaitlists = args.Contains("--seed-waitlists");
args = args.Where(argument => argument is not ("--seed-demo" or "--seed-waitlists")).ToArray();
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException(
                           "La chaîne ConnectionStrings:DefaultConnection est requise.");
var jwtKey = builder.Configuration["Jwt:Key"]
             ?? throw new InvalidOperationException(
                 "La clé Jwt:Key doit être définie dans le fichier .env ou l’environnement.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "Kineline.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "Kineline.Web";

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("La clé JWT doit contenir au moins 32 octets.");

const string angularDev = "AngularDev";
builder.Services.AddCors(options => options.AddPolicy(angularDev, policy => policy
    .WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddControllers();
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IInactiveClientReminderService, InactiveClientReminderService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = ClaimTypes.Name,
        RoleClaimType = ClaimTypes.Role
    });
builder.Services.AddAuthorization();

builder.Services.AddScoped<RequireActivityFilter>();

builder.Services.AddScoped<IActivityService, ActivityService>();
builder.Services.AddScoped<ISessionsService, SessionsService>();
builder.Services.AddScoped<ReservationsService>();
builder.Services.AddScoped<IReservationsService>(sp => sp.GetRequiredService<ReservationsService>());
builder.Services.AddScoped<IWaitlistsService, WaitlistsService>();
builder.Services.AddHostedService<WaitlistPromotionWorker>();
builder.Services.AddScoped<IClosuresService, ClosuresService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IAdminStatisticsService, AdminStatisticsService>();
builder.Services.AddScoped<IAdminClientsService, AdminClientsService>();
builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection(PaymentOptions.SectionName));
builder.Services.AddSingleton<IPaymentProvider, FakePaymentProvider>();
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddScoped<IDeskAccountService, DeskAccountService>();
builder.Services.AddScoped<ScheduleManagementService>();
builder.Services.AddScoped<ISubscriptionManagementService, SubscriptionManagementService>();
builder.Services.AddScoped<ISubscriptionExtensionRequestsService, SubscriptionExtensionRequestsService>();
builder.Services.AddHostedService<SessionGenerationWorker>();
builder.Services.AddHostedService<PublicHolidayCancellationWorker>();
builder.Services.AddHostedService<InactiveClientEmailWorker>();
builder.Services.AddHostedService<LowAttendanceCancellationWorker>();

var app = builder.Build();
app.UseCors(angularDev);
app.UseAuthentication();
app.UseAuthorization();

// Docker Compose : la base démarre vide, l'API applique elle-même les migrations EF Core.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}

await AuthRoleSeeder.EnsureRolesAsync(app.Services);
await CatalogSeeder.EnsureCatalogAsync(app.Services);
if (seedWaitlists)
{
    await WaitlistDemoSeeder.RunAsync(app.Services);
    return;
}
if (seedDemo)
{
    await DemoSeeder.RunAsync(app.Services);
    return;
}

app.MapControllers();
app.Run();