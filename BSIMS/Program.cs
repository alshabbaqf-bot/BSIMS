using BSIMS.Data;
using BSIMS.Data.Seed;
using BSIMS.Models.Identity;
using BSIMS.Services.Anomalies;
using BSIMS.Services.Audit;
using BSIMS.Services.Dashboard;
using BSIMS.Services.Detection;
using BSIMS.Services.Detection.Evaluators;
using BSIMS.Services.Identity;
using BSIMS.Services.Import;
using BSIMS.Services.Numbers;
using BSIMS.Services.Rules;
using BSIMS.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------

// Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Identity: users, roles, sign-in cookie and claims
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = false;        // Users sign in with a username; email is optional.
        options.SignIn.RequireConfirmedAccount = false; // No email service; accounts are created by an Admin.
        options.Password.RequiredLength = 8;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();

// Must come after AddIdentity, otherwise Identity's defaults overwrite these settings.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    
    // Idle timeout: users who are inactive for 30 minutes must sign in again
    // (OWASP range for lower-risk applications). Sliding expiration renews the
    // cookie while the user is active, so active work is not interrupted.
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
});

// How often a signed-in user's security stamp is compared with the database (default 30 min).
// A deactivated user, a role change or a password reset then ends the session within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

// Authorization (Secure by default): every endpoint requires a signed-in user unless it is
// marked [AllowAnonymous]. Role checks are added per controller with [Authorize(Roles = ...)].
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// MVC
builder.Services.AddControllersWithViews();

// Application services
builder.Services.AddScoped<IAuditService, AuditService>();

builder.Services.AddScoped<IImportService, ImportService>();

// One registration per file format; ImportService receives all of them and picks by extension.
builder.Services.AddSingleton<ITabularFileReader, CsvFileReader>();
builder.Services.AddSingleton<ITabularFileReader, ExcelFileReader>();

builder.Services.AddScoped<IDetectionService, DetectionService>();

builder.Services.AddSingleton<IRuleEvaluator, QuarantineEarlyExitEvaluator>();
builder.Services.AddSingleton<IRuleEvaluator, QuarantineOwnerMismatchEvaluator>();
builder.Services.AddSingleton<IRuleEvaluator, InvalidTransitionEvaluator>();
builder.Services.AddSingleton<IRuleEvaluator, MaxDaysInStatusEvaluator>();
builder.Services.AddSingleton<IRuleEvaluator, PostQuarantineStateEvaluator>();

builder.Services.AddScoped<IDashboardService, DashboardService>();

builder.Services.AddScoped<IAnomalyService, AnomalyService>();

builder.Services.AddScoped<INumberService, NumberService>();

builder.Services.AddScoped<IRuleService, RuleService>();

builder.Services.AddScoped<IUserService, UserService>();

var app = builder.Build();

// ---------- Start-up ----------

// Seed roles, the first Admin, allowed transitions and rules. Each step skips itself if already done.
using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

// ---------- HTTP pipeline ----------

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Empty error responses (e.g. 404) show a friendly page instead of a blank one.
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus/{0}");

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// CSS, JavaScript and images must load on the login page, before the user signs in.
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();