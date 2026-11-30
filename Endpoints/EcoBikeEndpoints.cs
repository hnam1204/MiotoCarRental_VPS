using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiotoCarRental.Data;
using MiotoCarRental.Helpers;
using MiotoCarRental.Models;
using MiotoCarRental.Models.Entities;
using MiotoCarRental.Services;
using MiotoCarRental.ViewModels;

namespace MiotoCarRental.Endpoints
{
    public static class EcoBikeEndpoints
    {
        public static void MapEcoBikeEndpoints(this WebApplication app)
        {
            // Redirect legacy /Home routes to Razor Pages root
            app.MapGet("/Home", () => Results.Redirect("/"));
            app.MapGet("/Home/Index", () => Results.Redirect("/"));
            app.MapGet("/Stations", () => Results.Redirect("/Home/Stations"));
            app.MapGet("/Vehicles/Index", (HttpContext ctx) => Results.Redirect("/Vehicles" + ctx.Request.QueryString));
            app.MapGet("/Host/Index", () => Results.Redirect("/Host"));
            app.MapGet("/Admin/Index", () => Results.Redirect("/Admin"));

            // =========================================================================
            // 1. RESTful JSON APIs (.NET Core 9 Web API Layer - Bảo vệ bằng JWT Bearer Token)
            // =========================================================================
            app.MapGet("/swagger", () => Results.Redirect("/swagger/index.html"));
            app.MapGet("/api-docs", () => Results.Redirect("/swagger/index.html"));
            app.MapGet("/react", () => Results.Redirect("/react/index.html"));

            // Endpoint công khai duy nhất để xác thực tài khoản và cấp mã JWT Bearer Token
            app.MapPost("/api/auth/token", async (MiotoDbContext db, IPasswordService passwordService, IApiTokenService tokenService, [FromBody] ApiTokenRequestDto req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
                {
                    return Results.BadRequest(new { success = false, message = "Vui lòng nhập đầy đủ Email và Password để nhận API Token." });
                }

                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == req.Email.Trim().ToLower());
                if (user == null)
                {
                    return Results.Json(new { success = false, message = "Tài khoản hoặc mật khẩu không chính xác." }, statusCode: 401);
                }

                var verify = passwordService.VerifyAndUpgrade(user, req.Password.Trim());
                if (verify == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
                {
                    return Results.Json(new { success = false, message = "Tài khoản hoặc mật khẩu không chính xác." }, statusCode: 401);
                }

                if (verify == Microsoft.AspNetCore.Identity.PasswordVerificationResult.SuccessRehashNeeded)
                {
                    await db.SaveChangesAsync();
                }

                var jwt = tokenService.GenerateToken(user);
                return Results.Ok(new
                {
                    success = true,
                    tokenType = "Bearer",
                    accessToken = jwt,
                    expiresIn = 86400,
                    user = new
                    {
                        user.Id,
                        user.FullName,
                        user.Email,
                        Role = user.Role.ToString()
                    },
                    guide = "Sao chép chuỗi accessToken ở trên -> bấm nút 'Authorize' (biểu tượng ổ khóa ở góc trên bên phải Swagger) -> dán Token vào để mở khóa toàn bộ API."
                });
            }).AllowAnonymous().DisableAntiforgery();

            // Nhóm API bắt buộc xác thực bằng Bearer Token (phải nhập Token mới sử dụng được)
            var api = app.MapGroup("/api").RequireAuthorization(new AuthorizeAttribute
            {
                AuthenticationSchemes = ApiBearerDefaults.AuthenticationScheme
            });

            api.MapGet("/vehicles", async (MiotoDbContext db, VehicleCategory? category, string? city, string? brand, bool? requiresLicense, decimal? maxPrice, string? search) =>
            {
                var query = db.Vehicles.Where(v => v.Status == VehicleStatus.Active).AsQueryable();
                if (category.HasValue) query = query.Where(v => v.Category == category.Value);
                if (requiresLicense.HasValue) query = query.Where(v => v.RequiresLicenseA1 == requiresLicense.Value);

                var vehicles = await query.ToListAsync();
                if (maxPrice.HasValue && maxPrice.Value > 0)
                {
                    vehicles = vehicles.Where(v => v.PricePerDay <= maxPrice.Value).ToList();
                }
                if (!string.IsNullOrWhiteSpace(city))
                {
                    vehicles = vehicles.Where(v => VietnameseSearchHelper.MatchesText(v.City, city) || VietnameseSearchHelper.MatchesText(v.Address, city)).ToList();
                }
                if (!string.IsNullOrWhiteSpace(brand))
                {
                    vehicles = vehicles.Where(v => VietnameseSearchHelper.MatchesText(v.Brand, brand)).ToList();
                }
                if (!string.IsNullOrWhiteSpace(search))
                {
                    vehicles = vehicles.Where(v => VietnameseSearchHelper.MatchesVehicle(v, search)).ToList();
                }

                var list = vehicles.Select(v => new
                {
                    v.Id,
                    v.Brand,
                    v.Model,
                    v.LicensePlate,
                    v.YearManufacture,
                    Category = v.Category.ToString(),
                    CategoryId = (int)v.Category,
                    v.BatteryRangeKm,
                    v.MaxSpeedKmH,
                    v.BatteryType,
                    v.RequiresLicenseA1,
                    v.PricePerDay,
                    v.City,
                    v.District,
                    v.Address,
                    v.InstantBooking,
                    v.ThumbnailUrl,
                    v.LimitKmPerDay
                }).OrderBy(v => v.PricePerDay);

                return Results.Ok(list);
            });

            api.MapGet("/sync-vehicle-images", [Authorize(AuthenticationSchemes = ApiBearerDefaults.AuthenticationScheme, Roles = "Admin")] (MiotoDbContext db) =>
            {
                DbInitializer.Initialize(db);
                return Results.Ok(new { success = true, message = "Đã làm sạch và cập nhật hình ảnh chính hãng 100% cho toàn bộ xe máy điện!" });
            });

            api.MapGet("/vehicles/{id:int}", async (int id, MiotoDbContext db) =>
            {
                var v = await db.Vehicles.Include(x => x.Host).FirstOrDefaultAsync(x => x.Id == id);
                if (v is null) return Results.NotFound(new { message = "Không tìm thấy phương tiện" });
                return Results.Ok(new
                {
                    v.Id,
                    v.Brand,
                    v.Model,
                    v.LicensePlate,
                    v.YearManufacture,
                    Category = v.Category.ToString(),
                    v.BatteryRangeKm,
                    v.MaxSpeedKmH,
                    v.BatteryType,
                    v.RequiresLicenseA1,
                    v.PricePerDay,
                    v.City,
                    v.District,
                    v.Address,
                    v.InstantBooking,
                    v.ThumbnailUrl,
                    v.Description,
                    HostName = v.Host?.FullName ?? "Đối tác EcoBike"
                });
            });

            api.MapGet("/stats", async (MiotoDbContext db) =>
            {
                var vehicles = await db.Vehicles.ToListAsync();
                var bookings = await db.Bookings.ToListAsync();
                var totalGmv = bookings.Where(b => b.Status != BookingStatus.Cancelled).Sum(b => b.GrossTotalAmount);
                return Results.Ok(new
                {
                    Architecture = "ReactJS Frontend (ClientApp) + ASP.NET Core 9.0 Web API + 3-Layer Services",
                    TotalVehicles = vehicles.Count,
                    TotalUsers = await db.Users.CountAsync(),
                    TotalBookings = bookings.Count,
                    TotalGMV = totalGmv,
                    PlatformCommission = Math.Round(totalGmv * 0.15m, 0),
                    Categories = new
                    {
                        Economy = vehicles.Count(v => v.Category == VehicleCategory.Economy),
                        MidRange = vehicles.Count(v => v.Category == VehicleCategory.MidRange),
                        Touring = vehicles.Count(v => v.Category == VehicleCategory.Touring),
                        SportPremium = vehicles.Count(v => v.Category == VehicleCategory.SportPremium)
                    }
                });
            });

            api.MapGet("/coupons", async (MiotoDbContext db) =>
            {
                var coupons = await db.DiscountCoupons
                    .Where(c => c.IsActive && c.BadgeLabel != "HỘ CHIẾU XANH" && c.ExpiryDate >= DateTime.Today && (c.UsageLimit <= 0 || c.UsedCount < c.UsageLimit))
                    .OrderBy(c => c.Id)
                    .Select(c => new
                    {
                        c.Id,
                        c.Code,
                        c.Title,
                        c.Description,
                        c.BadgeLabel,
                        c.DiscountPercent,
                        c.MaxDiscountAmount,
                        c.MinRentalDays,
                        c.ExpiryDate
                    })
                    .ToListAsync();
                return Results.Ok(coupons);
            });

            api.MapGet("/bookings", async (MiotoDbContext db) =>
            {
                var list = await db.Bookings
                    .Include(b => b.Vehicle)
                    .Include(b => b.Renter)
                    .OrderByDescending(b => b.CreatedAt)
                    .Take(20)
                    .Select(b => new
                    {
                        b.Id,
                        b.BookingCode,
                        VehicleName = b.Vehicle != null ? b.Vehicle.Brand + " " + b.Vehicle.Model : "Xe máy điện",
                        RenterName = b.Renter != null ? b.Renter.FullName : "Khách thuê",
                        PickupDate = b.StartTime,
                        ReturnDate = b.EndTime,
                        b.TotalDays,
                        b.RentalFee,
                        b.InsuranceFee,
                        b.DepositAmount,
                        b.TotalAmount,
                        Status = b.Status.ToString()
                    })
                    .ToListAsync();
                return Results.Ok(list);
            });

            api.MapPost("/bookings/calculate", async (MiotoDbContext db, int vehicleId, int days, string? couponCode) =>
            {
                var vehicle = await db.Vehicles.FindAsync(vehicleId);
                if (vehicle == null) return Results.NotFound(new { message = "Không tìm thấy xe" });

                int validDays = Math.Max(1, days);
                decimal rentalFee = vehicle.PricePerDay * validDays;
                decimal insuranceFee = 15000m * validDays;
                decimal discount = 0m;

                if (!string.IsNullOrWhiteSpace(couponCode))
                {
                    var code = couponCode.Trim().ToUpperInvariant();
                    var dbCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == code);
                    if (dbCoupon != null)
                    {
                        discount = dbCoupon.CalculateDiscount(rentalFee, validDays, out _);
                    }
                }

                decimal totalAmount = rentalFee + insuranceFee - discount;
                decimal deposit = Math.Round(totalAmount * 0.3m, 0);

                return Results.Ok(new
                {
                    VehicleId = vehicle.Id,
                    VehicleName = $"{vehicle.Brand} {vehicle.Model}",
                    PricePerDay = vehicle.PricePerDay,
                    Days = validDays,
                    RentalFee = rentalFee,
                    InsuranceFee = insuranceFee,
                    CouponCode = couponCode?.ToUpper(),
                    DiscountAmount = discount,
                    TotalAmount = totalAmount,
                    DepositRequired = deposit
                });
            }).DisableAntiforgery();

            api.MapGet("/stations", () =>
            {
                var stations = new[]
                {
                    new { Id = 1, Name = "Trạm Sạc Siêu Tốc V-GREEN Vinhomes Central Park", City = "TP. Hồ Chí Minh", District = "Bình Thạnh", Type = "FastCharge", Ports = 24, Status = "Hoạt động 24/7" },
                    new { Id = 2, Name = "Trạm Đổi Pin Tự Động Selex Nguyễn Huệ", City = "TP. Hồ Chí Minh", District = "Quận 1", Type = "BatterySwap", Ports = 16, Status = "Hoạt động 24/7" },
                    new { Id = 3, Name = "Dat Bike Supercharge Station Võ Văn Tần", City = "TP. Hồ Chí Minh", District = "Quận 3", Type = "SuperCharge", Ports = 12, Status = "Hoạt động 24/7" },
                    new { Id = 4, Name = "Trạm Sạc V-GREEN Royal City Nguyễn Trãi", City = "Hà Nội", District = "Thanh Xuân", Type = "FastCharge", Ports = 30, Status = "Hoạt động 24/7" },
                    new { Id = 5, Name = "Trạm Đổi Pin & Sạc Nhanh Cầu Rồng", City = "Đà Nẵng", District = "Hải Châu", Type = "BatterySwap", Ports = 18, Status = "Hoạt động 24/7" }
                };
                return Results.Ok(stations);
            });

            api.MapPost("/chat/ask", async (HttpContext http, IEcoBotService ecoBot, [FromBody] EcoBotQuestionDto? req) =>
            {
                int? userId = int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;
                var reply = await ecoBot.AskAsync(req?.Message ?? string.Empty, userId);
                return Results.Ok(reply);
            }).DisableAntiforgery();

            // Endpoint hội thoại trực tiếp cho khung Chatbot nổi EcoBot trên giao diện Web (hỗ trợ cả Khách vãng lai & Cookie đăng nhập)
            app.MapPost("/EcoBot/Ask", async (HttpContext http, IEcoBotService ecoBot, [FromBody] EcoBotQuestionDto? req) =>
            {
                int? userId = int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;
                var reply = await ecoBot.AskAsync(req?.Message ?? string.Empty, userId);
                return Results.Ok(reply);
            }).AllowAnonymous().DisableAntiforgery();

            // =========================================================================
            // 2. ACCOUNT & AUTHENTICATION ENDPOINTS
            // =========================================================================
            app.MapPost("/Account/Login", async (HttpContext http, MiotoDbContext db, IPasswordService passwordService) =>
            {
                var form = await http.Request.ReadFormAsync();
                string? email = form["email"].FirstOrDefault() ?? form["Email"].FirstOrDefault();
                string? password = form["password"].FirstOrDefault() ?? form["Password"].FirstOrDefault();
                string? returnUrl = form["returnUrl"].FirstOrDefault() ?? form["ReturnUrl"].FirstOrDefault();

                // Xử lý an toàn checkbox rememberMe (tránh lỗi binding "true,false" từ form HTML/Razor)
                string rememberMeRaw = form["rememberMe"].ToString();
                if (string.IsNullOrWhiteSpace(rememberMeRaw))
                {
                    rememberMeRaw = form["RememberMe"].ToString();
                }
                bool rememberMe = rememberMeRaw.Contains("true", StringComparison.OrdinalIgnoreCase) || 
                                  rememberMeRaw.Equals("on", StringComparison.OrdinalIgnoreCase);

                if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                {
                    SetTempMessage(http, "ErrorMessage", "Vui lòng nhập đầy đủ Email và Mật khẩu!");
                    return Results.Redirect($"/Account/Login?returnUrl={returnUrl}");
                }

                var user = await db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower().Trim());
                bool isValid = false;

                if (user != null)
                {
                    var verify = passwordService.VerifyAndUpgrade(user, password.Trim());
                    if (verify != Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
                    {
                        isValid = true;
                        if (verify == Microsoft.AspNetCore.Identity.PasswordVerificationResult.SuccessRehashNeeded)
                        {
                            await db.SaveChangesAsync();
                        }
                    }
                }

                if (!isValid || user == null)
                {
                    SetTempMessage(http, "ErrorMessage", "Email hoặc mật khẩu không chính xác!");
                    return Results.Redirect($"/Account/Login?returnUrl={returnUrl}");
                }

                await SignInUserAsync(http, user, rememberMe);
                SetTempMessage(http, "SuccessMessage", $"Đăng nhập thành công! Chào mừng {user.FullName}.");

                if (!string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith("/"))
                {
                    return Results.Redirect(returnUrl);
                }

                if (user.Role == UserRole.Admin) return Results.Redirect("/Admin");
                if (user.Role == UserRole.Host) return Results.Redirect("/Host");
                return Results.Redirect("/");
            }).DisableAntiforgery();

            app.MapPost("/Account/QuickLogin", (HttpContext http) =>
            {
                SetTempMessage(http, "ErrorMessage", "Tính năng đăng nhập nhanh đã bị vô hiệu hóa. Vui lòng nhập Email và Mật khẩu để xác thực tài khoản!");
                return Results.Redirect("/Account/Login");
            }).DisableAntiforgery();

            app.MapPost("/Account/Logout", async (HttpContext http) =>
            {
                await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                SetTempMessage(http, "SuccessMessage", "Bạn đã đăng xuất khỏi hệ thống an toàn.");
                return Results.Redirect("/");
            }).DisableAntiforgery();

            app.MapPost("/Account/UpdateLicense", [Authorize] async (HttpContext http, MiotoDbContext db, IWebHostEnvironment env) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(userIdStr, out int userId))
                {
                    var user = await db.Users.FindAsync(userId);
                    if (user != null)
                    {
                        var form = await http.Request.ReadFormAsync();
                        var licenseNo = form["licenseNo"].ToString().Trim();
                        var licenseImageUrl = form["licenseImageUrl"].ToString().Trim();
                        var licenseFile = form.Files.GetFile("licenseFile");

                        if (string.IsNullOrWhiteSpace(licenseNo))
                        {
                            SetTempMessage(http, "ErrorMessage", "Vui lòng nhập Số Giấy phép lái xe.");
                            return Results.Redirect("/Account/Profile");
                        }

                        if (licenseFile != null && licenseFile.Length > 0)
                        {
                            var uploadRes = await FileUploadHelper.SaveImageAsync(licenseFile, "licenses", env.WebRootPath);
                            if (!uploadRes.Success)
                            {
                                SetTempMessage(http, "ErrorMessage", uploadRes.ErrorMessage ?? "Không thể tải ảnh GPLX lên hệ thống.");
                                return Results.Redirect("/Account/Profile");
                            }
                            user.DriverLicenseImage = uploadRes.RelativeUrl;
                        }
                        else if (!string.IsNullOrWhiteSpace(licenseImageUrl))
                        {
                            user.DriverLicenseImage = licenseImageUrl;
                        }
                        else if (string.IsNullOrWhiteSpace(user.DriverLicenseImage))
                        {
                            user.DriverLicenseImage = "/images/sample-gplx-a1.svg";
                        }

                        user.DriverLicenseNo = licenseNo;
                        user.DriverLicenseStatus = DriverLicenseStatus.Pending;
                        user.RejectionReason = null;
                        await db.SaveChangesAsync();
                        await SignInUserAsync(http, user, true);
                        SetTempMessage(http, "SuccessMessage", "Đã gửi hồ sơ Giấy phép lái xe thành công! Hồ sơ đang ở trạng thái Chờ Ban Quản trị phê duyệt.");
                    }
                }
                return Results.Redirect("/Account/Profile");
            }).DisableAntiforgery();

            app.MapPost("/Account/UpdateProfile", [Authorize] async (HttpContext http, MiotoDbContext db, IWebHostEnvironment env) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int userId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(userId);
                if (user == null) return Results.Redirect("/Account/Login");

                var form = await http.Request.ReadFormAsync();
                var fullName = form["fullName"].ToString().Trim();
                var phone = form["phone"].ToString().Trim();
                var avatarUrl = form["avatarUrl"].ToString().Trim();
                var avatarFile = form.Files.GetFile("avatarFile");

                if (string.IsNullOrWhiteSpace(fullName))
                {
                    SetTempMessage(http, "ErrorMessage", "Tên tài khoản không được để trống.");
                    return Results.Redirect("/Account/Profile");
                }

                if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^0\d{9}$"))
                {
                    SetTempMessage(http, "ErrorMessage", "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng số 0.");
                    return Results.Redirect("/Account/Profile");
                }

                if (await db.Users.AnyAsync(u => u.Id != userId && u.Phone == phone))
                {
                    SetTempMessage(http, "ErrorMessage", "Số điện thoại này đã được sử dụng bởi một tài khoản khác.");
                    return Results.Redirect("/Account/Profile");
                }

                if (avatarFile != null && avatarFile.Length > 0)
                {
                    var uploadRes = await FileUploadHelper.SaveImageAsync(avatarFile, "avatars", env.WebRootPath);
                    if (!uploadRes.Success)
                    {
                        SetTempMessage(http, "ErrorMessage", uploadRes.ErrorMessage ?? "Không thể tải ảnh đại diện.");
                        return Results.Redirect("/Account/Profile");
                    }
                    user.AvatarUrl = uploadRes.RelativeUrl;
                }
                else if (!string.IsNullOrWhiteSpace(avatarUrl))
                {
                    user.AvatarUrl = avatarUrl;
                }

                user.FullName = fullName;
                user.Phone = phone;
                await db.SaveChangesAsync();
                await SignInUserAsync(http, user, true);

                SetTempMessage(http, "SuccessMessage", "Đã cập nhật thông tin hồ sơ cá nhân thành công!");
                return Results.Redirect("/Account/Profile");
            }).DisableAntiforgery();

            app.MapPost("/Account/RedeemEcoPoints", [Authorize] async (HttpContext http, MiotoDbContext db, [FromForm] int tier) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int userId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(userId);
                if (user == null) return Results.Redirect("/Account/Login");

                var completed = await db.Bookings
                    .Where(b => b.RenterId == userId && b.Status == BookingStatus.Completed)
                    .ToListAsync();

                int totalGreenKm = completed.Sum(b =>
                    (b.CheckoutOdo.HasValue && b.CheckinOdo.HasValue && b.CheckoutOdo.Value > b.CheckinOdo.Value)
                        ? (b.CheckoutOdo.Value - b.CheckinOdo.Value)
                        : Math.Max(40, b.TotalDays * 45));

                int earned = 50 + totalGreenKm + (completed.Count * 25);
                int available = Math.Max(0, earned - user.RedeemedEcoPoints);

                (int cost, int percent, decimal maxAmt, int minDays) reward = tier switch
                {
                    2 => (200, 15, 100000m, 1),
                    3 => (350, 25, 180000m, 2),
                    _ => (100, 10, 50000m, 1)
                };

                if (available < reward.cost)
                {
                    SetTempMessage(http, "ErrorMessage", $"Bạn cần ít nhất {reward.cost} EcoPoints để đổi gói ưu đãi này (Hiện có {available} điểm).");
                    return Results.Redirect("/Account/Profile#green-passport");
                }

                string code = $"ECO{userId}U{Random.Shared.Next(1000, 9999)}";
                while (await db.DiscountCoupons.AnyAsync(c => c.Code == code))
                {
                    code = $"ECO{userId}U{Random.Shared.Next(1000, 9999)}";
                }

                var newCoupon = new DiscountCoupon
                {
                    Code = code,
                    Title = $"Thưởng Hộ Chiếu Xanh (-{reward.percent}%)",
                    Description = $"Voucher đổi từ {reward.cost} EcoPoints cho hành trình từ {reward.minDays} ngày",
                    BadgeLabel = "HỘ CHIẾU XANH",
                    DiscountPercent = reward.percent,
                    MaxDiscountAmount = reward.maxAmt,
                    MinRentalDays = reward.minDays,
                    UsageLimit = 1,
                    UsedCount = 0,
                    ExpiryDate = DateTime.Today.AddMonths(2),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                user.RedeemedEcoPoints += reward.cost;
                db.DiscountCoupons.Add(newCoupon);
                await db.SaveChangesAsync();

                SetTempMessage(http, "SuccessMessage", $"Đổi điểm thành công! Mã ưu đãi cá nhân [{code}] (-{reward.percent}%) đã sẵn sàng sử dụng.");
                return Results.Redirect("/Account/Profile#green-passport");
            }).DisableAntiforgery();

            app.MapPost("/Account/ChangePassword", [Authorize] async (HttpContext http, MiotoDbContext db, IPasswordService passwordService) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int userId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(userId);
                if (user == null) return Results.Redirect("/Account/Login");

                var form = await http.Request.ReadFormAsync();
                var currentPassword = form["currentPassword"].ToString();
                var newPassword = form["newPassword"].ToString();
                var confirmPassword = form["confirmPassword"].ToString();

                if (string.IsNullOrWhiteSpace(currentPassword) || string.IsNullOrWhiteSpace(newPassword))
                {
                    SetTempMessage(http, "ErrorMessage", "Vui lòng nhập đầy đủ mật khẩu hiện tại và mật khẩu mới.");
                    return Results.Redirect("/Account/Profile");
                }

                if (newPassword.Length < 6)
                {
                    SetTempMessage(http, "ErrorMessage", "Mật khẩu mới phải có ít nhất 6 ký tự.");
                    return Results.Redirect("/Account/Profile");
                }

                if (newPassword != confirmPassword)
                {
                    SetTempMessage(http, "ErrorMessage", "Mật khẩu xác nhận không trùng khớp.");
                    return Results.Redirect("/Account/Profile");
                }

                var verify = passwordService.VerifyAndUpgrade(user, currentPassword);
                if (verify == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
                {
                    SetTempMessage(http, "ErrorMessage", "Mật khẩu hiện tại không chính xác!");
                    return Results.Redirect("/Account/Profile");
                }

                user.PasswordHash = passwordService.HashPassword(user, newPassword);
                await db.SaveChangesAsync();

                SetTempMessage(http, "SuccessMessage", "Đổi mật khẩu thành công! Tài khoản của bạn đã được bảo mật với mật khẩu mới.");
                return Results.Redirect("/Account/Profile");
            }).DisableAntiforgery();

            app.MapPost("/Account/UpgradeToHost", [Authorize] async (HttpContext http, MiotoDbContext db) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int userId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(userId);
                if (user == null) return Results.NotFound();

                if (user.Role == UserRole.Renter)
                {
                    user.Role = UserRole.Host;
                    await db.SaveChangesAsync();
                    await SignInUserAsync(http, user, true);
                    SetTempMessage(http, "SuccessMessage", "Chúc mừng bạn đã nâng cấp thành công thành Đối Tác Chủ Xe (Host)!");
                }
                return Results.Redirect("/Host");
            }).DisableAntiforgery();

            // =========================================================================
            // 3. BOOKING WORKFLOW ENDPOINTS
            // =========================================================================
            app.MapPost("/Bookings/Create", async (HttpContext http, MiotoDbContext db, IBookingService bookingService, [FromForm] CreateBookingViewModel model) =>
            {
                if (http.User.Identity?.IsAuthenticated != true)
                {
                    SetTempMessage(http, "ErrorMessage", "Vui lòng đăng nhập trước khi tiến hành đặt xe.");
                    return Results.Redirect($"/Account/Login?returnUrl=/Vehicles/Details/{model.VehicleId}");
                }

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int renterId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(renterId);
                var vehicle = await db.Vehicles.FindAsync(model.VehicleId);
                if (vehicle == null || vehicle.Status != VehicleStatus.Active)
                {
                    SetTempMessage(http, "ErrorMessage", "Xe máy điện không tồn tại hoặc tạm ngưng cho thuê.");
                    return Results.Redirect($"/Vehicles/Details/{model.VehicleId}");
                }

                if (vehicle.HostId == renterId)
                {
                    SetTempMessage(http, "ErrorMessage", "Bạn là chủ sở hữu chiếc xe này, không thể tự thuê xe của chính mình.");
                    return Results.Redirect($"/Vehicles/Details/{model.VehicleId}");
                }

                // Chỉ bắt buộc bằng lái A1 khi xe đó thực sự yêu cầu (các xe miễn A1 như Evo200 Lite, Yadea học sinh được thuê tự do)
                if (vehicle.RequiresLicenseA1 && (user == null || user.DriverLicenseStatus != DriverLicenseStatus.Approved))
                {
                    SetTempMessage(http, "ErrorMessage", "Dòng xe này yêu cầu Giấy phép lái xe A1. Vui lòng cập nhật hồ sơ để được phê duyệt trước khi thuê.");
                    return Results.Redirect("/Account/Profile");
                }

                var result = await bookingService.CreateBookingAsync(renterId, model);
                if (!result.Success || result.Booking == null)
                {
                    SetTempMessage(http, "ErrorMessage", result.Message);
                    return Results.Redirect($"/Vehicles/Details/{model.VehicleId}");
                }

                var promoCode = (http.Request.HasFormContentType && http.Request.Form.ContainsKey("PromoCode")) 
                    ? http.Request.Form["PromoCode"].ToString().Trim().ToUpperInvariant() 
                    : "";

                if (!string.IsNullOrEmpty(promoCode))
                {
                    var dbCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == promoCode);
                    var dbBooking = await db.Bookings.FindAsync(result.Booking.Id);
                    if (dbCoupon != null && dbBooking != null && (http.User.IsInRole("Admin") || dbCoupon.IsOwnedByUser(renterId)))
                    {
                        decimal discountAmount = dbCoupon.CalculateDiscount(dbBooking.RentalFee, dbBooking.TotalDays, out var couponErr);
                        if (discountAmount > 0 && couponErr == null)
                        {
                            dbBooking.RentalFee = Math.Max(0, dbBooking.RentalFee - discountAmount);
                            dbBooking.TotalAmount = dbBooking.RentalFee + dbBooking.InsuranceFee + dbBooking.DeliveryFee;
                            dbBooking.DepositAmount = Math.Round(dbBooking.TotalAmount * 0.3m, 0);
                            dbBooking.AppliedCouponCode = dbCoupon.Code;
                            dbCoupon.UsedCount += 1;
                            await db.SaveChangesAsync();

                            SetTempMessage(http, "SuccessMessage", $"Tạo đơn thành công và áp dụng mã ưu đãi {promoCode} (-{discountAmount:N0}đ)! Vui lòng thanh toán cọc giữ chỗ.");
                            return Results.Redirect($"/Bookings/Details/{result.Booking.Id}?voucher={promoCode}");
                        }
                    }
                }

                SetTempMessage(http, "SuccessMessage", "Tạo đơn đặt xe thành công! Vui lòng thanh toán cọc giữ chỗ.");
                return Results.Redirect($"/Bookings/Details/{result.Booking.Id}");
            }).DisableAntiforgery();

            // API Áp dụng mã Voucher khuyến mãi động từ CSDL cho đơn đặt xe
            app.MapPost("/Bookings/ApplyVoucher", [Authorize] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] string? voucherCode) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int currentUserId)) return Results.Redirect("/Account/Login");

                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
                if (booking == null) return Results.NotFound();

                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;
                if (!isAdmin && !isRenter) return Results.Redirect("/Account/AccessDenied");

                if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.AwaitingPayment)
                {
                    SetTempMessage(http, "ErrorMessage", "Đơn hàng đã thanh toán hoặc đã hoàn tất, không thể thay đổi mã ưu đãi.");
                    return Results.Redirect($"/Bookings/Details/{bookingId}");
                }

                var code = (voucherCode ?? "").Trim().ToUpperInvariant();
                var dbCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == code);
                if (dbCoupon == null)
                {
                    SetTempMessage(http, "ErrorMessage", $"Mã ưu đãi '{voucherCode}' không tồn tại trên hệ thống.");
                    return Results.Redirect($"/Bookings/Details/{bookingId}");
                }

                if (!isAdmin && !dbCoupon.IsOwnedByUser(currentUserId))
                {
                    SetTempMessage(http, "ErrorMessage", $"Mã ưu đãi '{code}' là mã cá nhân thuộc Hộ Chiếu Xanh của tài khoản khác.");
                    return Results.Redirect($"/Bookings/Details/{bookingId}");
                }

                decimal originalRentalFee = booking.Vehicle != null ? booking.Vehicle.PricePerDay * booking.TotalDays : booking.RentalFee;
                decimal discountAmount = dbCoupon.CalculateDiscount(originalRentalFee, booking.TotalDays, out var couponError);
                if (couponError != null || discountAmount <= 0)
                {
                    SetTempMessage(http, "ErrorMessage", couponError ?? $"Mã ưu đãi '{code}' không áp dụng được cho đơn hàng này.");
                    return Results.Redirect($"/Bookings/Details/{bookingId}");
                }

                decimal newRentalFee = Math.Max(0, originalRentalFee - discountAmount);
                decimal newTotalAmount = newRentalFee + booking.InsuranceFee + booking.DeliveryFee;
                decimal newDepositAmount = Math.Round(newTotalAmount * 0.3m, 0);

                // Hoàn lại lượt dùng của mã cũ nếu đơn hàng đổi sang mã mới, tránh làm mất lượt voucher 1 lần
                var prevCode = booking.AppliedCouponCode?.Trim().ToUpperInvariant();
                if (!string.Equals(prevCode, code, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(prevCode))
                    {
                        var prevCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == prevCode);
                        if (prevCoupon != null && prevCoupon.UsedCount > 0)
                        {
                            prevCoupon.UsedCount -= 1;
                        }
                    }
                    dbCoupon.UsedCount += 1;
                }

                booking.AppliedCouponCode = dbCoupon.Code;
                booking.RentalFee = newRentalFee;
                booking.TotalAmount = newTotalAmount;
                booking.DepositAmount = newDepositAmount;
                await db.SaveChangesAsync();

                SetTempMessage(http, "SuccessMessage", $"Áp dụng thành công mã {code} ({dbCoupon.Title})! Đã giảm {discountAmount:N0} đ, tiền cọc giữ chỗ còn {newDepositAmount:N0} đ.");
                return Results.Redirect($"/Bookings/Details/{bookingId}?voucher={code}");
            }).DisableAntiforgery();

            app.MapPost("/Bookings/RemoveVoucher", [Authorize] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] string? voucherCode) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int currentUserId)) return Results.Redirect("/Account/Login");

                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
                if (booking == null) return Results.NotFound();

                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;
                if (!isAdmin && !isRenter) return Results.Redirect("/Account/AccessDenied");

                if (booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.AwaitingPayment)
                {
                    var codeToRefund = (!string.IsNullOrWhiteSpace(booking.AppliedCouponCode) ? booking.AppliedCouponCode : voucherCode)?.Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(codeToRefund))
                    {
                        var oldCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == codeToRefund);
                        if (oldCoupon != null && oldCoupon.UsedCount > 0)
                        {
                            oldCoupon.UsedCount -= 1;
                        }
                    }

                    decimal originalRentalFee = booking.Vehicle != null ? booking.Vehicle.PricePerDay * booking.TotalDays : booking.RentalFee;
                    booking.AppliedCouponCode = null;
                    booking.RentalFee = originalRentalFee;
                    booking.TotalAmount = originalRentalFee + booking.InsuranceFee + booking.DeliveryFee;
                    booking.DepositAmount = Math.Round(booking.TotalAmount * 0.3m, 0);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", "Đã gỡ mã ưu đãi, hoàn lại lượt sử dụng voucher và khôi phục đơn giá gốc.");
                }
                return Results.Redirect($"/Bookings/Details/{bookingId}");
            }).DisableAntiforgery();

            app.MapPost("/Bookings/ConfirmPayment", [Authorize] async (HttpContext http, MiotoDbContext db, IBookingService bookingService, [FromForm] int id) =>
            {
                var booking = await db.Bookings.FindAsync(id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;

                if (!isAdmin && !isRenter) return Results.Redirect("/Account/AccessDenied");

                var success = await bookingService.ConfirmDepositAsync(id, $"PAY-{Guid.NewGuid().ToString()[..8].ToUpper()}");
                if (success)
                {
                    SetTempMessage(http, "SuccessMessage", "Thanh toán cọc 30% thành công! Chuyến xe của bạn đã được xác nhận.");
                }
                return Results.Redirect($"/Bookings/Details/{id}");
            }).DisableAntiforgery();

            // API khởi tạo thanh toán qua Cổng VNPay Sandbox
            app.MapPost("/Payment/CreateVnPayUrl", [Authorize] async (HttpContext http, MiotoDbContext db, IVnPayService vnPayService, [FromForm] int id) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;

                if (!isAdmin && !isRenter) return Results.Redirect("/Account/AccessDenied");

                if (booking.Status == BookingStatus.Pending)
                {
                    booking.Status = BookingStatus.AwaitingPayment;
                    await db.SaveChangesAsync();
                }

                if (booking.Status != BookingStatus.AwaitingPayment)
                {
                    SetTempMessage(http, "ErrorMessage", "Đơn hàng này không ở trạng thái chờ thanh toán cọc.");
                    return Results.Redirect($"/Bookings/Details/{id}");
                }

                var paymentUrl = vnPayService.CreatePaymentUrl(booking, http);
                return Results.Redirect(paymentUrl);
            }).DisableAntiforgery();

            // API tiếp nhận kết quả thanh toán từ Cổng VNPay (Return URL)
            app.MapGet("/Payment/VnPayCallback", async (HttpContext http, MiotoDbContext db, IBookingService bookingService, IVnPayService vnPayService) =>
            {
                var result = vnPayService.ProcessCallback(http.Request.Query);

                if (result.BookingId <= 0 && !string.IsNullOrEmpty(result.BookingCode))
                {
                    var found = await db.Bookings.FirstOrDefaultAsync(b => b.BookingCode == result.BookingCode);
                    if (found != null) result.BookingId = found.Id;
                }

                if (result.BookingId <= 0)
                {
                    SetTempMessage(http, "ErrorMessage", "Không tìm thấy thông tin đơn đặt xe liên quan đến giao dịch VNPay.");
                    return Results.Redirect("/Vehicles");
                }

                if (result.IsSuccess)
                {
                    var transId = !string.IsNullOrEmpty(result.TransactionNo) ? result.TransactionNo : $"VNP-{result.BookingCode}";
                    await bookingService.ConfirmDepositAsync(result.BookingId, transId, "VNPAY", result.BankCode);
                    SetTempMessage(http, "SuccessMessage", $"Thanh toán cọc 30% qua Cổng VNPay thành công! Mã giao dịch: {result.TransactionNo} ({result.BankCode}). Đơn hàng đã được xác nhận giữ xe.");
                }
                else
                {
                    SetTempMessage(http, "ErrorMessage", $"Thanh toán cọc qua Cổng VNPay không thành công: {result.Message}");
                }

                return Results.Redirect($"/Bookings/Details/{result.BookingId}");
            });

            // API Webhook đối soát ngầm Server-to-Server từ VNPay (IPN)
            app.MapGet("/Payment/VnPayIPN", async (HttpContext http, MiotoDbContext db, IBookingService bookingService, IVnPayService vnPayService) =>
            {
                var result = vnPayService.ProcessCallback(http.Request.Query);

                if (!result.IsValidSignature)
                {
                    return Results.Json(new { RspCode = "97", Message = "Invalid Signature" });
                }

                var booking = await db.Bookings.FindAsync(result.BookingId);
                if (booking == null && !string.IsNullOrEmpty(result.BookingCode))
                {
                    booking = await db.Bookings.FirstOrDefaultAsync(b => b.BookingCode == result.BookingCode);
                }

                if (booking == null)
                {
                    return Results.Json(new { RspCode = "01", Message = "Order not found" });
                }

                if (booking.Status == BookingStatus.Confirmed)
                {
                    return Results.Json(new { RspCode = "02", Message = "Order already confirmed" });
                }

                if (result.IsSuccess)
                {
                    var transId = !string.IsNullOrEmpty(result.TransactionNo) ? result.TransactionNo : $"VNP-{result.BookingCode}";
                    await bookingService.ConfirmDepositAsync(booking.Id, transId, "VNPAY", result.BankCode);
                }

                return Results.Json(new { RspCode = "00", Message = "Confirm Success" });
            });

            // API kiểm tra trạng thái thanh toán đơn hàng thời gian thực (Chấp nhận Cookie từ trang thanh toán hoặc Bearer Token)
            app.MapGet("/api/bookings/{id:int}/status", [Authorize(AuthenticationSchemes = $"{CookieAuthenticationDefaults.AuthenticationScheme},{ApiBearerDefaults.AuthenticationScheme}")] async (int id, MiotoDbContext db) =>
            {
                var booking = await db.Bookings.FindAsync(id);
                if (booking == null) return Results.NotFound();

                bool isPaid = booking.Status == BookingStatus.Confirmed || 
                              booking.Status == BookingStatus.InProgress || 
                              booking.Status == BookingStatus.Completed;

                return Results.Ok(new
                {
                    id = booking.Id,
                    bookingCode = booking.BookingCode,
                    status = booking.Status.ToString(),
                    isPaid = isPaid,
                    paymentMethod = booking.PaymentMethod,
                    transactionId = booking.PaymentTransactionId,
                    bankCode = booking.PaymentBankCode,
                    depositPaidAt = booking.DepositPaidAt?.ToString("yyyy-MM-ddTHH:mm:ss")
                });
            });

            // API Webhook tiếp nhận biến động số dư ngân hàng thực tế từ SePay / Casso (MBBank - Xác thực bằng SePay Apikey)
            app.MapPost("/api/sepay/webhook", async (HttpContext http, MiotoDbContext db, IBookingService bookingService, ISepayService sepayService, [FromBody] SepayWebhookPayload payload) =>
            {
                string? authHeader = http.Request.Headers["Authorization"].FirstOrDefault();

                var pendingBookings = await db.Bookings
                    .Where(b => b.Status == BookingStatus.AwaitingPayment || b.Status == BookingStatus.Pending)
                    .ToListAsync();

                var result = sepayService.ProcessWebhook(payload, authHeader, pendingBookings);

                if (!result.IsValidApiKey)
                {
                    return Results.Json(new { success = false, message = "Invalid API Key" }, statusCode: 401);
                }

                if (result.IsSuccess)
                {
                    await bookingService.ConfirmDepositAsync(result.BookingId, result.ReferenceCode, $"SEPAY_{result.Gateway.ToUpper()}", result.Gateway);
                    return Results.Ok(new { success = true, message = "Xác nhận cọc thành công", bookingId = result.BookingId, gateway = result.Gateway });
                }

                return Results.Ok(new { success = false, message = result.Message });
            }).AllowAnonymous();

            // API kiểm thử kích hoạt mô phỏng Webhook SePay (Bắt buộc xác thực Bearer Token trên Swagger)
            app.MapPost("/api/sepay/test-webhook/{bookingId:int}", [Authorize(AuthenticationSchemes = ApiBearerDefaults.AuthenticationScheme)] async (int bookingId, HttpContext http, MiotoDbContext db, IBookingService bookingService) =>
            {
                var booking = await db.Bookings.FindAsync(bookingId);
                if (booking == null) return Results.NotFound();

                if (booking.Status == BookingStatus.Pending)
                {
                    booking.Status = BookingStatus.AwaitingPayment;
                    await db.SaveChangesAsync();
                }

                string gateway = http.Request.Query["gateway"].ToString();
                if (string.IsNullOrEmpty(gateway)) gateway = "MBBank";

                var refCode = $"{gateway.ToUpper()}-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100000, 999999)}";
                await bookingService.ConfirmDepositAsync(booking.Id, refCode, $"SEPAY_{gateway.ToUpper()}", gateway);
                return Results.Ok(new { success = true, message = $"Đã nhận diện thanh toán từ {gateway} thành công!", referenceCode = refCode, gateway = gateway });
            });

            // API mô phỏng Webhook thanh toán (dành cho Demo Local / Chấm đồ án)
            app.MapPost("/Bookings/SimulatePayment", [Authorize] async (HttpContext http, MiotoDbContext db, IBookingService bookingService, [FromForm] int id) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;
                if (!isAdmin && !isRenter && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                if (booking.Status == BookingStatus.Pending)
                {
                    booking.Status = BookingStatus.AwaitingPayment;
                    await db.SaveChangesAsync();
                }

                await bookingService.ConfirmDepositAsync(id, $"DEMO-QR-{Guid.NewGuid().ToString()[..8].ToUpper()}", "SEPAY_VPBANK", "VPBank");

                SetTempMessage(http, "SuccessMessage", "Mô phỏng thanh toán cọc 30% thành công! Đơn hàng đã chuyển sang trạng thái Đã giữ chỗ (Confirmed).");
                return Results.Redirect($"/Bookings/Details/{id}");
            }).DisableAntiforgery();

            // API lưu chữ ký điện tử Hợp đồng thuê xe vào cơ sở dữ liệu
            app.MapPost("/Bookings/SignContract", [Authorize] async (HttpContext http, MiotoDbContext db) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int currentUserId))
                {
                    return Results.Unauthorized();
                }

                var form = await http.Request.ReadFormAsync();
                int.TryParse(form["bookingId"], out int bookingId);
                var signatureData = form["signatureData"].ToString();

                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
                if (booking == null) return Results.NotFound(new { success = false, message = "Không tìm thấy hợp đồng." });

                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;
                if (!isAdmin && !isRenter && !isHost)
                {
                    return Results.Forbid();
                }

                if (string.IsNullOrWhiteSpace(signatureData) || !signatureData.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.BadRequest(new { success = false, message = "Dữ liệu chữ ký không hợp lệ." });
                }

                booking.RenterSignatureData = signatureData;
                booking.ContractSignedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();

                using var sha = System.Security.Cryptography.SHA256.Create();
                var hashBytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes($"{booking.BookingCode}:{booking.ContractSignedAt:O}"));
                var hashHex = Convert.ToHexString(hashBytes)[..16].ToLowerInvariant();

                return Results.Ok(new
                {
                    success = true,
                    signedAt = booking.ContractSignedAt.Value.ToLocalTime().ToString("HH:mm - dd/MM/yyyy"),
                    sha256 = $"SHA256: {hashHex}...verified"
                });
            }).DisableAntiforgery();

            app.MapPost("/Bookings/Checkin", [Authorize] async (HttpContext http, MiotoDbContext db, IBookingService bookingService, [FromForm] int id, [FromForm] int odo, [FromForm] int fuelLevel) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;

                if (!isAdmin && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                var form = await http.Request.ReadFormAsync();
                var enteredPin = form["handoverPin"].ToString().Trim();
                var expectedPin = booking.GetHandoverPin();
                if (!string.IsNullOrEmpty(enteredPin) && enteredPin != expectedPin)
                {
                    SetTempMessage(http, "ErrorMessage", $"Mã PIN nhận xe [{enteredPin}] không chính xác! Vui lòng đối chiếu đúng mã 6 chữ số trên Thẻ QR Nhận Xe của khách thuê.");
                    return Results.Redirect($"/Bookings/Details/{id}");
                }

                var checklistItems = form["checklist"].ToArray();
                var checklistSummary = checklistItems.Length > 0
                    ? "Đã đồng kiểm đạt chuẩn: " + string.Join(" • ", checklistItems)
                    : "Đã đồng kiểm: Phanh an toàn • Đèn & Còi • 02 Nón BH • Bộ sạc tiêu chuẩn";

                var ok = await bookingService.CheckinVehicleAsync(id, odo, fuelLevel);
                if (ok)
                {
                    booking.CheckinPhotos = checklistSummary;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Xác thực Vé QR Pass thành công! Đã bàn giao xe ở ODO {odo:N0} km ({fuelLevel}% pin).");
                }
                else
                {
                    SetTempMessage(http, "ErrorMessage", "Không thể bàn giao xe. Vui lòng kiểm tra chỉ số ODO và % pin hợp lệ.");
                }
                return Results.Redirect($"/Bookings/Details/{id}");
            }).DisableAntiforgery();

            app.MapPost("/Bookings/Checkout", [Authorize] async (HttpContext http, MiotoDbContext db, IBookingService bookingService, [FromForm] int id, [FromForm] int odo, [FromForm] int fuelLevel) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;

                if (!isAdmin && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                var ok = await bookingService.CheckoutVehicleAsync(id, odo, fuelLevel);
                if (!ok)
                {
                    SetTempMessage(http, "ErrorMessage", "Chỉ số ODO trả xe không được nhỏ hơn ODO lúc nhận xe hoặc % pin không hợp lệ!");
                    return Results.Redirect($"/Bookings/Details/{id}");
                }

                await db.Entry(booking).ReloadAsync();
                int drivenKm = Math.Max(0, (booking.CheckoutOdo ?? odo) - (booking.CheckinOdo ?? odo));
                SetTempMessage(http, "SuccessMessage", $"Nghiệm thu trả xe hoàn tất ({drivenKm} km xanh)! Đã quyết toán hóa đơn và cộng điểm thưởng EcoPoints cho khách thuê.");
                return Results.Redirect($"/Bookings/Details/{id}");
            }).DisableAntiforgery();

            app.MapPost("/Bookings/Cancel", [Authorize] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] string? reason) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int currentUserId)) return Results.Redirect("/Account/Login");

                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
                if (booking == null) return Results.NotFound();

                bool isAdmin = http.User.IsInRole("Admin");
                bool isRenter = booking.RenterId == currentUserId;
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;

                if (!isAdmin && !isRenter && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.AwaitingPayment)
                {
                    SetTempMessage(http, "ErrorMessage", "Chỉ có thể hủy đơn khi chưa đặt cọc hoặc chưa bắt đầu hành trình.");
                    return Results.Redirect($"/Bookings/Details/{bookingId}");
                }

                if (!string.IsNullOrWhiteSpace(booking.AppliedCouponCode))
                {
                    var refundCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == booking.AppliedCouponCode);
                    if (refundCoupon != null && refundCoupon.UsedCount > 0)
                    {
                        refundCoupon.UsedCount -= 1;
                    }
                    booking.AppliedCouponCode = null;
                }

                booking.Status = BookingStatus.Cancelled;
                booking.CancellationReason = string.IsNullOrWhiteSpace(reason)
                    ? "Khách thuê chủ động hủy đơn trước khi thanh toán cọc."
                    : reason.Trim();

                var blockedDates = await db.CalendarBlockeds.Where(c => c.BookingId == bookingId).ToListAsync();
                if (blockedDates.Any())
                {
                    db.CalendarBlockeds.RemoveRange(blockedDates);
                }

                await db.SaveChangesAsync();
                SetTempMessage(http, "SuccessMessage", $"Đã hủy đơn đặt xe #{booking.BookingCode} và giải phóng lịch xe thành công.");
                return Results.Redirect($"/Bookings/Details/{bookingId}");
            }).DisableAntiforgery();

            app.MapPost("/Bookings/AddReview", [Authorize] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] int rating, [FromForm] string? comment) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int renterId)) return Results.Redirect("/Account/Login");

                var booking = await db.Bookings.Include(b => b.Reviews).FirstOrDefaultAsync(b => b.Id == bookingId && b.RenterId == renterId);
                if (booking != null && booking.Status == BookingStatus.Completed && !booking.Reviews.Any())
                {
                    db.Reviews.Add(new Review
                    {
                        BookingId = bookingId,
                        ReviewerId = renterId,
                        Rating = Math.Clamp(rating, 1, 5),
                        Comment = comment?.Trim(),
                        CreatedAt = DateTime.UtcNow
                    });
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", "Cảm ơn bạn đã gửi đánh giá và nhận xét!");
                }
                return Results.Redirect($"/Bookings/Details/{bookingId}");
            }).DisableAntiforgery();

            // =========================================================================
            // 4. HOST MANAGEMENT ENDPOINTS
            // =========================================================================
            app.MapPost("/Host/BecomeHostConfirmed", [Authorize] async (HttpContext http, MiotoDbContext db) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int userId)) return Results.Redirect("/Account/Login");

                var user = await db.Users.FindAsync(userId);
                if (user == null) return Results.Redirect("/Account/Login");

                if (user.Role == UserRole.Renter)
                {
                    user.Role = UserRole.Host;
                    await db.SaveChangesAsync();
                    await SignInUserAsync(http, user, true);
                    SetTempMessage(http, "SuccessMessage", "Chúc mừng bạn đã kích hoạt tài khoản Đối Tác Chủ Xe (Host) thành công!");
                }
                return Results.Redirect("/Host");
            }).DisableAntiforgery();

            app.MapPost("/Host/ToggleStatus", [Authorize(Roles = "Host,Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int id) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int hostId);
                var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id && (v.HostId == hostId || http.User.IsInRole("Admin")));
                if (vehicle != null)
                {
                    vehicle.Status = vehicle.Status == VehicleStatus.Active ? VehicleStatus.Inactive : VehicleStatus.Active;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã cập nhật trạng thái xe [{vehicle.Model}].");
                }
                return Results.Redirect("/Host");
            }).DisableAntiforgery();

            app.MapPost("/Host/ApproveBooking", [Authorize(Roles = "Host,Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int id) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == id);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;

                if (!isAdmin && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                if (booking.Status == BookingStatus.Pending)
                {
                    booking.Status = BookingStatus.AwaitingPayment;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã chấp nhận đơn đặt xe #{booking.BookingCode}. Khách hàng có thể tiến hành đặt cọc.");
                }
                return Results.Redirect("/Host");
            }).DisableAntiforgery();

            app.MapPost("/Host/RejectBooking", [Authorize(Roles = "Host,Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] string? reason) =>
            {
                var booking = await db.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
                if (booking == null) return Results.NotFound();

                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int currentUserId);
                bool isAdmin = http.User.IsInRole("Admin");
                bool isHost = booking.Vehicle != null && booking.Vehicle.HostId == currentUserId;

                if (!isAdmin && !isHost)
                {
                    return Results.Redirect("/Account/AccessDenied");
                }

                if (booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.AwaitingPayment)
                {
                    if (!string.IsNullOrWhiteSpace(booking.AppliedCouponCode))
                    {
                        var refundCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == booking.AppliedCouponCode);
                        if (refundCoupon != null && refundCoupon.UsedCount > 0)
                        {
                            refundCoupon.UsedCount -= 1;
                        }
                        booking.AppliedCouponCode = null;
                    }

                    booking.Status = BookingStatus.Cancelled;
                    booking.CancellationReason = string.IsNullOrWhiteSpace(reason) 
                        ? "Chủ xe bận / từ chối nhận chuyến thuê." 
                        : reason.Trim();

                    // Tự động giải phóng lịch khóa xe
                    var blockedDates = await db.CalendarBlockeds.Where(c => c.BookingId == bookingId).ToListAsync();
                    if (blockedDates.Any())
                    {
                        db.CalendarBlockeds.RemoveRange(blockedDates);
                    }

                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã từ chối đơn đặt xe #{booking.BookingCode} và giải phóng lịch xe thành công.");
                }
                return Results.Redirect("/Host");
            }).DisableAntiforgery();

            app.MapPost("/Host/RequestPayout", [Authorize(Roles = "Host,Admin")] async (
                HttpContext http,
                MiotoDbContext db,
                [FromForm] decimal amount,
                [FromForm] string? bankName,
                [FromForm] string? accountNumber,
                [FromForm] string? accountHolder) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(userIdStr, out int hostId)) return Results.Redirect("/Account/Login");

                var myVehicleIds = await db.Vehicles.Where(v => v.HostId == hostId).Select(v => v.Id).ToListAsync();
                var grossRows = await db.Bookings
                    .Where(b => myVehicleIds.Contains(b.VehicleId) &&
                                (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.InProgress || b.Status == BookingStatus.Completed))
                    .Select(b => new { b.TotalAmount, b.ExtraKmFee, b.ExtraOtherFee })
                    .ToListAsync();
                var totalGross = grossRows.Sum(x => x.TotalAmount + x.ExtraKmFee + x.ExtraOtherFee);

                var hostNet = Math.Round(totalGross * 0.85m, 0);
                var usedList = await db.HostPayoutRequests
                    .Where(p => p.HostId == hostId && p.Status != PayoutStatus.Rejected)
                    .Select(p => p.Amount)
                    .ToListAsync();
                var usedBalance = usedList.Sum();
                var available = Math.Max(0m, hostNet - usedBalance);

                if (amount < 50000m)
                {
                    SetTempMessage(http, "ErrorMessage", "Số tiền rút tối thiểu mỗi lệnh là 50.000đ.");
                    return Results.Redirect("/Host#payout-history");
                }

                if (amount > available)
                {
                    SetTempMessage(http, "ErrorMessage", $"Số tiền yêu cầu vượt quá số dư ví khả dụng ({available:N0}đ).");
                    return Results.Redirect("/Host#payout-history");
                }

                var user = await db.Users.FindAsync(hostId);
                var payout = new HostPayoutRequest
                {
                    HostId = hostId,
                    Amount = amount,
                    BankName = string.IsNullOrWhiteSpace(bankName) ? "Vietcombank" : bankName.Trim(),
                    AccountNumber = string.IsNullOrWhiteSpace(accountNumber) ? "0071008899" : accountNumber.Trim(),
                    AccountHolder = string.IsNullOrWhiteSpace(accountHolder) ? (user?.FullName ?? "Chủ xe EcoBike") : accountHolder.Trim(),
                    Status = PayoutStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };

                db.HostPayoutRequests.Add(payout);
                await db.SaveChangesAsync();

                SetTempMessage(http, "SuccessMessage", $"Đã gửi lệnh rút {amount:N0}đ về {payout.BankName} ({payout.AccountNumber})! Lệnh đang chờ Admin đối soát giải ngân.");
                return Results.Redirect("/Host#payout-history");
            }).DisableAntiforgery();

            app.MapPost("/Host/BlockVehicleDates", [Authorize(Roles = "Host,Admin")] async (
                HttpContext http,
                MiotoDbContext db,
                [FromForm] int vehicleId,
                [FromForm] DateTime startDate,
                [FromForm] DateTime endDate) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int hostId);
                bool isAdmin = http.User.IsInRole("Admin");

                var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId && (v.HostId == hostId || isAdmin));
                if (vehicle == null) return Results.Redirect("/Account/AccessDenied");

                if (endDate <= startDate)
                {
                    SetTempMessage(http, "ErrorMessage", "Ngày kết thúc bảo dưỡng phải sau ngày bắt đầu.");
                    return Results.Redirect("/Host#maintenance-calendar");
                }

                var hasConflict = await db.CalendarBlockeds.AnyAsync(c =>
                    c.VehicleId == vehicleId && c.StartDate < endDate && c.EndDate > startDate);

                if (hasConflict)
                {
                    SetTempMessage(http, "ErrorMessage", $"Xe [{vehicle.Model}] đã có lịch khách đặt hoặc lịch khóa trong khoảng ngày này.");
                    return Results.Redirect("/Host#maintenance-calendar");
                }

                db.CalendarBlockeds.Add(new CalendarBlocked
                {
                    VehicleId = vehicleId,
                    StartDate = startDate,
                    EndDate = endDate,
                    Reason = "MAINTENANCE"
                });
                await db.SaveChangesAsync();

                SetTempMessage(http, "SuccessMessage", $"Đã khóa lịch bảo dưỡng xe [{vehicle.Model}] từ {startDate:dd/MM/yyyy} đến {endDate:dd/MM/yyyy}.");
                return Results.Redirect("/Host#maintenance-calendar");
            }).DisableAntiforgery();

            app.MapPost("/Host/UnblockVehicleDates", [Authorize(Roles = "Host,Admin")] async (
                HttpContext http,
                MiotoDbContext db,
                [FromForm] int blockId) =>
            {
                var userIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(userIdStr, out int hostId);
                bool isAdmin = http.User.IsInRole("Admin");

                var block = await db.CalendarBlockeds.Include(c => c.Vehicle).FirstOrDefaultAsync(c => c.Id == blockId);
                if (block != null && block.Reason == "MAINTENANCE" && (isAdmin || block.Vehicle.HostId == hostId))
                {
                    db.CalendarBlockeds.Remove(block);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", "Đã mở khóa lịch xe, phương tiện có thể nhận khách trong khoảng ngày này.");
                }
                return Results.Redirect("/Host#maintenance-calendar");
            }).DisableAntiforgery();

            // =========================================================================
            // 5. ADMIN PORTAL ENDPOINTS
            // =========================================================================
            app.MapPost("/Admin/ApproveLicense", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int userId) =>
            {
                var user = await db.Users.FindAsync(userId);
                if (user != null)
                {
                    user.DriverLicenseStatus = DriverLicenseStatus.Approved;
                    user.RejectionReason = null;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã phê duyệt Giấy phép lái xe A1 cho khách hàng {user.FullName}.");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            app.MapPost("/Admin/RejectLicense", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int userId, [FromForm] string? reason) =>
            {
                var user = await db.Users.FindAsync(userId);
                if (user != null)
                {
                    user.DriverLicenseStatus = DriverLicenseStatus.Rejected;
                    user.RejectionReason = string.IsNullOrWhiteSpace(reason) ? "Hình ảnh GPLX bị mờ hoặc không trùng khớp." : reason.Trim();
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã từ chối hồ sơ GPLX của khách hàng {user.FullName}.");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            app.MapPost("/Admin/DeleteVehicle", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int vehicleId) =>
            {
                var vehicle = await db.Vehicles
                    .Include(v => v.Bookings)
                        .ThenInclude(b => b.Reviews)
                    .Include(v => v.Images)
                    .FirstOrDefaultAsync(v => v.Id == vehicleId);

                if (vehicle != null)
                {
                    if (vehicle.Bookings.Any(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.InProgress))
                    {
                        SetTempMessage(http, "ErrorMessage", $"Không thể xóa xe {vehicle.Model} vì đang có chuyến thuê diễn ra!");
                        return Results.Redirect("/Admin#vehicles");
                    }

                    if (vehicle.Bookings.Any(b => b.Status == BookingStatus.Completed))
                    {
                        vehicle.Status = VehicleStatus.Inactive;
                        await db.SaveChangesAsync();
                        SetTempMessage(http, "SuccessMessage", $"Xe {vehicle.Model} đã có lịch sử biên lai hoàn tất nên được chuyển sang Đã tạm khóa để bảo toàn đối soát kế toán.");
                        return Results.Redirect("/Admin#vehicles");
                    }

                    foreach (var oldBooking in vehicle.Bookings.ToList())
                    {
                        if (oldBooking.Reviews.Any()) db.Reviews.RemoveRange(oldBooking.Reviews);
                        db.Bookings.Remove(oldBooking);
                    }

                    var blocks = await db.CalendarBlockeds.Where(c => c.VehicleId == vehicleId).ToListAsync();
                    if (blocks.Any()) db.CalendarBlockeds.RemoveRange(blocks);
                    if (vehicle.Images.Any()) db.VehicleImages.RemoveRange(vehicle.Images);

                    db.Vehicles.Remove(vehicle);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã xóa thành công phương tiện {vehicle.Model} khỏi hệ thống.");
                }
                return Results.Redirect("/Admin#vehicles");
            }).DisableAntiforgery();

            app.MapPost("/Admin/UpdateVehiclePrice", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int vehicleId, [FromForm] decimal pricePerDay) =>
            {
                var vehicle = await db.Vehicles.FindAsync(vehicleId);
                if (vehicle != null && pricePerDay > 0)
                {
                    vehicle.PricePerDay = pricePerDay;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã cập nhật giá thuê của xe {vehicle.Model} thành {pricePerDay:N0}đ/ngày.");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            app.MapPost("/Admin/DeleteUser", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int userId) =>
            {
                var currentAdminIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                int.TryParse(currentAdminIdStr, out int currentAdminId);

                if (userId == currentAdminId)
                {
                    SetTempMessage(http, "ErrorMessage", "Bạn không thể tự xóa tài khoản Quản trị viên đang đăng nhập!");
                    return Results.Redirect("/Admin");
                }

                var user = await db.Users
                    .Include(u => u.OwnedVehicles)
                    .Include(u => u.Bookings)
                        .ThenInclude(b => b.Reviews)
                    .FirstOrDefaultAsync(u => u.Id == userId);

                if (user != null)
                {
                    if (user.Bookings.Any(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.InProgress))
                    {
                        SetTempMessage(http, "ErrorMessage", $"Không thể xóa người dùng {user.FullName} vì đang có đơn thuê xe hoạt động!");
                        return Results.Redirect("/Admin#users");
                    }

                    if (user.OwnedVehicles.Any())
                    {
                        SetTempMessage(http, "ErrorMessage", $"Tài khoản {user.FullName} đang sở hữu {user.OwnedVehicles.Count} xe trên sàn. Vui lòng xóa hoặc chuyển quyền sở hữu xe trước.");
                        return Results.Redirect("/Admin#users");
                    }

                    if (user.Bookings.Any(b => b.Status == BookingStatus.Completed))
                    {
                        SetTempMessage(http, "ErrorMessage", $"Tài khoản {user.FullName} đã có biên lai chuyến đi hoàn tất cần lưu trữ đối soát kế toán, không thể xóa vĩnh viễn.");
                        return Results.Redirect("/Admin#users");
                    }

                    var userReviews = await db.Reviews.Where(r => r.ReviewerId == userId).ToListAsync();
                    if (userReviews.Any()) db.Reviews.RemoveRange(userReviews);

                    foreach (var b in user.Bookings.ToList())
                    {
                        var bBlocks = await db.CalendarBlockeds.Where(c => c.BookingId == b.Id).ToListAsync();
                        if (bBlocks.Any()) db.CalendarBlockeds.RemoveRange(bBlocks);
                        db.Bookings.Remove(b);
                    }

                    db.Users.Remove(user);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã xóa tài khoản {user.FullName} ({user.Email}) thành công.");
                }
                return Results.Redirect("/Admin#users");
            }).DisableAntiforgery();

            app.MapPost("/Admin/ToggleVehicleStatus", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int vehicleId) =>
            {
                var vehicle = await db.Vehicles.FindAsync(vehicleId);
                if (vehicle != null)
                {
                    vehicle.Status = vehicle.Status == VehicleStatus.Active ? VehicleStatus.Inactive : VehicleStatus.Active;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã chuyển trạng thái xe {vehicle.Model} ({vehicle.LicensePlate}).");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            app.MapPost("/Admin/CancelBooking", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int bookingId, [FromForm] string? reason) =>
            {
                var booking = await db.Bookings.FindAsync(bookingId);
                if (booking != null)
                {
                    if ((booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.AwaitingPayment) &&
                        !string.IsNullOrWhiteSpace(booking.AppliedCouponCode))
                    {
                        var refundCoupon = await db.DiscountCoupons.FirstOrDefaultAsync(c => c.Code == booking.AppliedCouponCode);
                        if (refundCoupon != null && refundCoupon.UsedCount > 0)
                        {
                            refundCoupon.UsedCount -= 1;
                        }
                        booking.AppliedCouponCode = null;
                    }

                    booking.Status = BookingStatus.Cancelled;
                    booking.CancellationReason = string.IsNullOrWhiteSpace(reason) ? "Admin hủy đơn theo yêu cầu kiểm duyệt." : reason.Trim();
                    var blockedDates = await db.CalendarBlockeds.Where(c => c.BookingId == bookingId).ToListAsync();
                    if (blockedDates.Any()) db.CalendarBlockeds.RemoveRange(blockedDates);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã hủy chuyến thuê #{booking.BookingCode} và giải phóng lịch xe.");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            app.MapPost("/Admin/UpdateUserRole", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int userId, [FromForm] UserRole newRole) =>
            {
                var user = await db.Users.FindAsync(userId);
                if (user != null)
                {
                    var currentAdminIdStr = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    int.TryParse(currentAdminIdStr, out int currentAdminId);
                    if (user.Id == currentAdminId && newRole != UserRole.Admin)
                    {
                        SetTempMessage(http, "ErrorMessage", "Bạn không thể tự hạ quyền Admin của chính tài khoản đang đăng nhập!");
                        return Results.Redirect("/Admin");
                    }
                    var oldRole = user.Role;
                    user.Role = newRole;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Phân quyền thành công! [{user.FullName}] đã chuyển từ [{oldRole}] sang [{newRole}].");
                }
                return Results.Redirect("/Admin");
            }).DisableAntiforgery();

            // Quản lý Mã giảm giá (Discount Coupons CRUD tại trang Admin)
            app.MapPost("/Admin/CreateCoupon", [Authorize(Roles = "Admin")] async (
                HttpContext http,
                MiotoDbContext db,
                [FromForm] string code,
                [FromForm] string title,
                [FromForm] string? description,
                [FromForm] string? badgeLabel,
                [FromForm] int discountPercent,
                [FromForm] decimal maxDiscountAmount,
                [FromForm] int minRentalDays,
                [FromForm] int usageLimit,
                [FromForm] DateTime expiryDate) =>
            {
                var cleanCode = (code ?? "").Trim().ToUpperInvariant().Replace(" ", "");
                if (string.IsNullOrWhiteSpace(cleanCode) || string.IsNullOrWhiteSpace(title))
                {
                    SetTempMessage(http, "ErrorMessage", "Vui lòng nhập đầy đủ Mã Code và Tên chương trình khuyến mãi.");
                    return Results.Redirect("/Admin#coupons");
                }

                if (await db.DiscountCoupons.AnyAsync(c => c.Code == cleanCode))
                {
                    SetTempMessage(http, "ErrorMessage", $"Mã giảm giá '{cleanCode}' đã tồn tại trên hệ thống!");
                    return Results.Redirect("/Admin#coupons");
                }

                var coupon = new DiscountCoupon
                {
                    Code = cleanCode,
                    Title = title.Trim(),
                    Description = string.IsNullOrWhiteSpace(description) ? "Áp dụng cho xe máy điện trên toàn sàn" : description.Trim(),
                    BadgeLabel = string.IsNullOrWhiteSpace(badgeLabel) ? "ƯU ĐÃI" : badgeLabel.Trim().ToUpperInvariant(),
                    DiscountPercent = Math.Clamp(discountPercent, 1, 100),
                    MaxDiscountAmount = Math.Max(0m, maxDiscountAmount),
                    MinRentalDays = Math.Max(1, minRentalDays),
                    UsageLimit = Math.Max(1, usageLimit),
                    UsedCount = 0,
                    ExpiryDate = expiryDate == default ? DateTime.Today.AddMonths(3) : expiryDate,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                db.DiscountCoupons.Add(coupon);
                await db.SaveChangesAsync();
                SetTempMessage(http, "SuccessMessage", $"Đã tạo và phát hành mã giảm giá [{coupon.Code}] (-{coupon.DiscountPercent}%) thành công!");
                return Results.Redirect("/Admin#coupons");
            }).DisableAntiforgery();

            app.MapPost("/Admin/UpdateCoupon", [Authorize(Roles = "Admin")] async (
                HttpContext http,
                MiotoDbContext db,
                [FromForm] int couponId,
                [FromForm] string code,
                [FromForm] string title,
                [FromForm] string? description,
                [FromForm] string? badgeLabel,
                [FromForm] int discountPercent,
                [FromForm] decimal maxDiscountAmount,
                [FromForm] int minRentalDays,
                [FromForm] int usageLimit,
                [FromForm] DateTime expiryDate) =>
            {
                var coupon = await db.DiscountCoupons.FindAsync(couponId);
                if (coupon == null)
                {
                    SetTempMessage(http, "ErrorMessage", "Không tìm thấy mã giảm giá cần cập nhật.");
                    return Results.Redirect("/Admin#coupons");
                }

                var cleanCode = (code ?? "").Trim().ToUpperInvariant().Replace(" ", "");
                if (!string.IsNullOrEmpty(cleanCode) && cleanCode != coupon.Code)
                {
                    if (await db.DiscountCoupons.AnyAsync(c => c.Code == cleanCode && c.Id != couponId))
                    {
                        SetTempMessage(http, "ErrorMessage", $"Mã '{cleanCode}' đã trùng với mã giảm giá khác!");
                        return Results.Redirect("/Admin#coupons");
                    }
                    coupon.Code = cleanCode;
                }

                if (!string.IsNullOrWhiteSpace(title)) coupon.Title = title.Trim();
                if (!string.IsNullOrWhiteSpace(description)) coupon.Description = description.Trim();
                if (!string.IsNullOrWhiteSpace(badgeLabel)) coupon.BadgeLabel = badgeLabel.Trim().ToUpperInvariant();
                coupon.DiscountPercent = Math.Clamp(discountPercent, 1, 100);
                coupon.MaxDiscountAmount = Math.Max(0m, maxDiscountAmount);
                coupon.MinRentalDays = Math.Max(1, minRentalDays);
                coupon.UsageLimit = Math.Max(1, usageLimit);
                if (expiryDate != default) coupon.ExpiryDate = expiryDate;

                await db.SaveChangesAsync();
                SetTempMessage(http, "SuccessMessage", $"Đã cập nhật thông tin mã giảm giá [{coupon.Code}] thành công!");
                return Results.Redirect("/Admin#coupons");
            }).DisableAntiforgery();

            app.MapPost("/Admin/ToggleCoupon", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int couponId) =>
            {
                var coupon = await db.DiscountCoupons.FindAsync(couponId);
                if (coupon != null)
                {
                    coupon.IsActive = !coupon.IsActive;
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", coupon.IsActive
                        ? $"Đã kích hoạt lại mã giảm giá [{coupon.Code}]."
                        : $"Đã tạm khóa mã giảm giá [{coupon.Code}].");
                }
                return Results.Redirect("/Admin#coupons");
            }).DisableAntiforgery();

            app.MapPost("/Admin/DeleteCoupon", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int couponId) =>
            {
                var coupon = await db.DiscountCoupons.FindAsync(couponId);
                if (coupon != null)
                {
                    var deletedCode = coupon.Code;
                    db.DiscountCoupons.Remove(coupon);
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã xóa mã giảm giá [{deletedCode}] khỏi hệ thống.");
                }
                return Results.Redirect("/Admin#coupons");
            }).DisableAntiforgery();

            app.MapPost("/Admin/ApprovePayout", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int payoutId) =>
            {
                var payout = await db.HostPayoutRequests.Include(p => p.Host).FirstOrDefaultAsync(p => p.Id == payoutId);
                if (payout != null && payout.Status == PayoutStatus.Pending)
                {
                    payout.Status = PayoutStatus.Approved;
                    payout.ProcessedAt = DateTime.UtcNow;
                    payout.AdminNote = $"Đã chuyển khoản giải ngân lúc {DateTime.Now:HH:mm dd/MM/yyyy}";
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã phê duyệt giải ngân {payout.Amount:N0}đ cho đối tác [{payout.Host?.FullName}].");
                }
                return Results.Redirect("/Admin#payouts");
            }).DisableAntiforgery();

            app.MapPost("/Admin/RejectPayout", [Authorize(Roles = "Admin")] async (HttpContext http, MiotoDbContext db, [FromForm] int payoutId, [FromForm] string? note) =>
            {
                var payout = await db.HostPayoutRequests.Include(p => p.Host).FirstOrDefaultAsync(p => p.Id == payoutId);
                if (payout != null && payout.Status == PayoutStatus.Pending)
                {
                    payout.Status = PayoutStatus.Rejected;
                    payout.ProcessedAt = DateTime.UtcNow;
                    payout.AdminNote = string.IsNullOrWhiteSpace(note) ? "Sai thông tin số tài khoản thụ hưởng (đã hoàn tiền về ví)." : note.Trim();
                    await db.SaveChangesAsync();
                    SetTempMessage(http, "SuccessMessage", $"Đã từ chối lệnh rút tiền #WD-{payout.Id:D4} và hoàn lại {payout.Amount:N0}đ vào Ví Chủ xe.");
                }
                return Results.Redirect("/Admin#payouts");
            }).DisableAntiforgery();
        }

        public static async Task SignInUserAsync(HttpContext http, User user, bool isPersistent)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim("DriverLicenseStatus", user.DriverLicenseStatus.ToString()),
                new Claim("AvatarUrl", user.AvatarUrl ?? "https://images.unsplash.com/photo-1535713875002-d1d0cf377fde?w=100")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            var authProperties = new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
            };

            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, authProperties);
        }

        private static void SetTempMessage(HttpContext http, string key, string message)
        {
            var factory = http.RequestServices.GetService<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataDictionaryFactory>();
            if (factory != null)
            {
                var tempData = factory.GetTempData(http);
                tempData[key] = message;
                tempData.Save();
            }
        }
    }
}
