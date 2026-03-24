using Microsoft.AspNetCore.Authentication.Cookies;
using Serilog;
using CCS.PaymentAdvice.SP.Admin.Services;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting MVC Admin Portal web host");
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services));

    // Add services to the container.
    builder.Services.AddControllersWithViews();

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<IAdminAuthService, AdminAuthService>();
    builder.Services.AddScoped<IInstitutionAdminService, InstitutionAdminService>();
    builder.Services.AddScoped<IDashboardService, DashboardService>();
    builder.Services.AddScoped<IPaymentAdvicesAdminService, PaymentAdvicesAdminService>();
    builder.Services.AddScoped<IPolicyAdminService, PolicyAdminService>();
    builder.Services.AddScoped<IAdminUserService, AdminUserService>();
    builder.Services.AddScoped<IAdminCredentialService, AdminCredentialService>();
    builder.Services.AddScoped<IAuditLogService, AuditLogService>();
    builder.Services.AddScoped<ISystemSettingsAdminService, SystemSettingsAdminService>();
    builder.Services.AddScoped<IRoleService, RoleService>();
    builder.Services.AddScoped<IUnitService, UnitService>();
    builder.Services.AddScoped<IDesignationService, DesignationService>();
    builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
    builder.Services.AddScoped<IEmailModuleService, EmailModuleService>();
    builder.Services.AddHostedService<EmailDispatcherBackgroundService>();

    builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options =>
        {
            options.LoginPath = "/Login";
            options.LogoutPath = "/Logout";
            options.AccessDeniedPath = "/Home/AccessDenied";
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = true;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

    var app = builder.Build();

    app.UseSerilogRequestLogging();

    // Configure the HTTP request pipeline.
    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    app.UseHttpsRedirection();
    app.UseStaticFiles();

    app.UseRouting();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");

    // Bootstrap default admin password
    using (var scope = app.Services.CreateScope())
    {
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var connString = config.GetConnectionString("DefaultConnection");
        using var conn = new Microsoft.Data.SqlClient.SqlConnection(connString);
        await conn.OpenAsync();
        
        using var checkCmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT PasswordHash FROM AdminUsers WHERE Username = 'admin'", conn);
        var currentHash = await checkCmd.ExecuteScalarAsync() as string;
        
        // If the hash is "PENDING_HASH" or it doesn't look like a v3 ASP.NET Identity Hash (which starts with AQAAAA and is long), overwrite it.
        if (currentHash == "PENDING_HASH" || (currentHash != null && !currentHash.StartsWith("AQAAAA")))
        {
            Log.Information("Bootstrapping/Migrating default 'admin' user password hash...");
            var defaultPassword = "Admin123!";
            
            var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<object>();
            var targetHash = hasher.HashPassword(null!, defaultPassword);

            using var updateCmd = new Microsoft.Data.SqlClient.SqlCommand("UPDATE AdminUsers SET PasswordHash = @Hash WHERE Username = 'admin'", conn);
            updateCmd.Parameters.AddWithValue("@Hash", targetHash);
            await updateCmd.ExecuteNonQueryAsync();
            Log.Information("Default 'admin' user seeded/migrated successfully.");
        }
    }

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Admin Portal terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
