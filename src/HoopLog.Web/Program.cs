namespace HoopLog
{
    using Data;
    using Data.Models;
    using Authorization;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Mvc.Authorization;
    using Microsoft.EntityFrameworkCore;
    using Services;
    using Services.Seeding;

    public class Program
    {
        public static async Task Main(string[] args)
        {
            DotNetEnv.Env.TraversePath().Load();
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            builder.Services.AddControllersWithViews(options => options.Filters.Add(new AuthorizeFilter()));

            builder.Services.AddAuthorization(options =>
                options.AddPolicy("Coach", policy => policy.AddRequirements(new CoachRequirement())));
            builder.Services.AddScoped<IAuthorizationHandler, CoachRequirementHandler>();

            builder.Services.AddScoped<IAccountService, AccountService>();
            builder.Services.AddScoped<IAdminTeamService, AdminTeamService>();
            builder.Services.AddScoped<IAdminUserService, AdminUserService>();
            builder.Services.AddScoped<IDrillService, DrillService>();
            builder.Services.AddScoped<ISessionService, SessionService>();
            builder.Services.AddScoped<ITeamService, TeamService>();

            builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));
            builder.Services.AddScoped<IdentitySeeder>();
            builder.Services.AddScoped<DemoDataSeeder>();

            builder.Services.AddDbContext<HoopLogDbContext>(options =>
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

            builder.Services.AddIdentity<User, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.SignIn.RequireConfirmedAccount = false;
                // Existing schema was created with 128-char Identity key columns.
                options.Stores.MaxLengthForKeys = 128;
            })
            .AddEntityFrameworkStores<HoopLogDbContext>()
            .AddDefaultTokenProviders();

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.SlidingExpiration = true;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
            });

            // Identity normally re-checks the login cookie against the database every 30 minutes. On each
            // check it reloads the user's roles (the user stays logged in). Checking on every request makes a
            // role change, such as removing an administrator, apply on that user's next request.
            builder.Services.Configure<SecurityStampValidatorOptions>(options =>
                options.ValidationInterval = TimeSpan.Zero);

            var app = builder.Build();

            // Before the app accepts requests: bring the database schema up to date, add the roles and
            // the administrator account if they are missing, then add demo data if there are no teams yet.
            using (var scope = app.Services.CreateScope())
            {
                await scope.ServiceProvider.GetRequiredService<HoopLogDbContext>().Database.MigrateAsync();
                await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
                await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync();
            }

            // Configure the HTTP request pipeline.
            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Home/Error/500");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            // Renders a custom page for error responses that would otherwise have an empty body.
            app.UseStatusCodePagesWithReExecute("/Home/Error/{0}");

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            // Area route first, so /Administration/... is matched with its area before the default route.
            // {area:exists} only matches area names that controllers declare with [Area].
            app.MapControllerRoute(
                name: "areas",
                pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");

            await app.RunAsync();
        }
    }
}
