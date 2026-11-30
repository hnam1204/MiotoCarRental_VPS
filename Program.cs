using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using MiotoCarRental.Data;
using MiotoCarRental.Endpoints;
using MiotoCarRental.Services;

var builder = WebApplication.CreateBuilder(args);

// Cấu hình kiến trúc Razor Pages (MVVM PageModel) thay cho MVC truyền thống
builder.Services.AddRazorPages();

// Cấu hình Health Checks phục vụ kiểm tra trạng thái ứng dụng khi triển khai VPS
builder.Services.AddHealthChecks();

// Cấu hình Swagger / OpenAPI Documentation tích hợp khóa bảo mật JWT Bearer Token
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "EcoBike Platform Web APIs (Secured by Bearer Token)",
        Version = "v1",
        Description = "Hệ thống API cho thuê xe máy điện EcoBike (.NET 9 Minimal APIs). BẮT BUỘC xác thực Bearer Token: Gọi POST /api/auth/token (hoặc lấy Token tại trang /Admin) rồi bấm nút 'Authorize' ở góc phải để mở khóa API."
    });

    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Nhập mã JWT Token của bạn vào ô bên dưới (lấy từ POST /api/auth/token). Không cần gõ chữ 'Bearer ' ở đầu."
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });

    // Chỉ đưa các RESTful JSON API (/api/*) vào tài liệu OpenAPI, loại bỏ các form HTML nội bộ tránh lỗi sinh schema
    c.DocInclusionPredicate((_, api) =>
    {
        var path = api.RelativePath?.TrimStart('/');
        return !string.IsNullOrEmpty(path) && path.StartsWith("api/", StringComparison.OrdinalIgnoreCase);
    });
});

// Cấu hình Cookie Authentication (cho Web UI) & JWT Bearer Authentication (bắt buộc cho REST API)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
    })
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiBearerAuthenticationHandler>(
        ApiBearerDefaults.AuthenticationScheme, _ => { });

builder.Services.AddAuthorization();

// Tầng Data Access Layer: Entity Framework Core với SQLite
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=mioto.db";

// Đảm bảo thư mục lưu trữ cơ sở dữ liệu SQLite tồn tại (cho môi trường VPS / Linux)
try
{
    var builderConn = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
    if (!string.IsNullOrEmpty(builderConn.DataSource) && builderConn.DataSource != ":memory:" && !builderConn.DataSource.StartsWith(":"))
    {
        var dir = Path.GetDirectoryName(builderConn.DataSource);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
catch { }

builder.Services.AddDbContext<MiotoDbContext>(options =>
    options.UseSqlite(connectionString));

// Tầng Business Logic Layer (Services)
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IVnPayService, VnPayService>();
builder.Services.AddScoped<ISepayService, SepayService>();
builder.Services.AddScoped<IEcoBotService, EcoBotService>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<IPasswordService, PasswordService>();
builder.Services.AddSingleton<IApiTokenService, ApiTokenService>();

var app = builder.Build();

// Tự động khởi tạo Database và nạp 16 xe điện mẫu khi chạy ứng dụng
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<MiotoDbContext>();
        DbInitializer.Initialize(context);
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Có lỗi xảy ra khi nạp dữ liệu mẫu ban đầu.");
    }
}

// Cấu hình Forwarded Headers cho môi trường Nginx Reverse Proxy trên Linux VPS
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                       Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

// Health check endpoints phục vụ kiểm tra tự động khi deploy (Zero-downtime health-check)
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "EcoBike", timestamp = DateTime.UtcNow })).AllowAnonymous();
app.MapGet("/healthz", () => Results.Ok(new { status = "Healthy", service = "EcoBike", timestamp = DateTime.UtcNow })).AllowAnonymous();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Chỉ chuyển hướng HTTPS nếu được bật rõ ràng trong cấu hình (tránh cảnh báo port HTTPS trên Kestrel HTTP hoặc sau Nginx SSL Termination)
var httpsRedirectionEnabled = builder.Configuration.GetValue<bool>("HttpsRedirection:Enabled", false);
if (httpsRedirectionEnabled && !app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
        }
    }
});
app.UseRouting();

// Kích hoạt Swagger JSON (/swagger/v1/swagger.json) & Official Swashbuckle UI (/swagger-ui)
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "EcoBike API v1");
    c.RoutePrefix = "swagger-ui";
});

// Thứ tự Middleware: Authentication -> Authorization
app.UseAuthentication();
app.UseAuthorization();

// Ánh xạ Frontend Razor Pages (MVVM) & Backend Minimal Web APIs (Endpoints)
app.MapRazorPages();
app.MapEcoBikeEndpoints();

app.Run();
