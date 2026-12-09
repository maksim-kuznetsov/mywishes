using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using MyWishes.Api.Data;
using MyWishes.Api.Domain;
using MyWishes.Api.Features.Auth;
using MyWishes.Api.Features.Products;
using MyWishes.Api.Features.Products.Http;
using MyWishes.Api.Features.Products.Resolvers;
using MyWishes.Api.Features.Public;
using MyWishes.Api.Features.Reservations;
using MyWishes.Api.Features.Uploads;
using MyWishes.Api.Features.Wishlists;
using Serilog;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, logger) => logger
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services
    .AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

// Для API не редиректим на страницу логина, а отдаём 401/403.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "mywishes.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "mywishes.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddAuthorization();
builder.Services.AddOpenApi();

// Не читаем слишком большие multipart-тела целиком: отклоняем до буферизации.
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 6 * 1024 * 1024;
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 6 * 1024 * 1024;
});

// Защита ручек от спама. Лимиты намеренно фактически отключены в Development,
// чтобы локальная разработка, e2e и интеграционные тесты не упирались в 429.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    var disabled = builder.Environment.IsDevelopment();
    static FixedWindowRateLimiterOptions Window(int permitLimit) => new()
    {
        PermitLimit = permitLimit,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
    };

    static string Partition(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    var publicLimit = disabled ? int.MaxValue : 100;
    var authLimit = disabled ? int.MaxValue : 10;
    var uploadsLimit = disabled ? int.MaxValue : 20;
    var productsLimit = disabled ? int.MaxValue : 30;

    options.AddPolicy("public", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(Partition(httpContext), _ => Window(publicLimit)));
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(Partition(httpContext), _ => Window(authLimit)));
    options.AddPolicy("uploads", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(Partition(httpContext), _ => Window(uploadsLimit)));
    options.AddPolicy("products", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(Partition(httpContext), _ => Window(productsLimit)));
});

// Резолвинг товаров маркетплейсов: один именованный HttpClient с SSRF-защитой и без
// авто-редиректов, поверх него — адаптер под каждый маркетплейс, плюс кэш в памяти.
builder.Services
    .AddHttpClient("products", client =>
    {
        client.Timeout = TimeSpan.FromSeconds(5);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
    })
    .ConfigurePrimaryHttpMessageHandler(() =>
    {
        // SsrfGuardHandler удалён в Task 3: защита ставится через ConnectCallback на самом handler.
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false };
        SsrfGuard.Configure(handler);
        return handler;
    });

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IProductResolver>(sp =>
    new WildberriesResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")));
builder.Services.AddSingleton<IProductResolver>(sp =>
    new OzonResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")));
builder.Services.AddSingleton<IProductResolver>(sp =>
    new YandexMarketResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")));
builder.Services.AddSingleton<IProductResolver>(sp =>
    new AvitoResolver(sp.GetRequiredService<IHttpClientFactory>().CreateClient("products")));
builder.Services.AddSingleton<IProductImageStore, ProductImageStore>();
builder.Services.AddSingleton<MarketplaceResolver>();

// Enum'ы в JSON — строками ("Birthday", "Unlisted"), удобнее для SPA.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Ключи DataProtection (шифрование cookie входа и antiforgery) пишем на диск,
// иначе при пересоздании контейнера они теряются и всех разлогинит.
var keysPath = builder.Configuration.GetValue<string>("DataProtection:KeysPath");
if (string.IsNullOrWhiteSpace(keysPath))
{
    keysPath = Path.Combine(builder.Environment.ContentRootPath, "storage", "keys");
}
Directory.CreateDirectory(keysPath);
builder.Services
    .AddDataProtection()
    .SetApplicationName("MyWishes")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));

var app = builder.Build();

// По флагу Database:MigrateOnStartup (по умолчанию false) накатываем миграции EF Core
// при старте — до того, как приложение начнёт обслуживать трафик.
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// За TLS-терминирующим прокси (edge Caddy + nginx) берём реальный proto/IP из
// X-Forwarded-*, чтобы cookie получала флаг Secure, а rate limiter считал по клиентскому IP.
// Порт API наружу не публикуется — его достаёт только web из сети compose,
// поэтому доверяем любому прокси.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Раздача загруженных картинок (см. доку: storage/uploads/{yyyy}/{MM}).
var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "storage", "uploads");
Directory.CreateDirectory(uploadsPath);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = context =>
    {
        // Не даём браузеру «додумывать» тип файла; кэшируем неизменяемые имена.
        context.Context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    },
});

app.UseSerilogRequestLogging(options =>
{
    // Не логируем сырой путь: у manage-ручек в нём секретный токен.
    options.MessageTemplate = "HTTP {RequestMethod} {SanitizedPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        diagnosticContext.Set("SanitizedPath", MaskRequestPath(httpContext.Request.Path));
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }))
    .WithName("Health")
    .WithTags("System");

app.MapAuthEndpoints();
app.MapWishlistEndpoints();
app.MapWishItemEndpoints();
app.MapPublicEndpoints();
app.MapReservationEndpoints();
app.MapUploadEndpoints();

// Аварийный выключатель: при Resolvers:Enabled=false эндпоинт не регистрируется вовсе → 404,
// фронт прячет кнопку импорта. Позволяет отключить фичу без деплоя.
if (app.Configuration.GetValue("Resolvers:Enabled", true))
{
    app.MapProductEndpoints();
}

app.Run();

// Нужно для интеграционных тестов (WebApplicationFactory<Program>).
public partial class Program
{
    private const string ReservationPathPrefix = "/api/public/reservations/";

    /// <summary>Маскирует manage-токен брони в пути запроса, чтобы он не попадал в логи.</summary>
    public static string MaskRequestPath(PathString path)
    {
        var value = path.Value ?? string.Empty;
        return value.StartsWith(ReservationPathPrefix, StringComparison.OrdinalIgnoreCase) && value.Length > ReservationPathPrefix.Length
            ? ReservationPathPrefix + "***"
            : value;
    }
}
