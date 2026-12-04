using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using System.Globalization;
using ZEmpireAutoAccessories.Authorization;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;
using ZEmpireAutoAccessories.Services.Interfaces;

// QuestPDF Community license - free for orgs/individuals under its revenue
// threshold, which this shop system qualifies for.
QuestPDF.Settings.License = LicenseType.Community;

var phCulture = CultureInfo.GetCultureInfo("en-PH");
CultureInfo.DefaultThreadCurrentCulture = phCulture;
CultureInfo.DefaultThreadCurrentUICulture = phCulture;
var builder = WebApplication.CreateBuilder(args);

// Add MVC services
builder.Services.AddControllersWithViews(options =>
{
    // Deleting is Admin's alone, everywhere, without each controller
    // having to remember to say so.
    options.Conventions.Add(new AdminOnlyDeleteConvention());
    // The "Saved" pop-up after every form that worked.
    options.Filters.Add<ZEmpireAutoAccessories.Services.SavedToast>();
});

// Add Entity Framework Core + SQL Server
// Who changed what: every save is written down by ActivityRecorder, which
// sits in the save itself so no screen has to remember to. It needs to know
// who is signed in, hence the accessor.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ActivityRecorder>();
builder.Services.AddScoped<ActivityFeed>();

// What a line costs - the one place that says so. See PriceBook.
builder.Services.AddScoped<PriceBook>();

// Each product's low-stock line - the one place it is decided. See ReorderLevels.
builder.Services.AddScoped<ReorderLevels>();

// Why each stock movement happened, costs, suppliers. See StockLedger.
builder.Services.AddScoped<StockLedger>();

builder.Services.AddDbContext<ApplicationDbContext>((services, options) =>
    options.UseSqlServer(
            builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(services.GetRequiredService<ActivityRecorder>()));

// ASP.NET Core Identity mapped to the asp.* tables
builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = false;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

// Where the keys that sign the auth cookie are kept.
//
// Without this they are held in memory and regenerated whenever the process
// restarts, which on shared hosting is every time the application pool
// recycles - after about twenty minutes idle, and on every redeploy. Every
// signed-in user is silently logged out, mid-job, with no explanation. It
// does not show up in testing because a developer's machine rarely sits idle
// long enough.
//
// App_Data is outside the web root and is not published, so the keys survive
// a redeploy and cannot be fetched over HTTP. They are secrets: .gitignore
// keeps them out of the repository.
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(
        Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")))
    // Pinned, so the keys stay readable if the site ever moves to a path or
    // host with a different name.
    .SetApplicationName("ZEmpireAutoAccessories");

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.Name = "ZEmpire.Auth";
    options.Cookie.HttpOnly = true;
});

// Register application services
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IPricingService, PricingService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();

// Which product categories are measured off a roll. Read once at startup from
// appsettings.json so a new film category can be added without a code change
// or a schema change; an absent section keeps the built-in list.
ZEmpireAutoAccessories.Models.UnitOfMeasure.ConfigureLengthCategories(
    builder.Configuration.GetSection("Inventory:LengthCategories").Get<string[]>());

// How wide the film on the roll is. The shop's cut sizes are the size of the
// GLASS, so how much comes off the roll depends on this: a 152 cm windshield
// is two strips of 30 inch film and one of 60 inch, for half the length.
ZEmpireAutoAccessories.Models.SuggestedCutSizes.ConfigureRollWidth(
    builder.Configuration.GetValue<decimal?>("Inventory:RollWidthCm"));

// Categories that are two names for the same shelf. The screens group and
// label by the canonical name so one shelf shows as one heading.
ZEmpireAutoAccessories.Models.ProductCategories.ConfigureAliases(
    builder.Configuration.GetSection("Catalog:EquivalentCategories").Get<Dictionary<string, string>>());
builder.Services.AddScoped<ISalesService, SalesService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IQuotationService, QuotationService>();
builder.Services.AddScoped<ICashieringService, CashieringService>();

// Whether a table a script in Database/ adds has been created yet, so a
// screen can keep working the old way until it has. One per site.
builder.Services.AddSingleton<SchemaStatus>();

// Quotations past their Valid Until date and warranties past their end
// date are marked Expired when the site starts, every six hours, and when
// the screens that show them are opened. See ExpiryService.
builder.Services.AddScoped<ExpiryService>();
builder.Services.AddHostedService<ExpirySweeper>();
// Administration -> Database: the schema scripts, and the nightly backup.
builder.Services.AddScoped<DatabaseScripts>();
builder.Services.AddSingleton<DatabaseBackup>();
builder.Services.AddHostedService<NightlyBackup>();

// Where files kept as evidence live - proof an online payment arrived, proof
// a warranty was claimed - and which payment modes need one.
builder.Services.AddScoped<IProofStore, ProofStore>();

// The intake photographs. Scoped like ProofStore and for the same
// reason: it holds no cache, only a folder path, so there is nothing
// for a singleton to keep.
builder.Services.AddScoped<IChecklistPhotoStore, ChecklistPhotoStore>();

// How much film each panel takes on each class of vehicle, and what that
// makes a document's completion deduct. The cut sizes are a singleton
// because the point of them is the cache; see CutSizeStore.
builder.Services.AddSingleton<ICutSizeStore, CutSizeStore>();
builder.Services.AddScoped<IDocumentStockService, DocumentStockService>();

// Products and categories someone has set by hand as roll goods or pieces,
// overriding the category-name list above. A singleton for its cache, and
// built eagerly below so the overrides are in place before the first request
// rather than when a screen first happens to inject it.
builder.Services.AddSingleton<IMeasureStore, MeasureStore>();

// What is left of each shade, worked out from the last stock count and the
// document lines since it. Scoped: it reads the database every time, because
// the answer moves with every job completed.
builder.Services.AddScoped<IShadeStockService, ShadeStockService>();

// What each completed document took off the shelf, so reversing it takes back
// the same even after a cut size is corrected. A singleton for its cache, the
// same as the cut sizes.
builder.Services.AddSingleton<IStockPostingLog, StockPostingLog>();
ZEmpireAutoAccessories.Models.PaymentModes.Configure(
    builder.Configuration.GetSection("Payments:Modes").Get<string[]>(),
    builder.Configuration.GetSection("Payments:ModesNeedingProof").Get<string[]>(),
    builder.Configuration.GetSection("Payments:RenamedModes").Get<Dictionary<string, string>>(),
    builder.Configuration.GetSection("Payments:ModesGivingChange").Get<string[]>());

var app = builder.Build();

// Constructing it loads the file and hands the overrides to UnitOfMeasure,
// which every screen reads. Do it now: until it happens, a product set by
// hand reads as whatever its category name says, which for a measured product
// means one centimetre coming off the roll instead of a whole windshield.
app.Services.GetRequiredService<IMeasureStore>();

// Configure HTTP request pipeline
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

// Default MVC route
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// One-time bootstrap: ensure roles exist and give SQL-seeded users a password
try
{
    await IdentitySeeder.SeedAsync(
        app.Services,
        app.Configuration,
        app.Services.GetRequiredService<ILogger<Program>>());

    // The payment modes the shop offers, inserted if the table does not
    // already carry them. Insert-only - see PaymentModeSeeder.
    await PaymentModeSeeder.SeedAsync(
        app.Services,
        app.Services.GetRequiredService<ILogger<Program>>());

    // The panels a tint job can be priced against. Insert-only, and it runs
    // before the shades so a fresh database has the whole catalogue shape
    // settled in one pass.
    await PanelSeeder.SeedAsync(
        app.Services,
        app.Services.GetRequiredService<ILogger<Program>>());

    // The shades each tint variant comes in. Also insert-only.
    await ShadeSeeder.SeedAsync(
        app.Services,
        app.Services.GetRequiredService<ILogger<Program>>());
}
catch (Exception ex)
{
    app.Services.GetRequiredService<ILogger<Program>>()
        .LogError(ex, "Identity seeding failed at startup.");
}

app.Run();
