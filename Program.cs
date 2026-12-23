using System.Security.Claims;
using System.Threading.RateLimiting;
using LeadTrack.Components;
using LeadTrack.Data;
using LeadTrack.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
    builder.Configuration.AddJsonFile(".local/connection.json", optional: true)
        .AddUserSecrets<Program>(optional: true).AddEnvironmentVariables();

var connection = builder.Configuration.GetConnectionString("LeadTrack")
    ?? throw new InvalidOperationException("Set ConnectionStrings:LeadTrack or run Scripts/Start-Demo.ps1.");
var seedDemo = builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("LeadTrack:SeedDemo");
builder.Services.AddDbContextFactory<TrackerDb>(options => options.UseMySQL(connection));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<Access>();
builder.Services.AddScoped<LeadService>();
builder.Services.AddScoped<ILeadReader>(sp => sp.GetRequiredService<LeadService>());
builder.Services.AddScoped<ILeadWriter>(sp => sp.GetRequiredService<LeadService>());
builder.Services.AddScoped<FollowUpService>();
builder.Services.AddScoped<ConversationService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<CaptureService>();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/access-denied";
    options.Cookie.Name = "LeadTrack.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Events.OnValidatePrincipal = async context =>
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<IDbContextFactory<TrackerDb>>();
        await using var db = await factory.CreateDbContextAsync();
        if (context.Principal is null || await Access.FindAccountAsync(db, context.Principal) is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("capture", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<TrackerDb>>().CreateDbContextAsync())
{
    await DemoSeeder.InitializeAsync(db, seedDemo);
    var initialPassword = app.Configuration["LeadTrack:AdminPassword"];
    if (!seedDemo && !await db.Users.AnyAsync() && initialPassword is { Length: >= 10 })
    {
        var user = new User { FullName = "Administrator", Role = await db.Roles.SingleAsync(r => r.RoleName == Roles.Admin),
            Email = (app.Configuration["LeadTrack:AdminEmail"] ?? "admin@leadtrack.local").Trim().ToLowerInvariant() };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, initialPassword);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgery();

app.MapPost("/session/sign-in", async (HttpContext http, IAntiforgery csrf, IDbContextFactory<TrackerDb> factory,
    IPasswordHasher<User> passwords) =>
{
    if (!await csrf.IsRequestValidAsync(http)) return Results.BadRequest("Reload the sign-in page.");
    var form = await http.Request.ReadFormAsync();
    var email = form["email"].ToString().Trim().ToLowerInvariant();
    var password = form["password"].ToString();
    if (email.Length is 0 or > 191 || password.Length is 0 or > 128)
        return Results.Redirect("/login?error=1");
    await using var db = await factory.CreateDbContextAsync();
    var user = await db.Users.Include(u => u.Role).SingleOrDefaultAsync(u => u.Email == email && u.IsActive);
    if (user is null || passwords.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        return Results.Redirect("/login?error=1");
    var identity = new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
        new Claim(ClaimTypes.Name, user.FullName),
        new Claim(ClaimTypes.Role, user.Role.RoleName)
    }, CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(new ClaimsPrincipal(identity));
    return Results.Redirect("/");
}).RequireRateLimiting("login");

app.MapPost("/session/sign-out", async (HttpContext http, IAntiforgery csrf) =>
{
    if (!await csrf.IsRequestValidAsync(http)) return Results.BadRequest("Reload the sign-out page.");
    await http.SignOutAsync();
    return Results.Redirect("/login");
}).RequireAuthorization();

app.MapPost("/capture/{slug}/submit", async (string slug, HttpContext http, IAntiforgery csrf, CaptureService capture) =>
{
    if (slug.Length > 48 || !slug.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')) return Results.NotFound();
    if (!await csrf.IsRequestValidAsync(http)) return Results.BadRequest("Reload the enquiry page.");
    var form = await http.Request.ReadFormAsync();
    var input = new EnquiryInput { Name = form["name"].ToString().Trim(), Email = form["email"].ToString().Trim(),
        Company = Inputs.Optional(form["company"]), Phone = Inputs.Optional(form["phone"]), Message = Inputs.Optional(form["message"]) };
    try
    {
        return await capture.ReceiveAsync(slug, input)
            ? Results.Redirect($"/capture/{slug}?sent=true") : Results.NotFound();
    }
    catch (WorkspaceException)
    {
        return Results.Redirect($"/capture/{slug}?error=true");
    }
}).RequireRateLimiting("capture");

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
