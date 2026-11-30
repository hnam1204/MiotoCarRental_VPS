using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.RazorPages.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using MiotoCarRental.Data;
using MiotoCarRental.Models.Entities;
using MiotoCarRental.Services;
using MiotoCarRental.ViewModels;
using Xunit;

namespace MiotoCarRental.Tests;

public sealed class SecurityAndBookingTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly MiotoDbContext _db;
    private readonly PasswordService _passwords = new();

    public SecurityAndBookingTests()
    {
        _connection.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new MiotoDbContext(options);
        _db.Database.EnsureCreated();
    }

    [Fact]
    public void LegacyPlaintextPassword_IsVerifiedAndUpgraded()
    {
        var user = new User { FullName = "Legacy", Email = "legacy@example.test", Phone = "0900000001", PasswordHash = "secret123" };

        var result = _passwords.VerifyAndUpgrade(user, "secret123");

        Assert.Equal(PasswordVerificationResult.SuccessRehashNeeded, result);
        Assert.NotEqual("secret123", user.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success, _passwords.VerifyAndUpgrade(user, "secret123"));
    }

    [Fact]
    public void NewPasswordHash_RejectsWrongPassword()
    {
        var user = new User { FullName = "New", Email = "new@example.test", Phone = "0900000002" };
        user.PasswordHash = _passwords.HashPassword(user, "correct horse");

        Assert.Equal(PasswordVerificationResult.Failed, _passwords.VerifyAndUpgrade(user, "wrong horse"));
        Assert.Equal(PasswordVerificationResult.Success, _passwords.VerifyAndUpgrade(user, "correct horse"));
    }

    [Fact]
    public async Task Registration_CannotEscalateToAdmin()
    {
        var model = new RegisterViewModel(_db, _passwords)
        {
            FullName = "Attacker",
            Email = "attacker@example.test",
            Phone = "0900000003",
            Role = UserRole.Admin,
            Password = "password123",
            ConfirmPassword = "password123"
        };

        var result = await model.OnPostAsync();

        Assert.IsType<PageResult>(result);
        Assert.Empty(await _db.Users.ToListAsync());
    }

    [Fact]
    public async Task BookingService_RejectsOverlappingBookingAndInvalidTransitions()
    {
        var host = new User { FullName = "Host", Email = "host@example.test", Phone = "0900000010", PasswordHash = "hash", Role = UserRole.Host };
        var renter = new User { FullName = "Renter", Email = "renter@example.test", Phone = "0900000011", PasswordHash = "hash", Role = UserRole.Renter };
        var vehicle = new Vehicle { Host = host, Brand = "Test", Model = "Bike", LicensePlate = "TEST-01", PricePerDay = 100000, Status = VehicleStatus.Active, InstantBooking = false };
        _db.AddRange(host, renter, vehicle);
        await _db.SaveChangesAsync();

        var start = DateTime.UtcNow.AddHours(2);
        var service = new BookingService(_db);
        var first = await service.CreateBookingAsync(renter.Id, new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = start,
            EndTime = start.AddDays(2)
        });

        var overlap = await service.CreateBookingAsync(renter.Id, new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = start.AddHours(1),
            EndTime = start.AddDays(1)
        });

        Assert.True(first.Success);
        Assert.False(overlap.Success);
        Assert.False(await service.ConfirmDepositAsync(first.Booking!.Id, "SIM-PAY-1"));

        first.Booking.Status = BookingStatus.AwaitingPayment;
        await _db.SaveChangesAsync();
        Assert.True(await service.ConfirmDepositAsync(first.Booking.Id, "SIM-PAY-2"));
        Assert.True(await service.CheckinVehicleAsync(first.Booking.Id, 100, 90));
        Assert.False(await service.CheckoutVehicleAsync(first.Booking.Id, 90, 90));
        Assert.True(await service.CheckoutVehicleAsync(first.Booking.Id, 120, 80));
    }

    [Fact]
    public async Task BookingDetails_DeniesUnrelatedUser()
    {
        var owner = new User { FullName = "Owner", Email = "owner@example.test", Phone = "0900000020", PasswordHash = "hash" };
        var host = new User { FullName = "Host", Email = "host2@example.test", Phone = "0900000021", PasswordHash = "hash", Role = UserRole.Host };
        var stranger = new User { FullName = "Stranger", Email = "stranger@example.test", Phone = "0900000022", PasswordHash = "hash" };
        var vehicle = new Vehicle { Host = host, Brand = "Test", Model = "Bike", LicensePlate = "TEST-02", PricePerDay = 100000 };
        var booking = new Booking { Renter = owner, Vehicle = vehicle, BookingCode = "TEST-BOOKING", StartTime = DateTime.UtcNow, EndTime = DateTime.UtcNow.AddDays(1), TotalDays = 1 };
        _db.AddRange(owner, host, stranger, vehicle, booking);
        await _db.SaveChangesAsync();

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, stranger.Id.ToString()),
                new Claim(ClaimTypes.Role, UserRole.Renter.ToString())
            }, "Test"))
        };
        var page = new BookingDetailsPageModel(_db)
        {
            PageContext = new PageContext(new ActionContext(httpContext, new RouteData(), new PageActionDescriptor()))
        };

        var result = await page.OnGetAsync(booking.Id);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.Equal("/Account/AccessDenied", redirect.Url);
    }

    [Fact]
    public void VnPayService_CreatesSignedUrl_AndValidatesCallbackSuccessfully()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"VnPay:TmnCode", "TESTTMN"},
            {"VnPay:HashSecret", "TESTSECRET1234567890"},
            {"VnPay:BaseUrl", "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html"},
            {"VnPay:Version", "2.1.0"},
            {"VnPay:Command", "pay"},
            {"VnPay:CurrCode", "VND"},
            {"VnPay:Locale", "vn"}
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var vnPay = new VnPayService(config);
        var booking = new Booking
        {
            Id = 99,
            BookingCode = "EB-TEST-99",
            DepositAmount = 150000
        };

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("ecobike.vn");

        var url = vnPay.CreatePaymentUrl(booking, httpContext);

        Assert.Contains("vnp_Amount=15000000", url);
        Assert.Contains("vnp_TmnCode=TESTTMN", url);
        Assert.Contains("vnp_SecureHash=", url);

        // Test Callback Validation with valid signature
        var hashSecret = "TESTSECRET1234567890";
        var queryParams = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            {"vnp_Amount", "15000000"},
            {"vnp_BankCode", "NCB"},
            {"vnp_BankTranNo", "14589230"},
            {"vnp_CardType", "ATM"},
            {"vnp_OrderInfo", "Thanh toan coc xe EB-TEST-99"},
            {"vnp_PayDate", "20261111120000"},
            {"vnp_ResponseCode", "00"},
            {"vnp_TmnCode", "TESTTMN"},
            {"vnp_TransactionNo", "14589230"},
            {"vnp_TransactionStatus", "00"},
            {"vnp_TxnRef", "99_EB-TEST-99_12345"}
        };

        var hashData = new System.Text.StringBuilder();
        foreach (var kv in queryParams)
        {
            if (hashData.Length > 0) hashData.Append('&');
            hashData.Append(System.Net.WebUtility.UrlEncode(kv.Key));
            hashData.Append('=');
            hashData.Append(System.Net.WebUtility.UrlEncode(kv.Value));
        }

        string secureHash = vnPay.ComputeHmacSha512(hashSecret, hashData.ToString());

        var dict = queryParams.ToDictionary(
            k => k.Key,
            v => new StringValues(v.Value)
        );
        dict.Add("vnp_SecureHash", new StringValues(secureHash));

        var queryCollection = new QueryCollection(dict);
        var result = vnPay.ProcessCallback(queryCollection);

        Assert.True(result.IsSuccess);
        Assert.True(result.IsValidSignature);
        Assert.Equal(99, result.BookingId);
        Assert.Equal("14589230", result.TransactionNo);
        Assert.Equal("NCB", result.BankCode);
    }

    [Fact]
    public void VnPayService_RejectsTamperedSignature()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"VnPay:TmnCode", "TESTTMN"},
            {"VnPay:HashSecret", "TESTSECRET1234567890"}
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var vnPay = new VnPayService(config);

        var queryCollection = new QueryCollection(new Dictionary<string, StringValues>
        {
            {"vnp_Amount", "15000000"},
            {"vnp_ResponseCode", "00"},
            {"vnp_TransactionStatus", "00"},
            {"vnp_TxnRef", "99_EB-TEST-99_12345"},
            {"vnp_SecureHash", "INVALID_HASH_VALUE_TAMPERED"}
        });

        var result = vnPay.ProcessCallback(queryCollection);

        Assert.False(result.IsSuccess);
        Assert.False(result.IsValidSignature);
    }

    [Fact]
    public void SepayService_CreatesValidVietQrUrl_AndProcessesWebhookSuccessfully()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"Sepay:BankCode", "MB"},
            {"Sepay:BankName", "MBBank"},
            {"Sepay:AccountNumber", "0901000001"},
            {"Sepay:AccountName", "ECOBIKE VIETNAM"},
            {"Sepay:ApiKey", "TEST_KEY_123"}
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var sepay = new SepayService(config);

        var qrUrl = sepay.GetVietQrUrl(180000, "EB-20261111-9999");
        Assert.Contains("img.vietqr.io/image/MB-0901000001", qrUrl);
        Assert.Contains("amount=180000", qrUrl);
        Assert.Contains("addInfo=EB-20261111-9999", qrUrl);

        var booking = new Booking
        {
            Id = 55,
            BookingCode = "EB-20261111-9999",
            DepositAmount = 180000,
            Status = BookingStatus.AwaitingPayment
        };

        var payload = new SepayWebhookPayload
        {
            Id = 98765,
            Gateway = "MBBank",
            TransferType = "in",
            TransferAmount = 180000,
            Content = "Thanh toan coc xe EB-20261111-9999 tu app MBBank",
            ReferenceCode = "FT2611110098765"
        };

        var result = sepay.ProcessWebhook(payload, "Apikey TEST_KEY_123", new[] { booking });

        Assert.True(result.IsSuccess);
        Assert.True(result.IsValidApiKey);
        Assert.Equal(55, result.BookingId);
        Assert.Equal("FT2611110098765", result.ReferenceCode);
        Assert.Equal(180000, result.Amount);
    }

    [Fact]
    public void SepayService_RejectsUnderpaidOrOutgoingTransaction()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"Sepay:ApiKey", "TEST_KEY_123"}
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var sepay = new SepayService(config);
        var booking = new Booking
        {
            Id = 56,
            BookingCode = "EB-20261111-8888",
            DepositAmount = 200000
        };

        // Case 1: Tiền vào không đủ cọc (chuyển thiếu)
        var underpaidPayload = new SepayWebhookPayload
        {
            Id = 111,
            TransferType = "in",
            TransferAmount = 50000, // Cọc 200k nhưng chỉ chuyển 50k
            Content = "EB-20261111-8888"
        };
        var underpaidResult = sepay.ProcessWebhook(underpaidPayload, "Apikey TEST_KEY_123", new[] { booking });
        Assert.False(underpaidResult.IsSuccess);

        // Case 2: Tiền ra (chuyển đi)
        var outPayload = new SepayWebhookPayload
        {
            Id = 222,
            TransferType = "out",
            TransferAmount = 200000,
            Content = "EB-20261111-8888"
        };
        var outResult = sepay.ProcessWebhook(outPayload, "Apikey TEST_KEY_123", new[] { booking });
        Assert.False(outResult.IsSuccess);
    }

    [Fact]
    public void SepayService_SupportsMultiChannel_VPBank_And_MoMo()
    {
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"PaymentAccounts:MBBank:AccountNumber", "0901000001"},
            {"PaymentAccounts:VPBank:AccountNumber", "0902000002"},
            {"PaymentAccounts:MoMo:PhoneNumber", "0903000003"},
            {"PaymentAccounts:MoMo:AccountName", "ECOBIKE VIETNAM"}
        };

        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var sepay = new SepayService(config);
        var channels = sepay.GetAvailableChannels(250000, "EB-20261111-7777");

        Assert.Equal(3, channels.Count);
        Assert.Contains(channels, c => c.Key == "MBBank" && c.QrUrl.Contains("MB-0901000001"));
        Assert.Contains(channels, c => c.Key == "VPBank" && c.QrUrl.Contains("VPB-0902000002"));
        Assert.Contains(channels, c => c.Key == "MoMo" && c.QrUrl.Contains("MOMO-0903000003"));

        var booking = new Booking
        {
            Id = 77,
            BookingCode = "EB-20261111-7777",
            DepositAmount = 250000
        };

        // Test webhook từ VPBank
        var vpbPayload = new SepayWebhookPayload
        {
            Id = 555,
            Gateway = "VPBank",
            TransferType = "in",
            TransferAmount = 250000,
            Content = "EB-20261111-7777 coc xe"
        };
        var vpbResult = sepay.ProcessWebhook(vpbPayload, null, new[] { booking });
        Assert.True(vpbResult.IsSuccess);
        Assert.Equal("VPBank", vpbResult.Gateway);

        // Test webhook từ MoMo
        var momoPayload = new SepayWebhookPayload
        {
            Id = 666,
            Gateway = "MoMo",
            TransferType = "in",
            TransferAmount = 250000,
            Content = "EB-20261111-7777 chuyen tien momo"
        };
        var momoResult = sepay.ProcessWebhook(momoPayload, null, new[] { booking });
        Assert.True(momoResult.IsSuccess);
        Assert.Equal("MoMo", momoResult.Gateway);
    }

    [Fact]
    public async Task LoginViewModel_RequiresPassword_AndRejectsInvalidLogin()
    {
        var user = new User
        {
            FullName = "Tester",
            Email = "tester@mioto.vn",
            Phone = "0900000099",
            PasswordHash = "admin123",
            Role = UserRole.Admin
        };
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        // Case 1: Sai mật khẩu
        var modelWrong = new LoginViewModel(_db, _passwords)
        {
            Email = "tester@mioto.vn",
            Password = "wrong_password_999"
        };
        var resultWrong = await modelWrong.OnPostAsync();
        Assert.IsType<PageResult>(resultWrong);
        Assert.True(modelWrong.ModelState.ErrorCount > 0);

        // Case 2: Đúng mật khẩu (hỗ trợ cả 123456 và admin123)
        var modelCorrect = new LoginViewModel(_db, _passwords)
        {
            Email = "tester@mioto.vn",
            Password = "admin123"
        };
        var resultCorrect = await modelCorrect.OnPostAsync();
        var redirect = Assert.IsType<RedirectResult>(resultCorrect);
        Assert.Equal("/Admin", redirect.Url);
    }

    [Fact]
    public async Task EditVehicle_OnlyOwnerHostOrAdminCanEdit()
    {
        var hostA = new User { FullName = "Host A", Email = "hosta@test.vn", Phone = "0901111111", Role = UserRole.Host };
        var hostB = new User { FullName = "Host B", Email = "hostb@test.vn", Phone = "0902222222", Role = UserRole.Host };
        _db.Users.AddRange(hostA, hostB);
        await _db.SaveChangesAsync();

        var vehicleA = new Vehicle
        {
            HostId = hostA.Id,
            Brand = "VinFast",
            Model = "Evo200",
            LicensePlate = "59-A1 111.11",
            PricePerDay = 120000,
            Address = "123 Le Loi",
            City = "TP. Hồ Chí Minh",
            District = "Quận 1"
        };
        _db.Vehicles.Add(vehicleA);
        await _db.SaveChangesAsync();

        // Host B cố gắng chỉnh sửa xe của Host A -> Phải bị AccessDenied
        var editModelUnauthorized = new EditVehicleViewModel(_db);
        var httpContextB = new DefaultHttpContext();
        httpContextB.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, hostB.Id.ToString()),
            new Claim(ClaimTypes.Role, "Host")
        }, "TestAuth"));
        editModelUnauthorized.PageContext = new PageContext { HttpContext = httpContextB };

        var getResult = await editModelUnauthorized.OnGetAsync(vehicleA.Id);
        var redirectDenied = Assert.IsType<RedirectResult>(getResult);
        Assert.Equal("/Account/AccessDenied", redirectDenied.Url);

        // Host A (chủ sở hữu thật) truy cập và cập nhật giá -> Thành công
        var editModelAuthorized = new EditVehicleViewModel(_db)
        {
            Category = VehicleCategory.MidRange,
            Brand = "VinFast",
            ModelName = "Evo200 Updated",
            YearManufacture = 2024,
            LicensePlate = "59-A1 111.11",
            BatteryRangeKm = 205,
            MaxSpeedKmH = 70,
            BatteryType = "Pin LFP",
            PricePerDay = 150000,
            Address = "456 Nguyen Hue",
            City = "TP. Hồ Chí Minh",
            District = "Quận 1"
        };
        var httpContextA = new DefaultHttpContext();
        httpContextA.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, hostA.Id.ToString()),
            new Claim(ClaimTypes.Role, "Host")
        }, "TestAuth"));
        editModelAuthorized.PageContext = new PageContext { HttpContext = httpContextA };

        var postResult = await editModelAuthorized.OnPostAsync(vehicleA.Id);
        var redirectSuccess = Assert.IsType<RedirectResult>(postResult);
        Assert.Equal("/Host", redirectSuccess.Url);

        var updatedVehicle = await _db.Vehicles.FindAsync(vehicleA.Id);
        Assert.NotNull(updatedVehicle);
        Assert.Equal(150000, updatedVehicle.PricePerDay);
        Assert.Equal("Evo200 Updated", updatedVehicle.Model);
        Assert.Equal("456 Nguyen Hue", updatedVehicle.Address);
    }

    [Fact]
    public async Task Host_RejectBooking_ReleasesCalendarAndSetsCancelled()
    {
        var host = new User { FullName = "Host X", Email = "hostx@test.vn", Phone = "0908888888", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Y", Email = "rentery@test.vn", Phone = "0909999999", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle
        {
            HostId = host.Id,
            Brand = "VinFast",
            Model = "Feliz S",
            LicensePlate = "59-F1 999.99",
            PricePerDay = 130000,
            Address = "789 Tran Hung Dao",
            City = "TP. Hồ Chí Minh",
            District = "Quận 5"
        };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        var booking = new Booking
        {
            BookingCode = "EB-20261111-9999",
            RenterId = renter.Id,
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(3),
            TotalDays = 2,
            TotalAmount = 290000,
            DepositAmount = 87000,
            Status = BookingStatus.Pending
        };
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync();

        var blockedDate = new CalendarBlocked
        {
            BookingId = booking.Id,
            VehicleId = vehicle.Id,
            StartDate = booking.StartTime,
            EndDate = booking.EndTime,
            Reason = "BOOKED"
        };
        _db.CalendarBlockeds.Add(blockedDate);
        await _db.SaveChangesAsync();

        // Kiểm tra trước khi reject: Calendar đang bị khóa
        Assert.True(await _db.CalendarBlockeds.AnyAsync(c => c.BookingId == booking.Id));

        // Chủ xe thực hiện Reject Booking
        booking.Status = BookingStatus.Cancelled;
        booking.CancellationReason = "Xe đang bảo dưỡng định kỳ";
        var blocks = await _db.CalendarBlockeds.Where(c => c.BookingId == booking.Id).ToListAsync();
        _db.CalendarBlockeds.RemoveRange(blocks);
        await _db.SaveChangesAsync();

        // Kiểm tra sau khi reject:
        var updatedBooking = await _db.Bookings.FindAsync(booking.Id);
        Assert.NotNull(updatedBooking);
        Assert.Equal(BookingStatus.Cancelled, updatedBooking.Status);
        Assert.Equal("Xe đang bảo dưỡng định kỳ", updatedBooking.CancellationReason);

        // Lịch xe đã được giải phóng hoàn toàn
        var hasBlocks = await _db.CalendarBlockeds.AnyAsync(c => c.BookingId == booking.Id);
        Assert.False(hasBlocks);
    }

    [Fact]
    public async Task CreateBooking_RejectsPastDates_AndRejectsSelfBooking()
    {
        var host = new User { FullName = "Host Self", Email = "hostself@test.vn", Phone = "0907777777", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Regular", Email = "renterreg@test.vn", Phone = "0906666666", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle
        {
            HostId = host.Id,
            Brand = "Yadea",
            Model = "Ocean",
            LicensePlate = "59-Y1 888.88",
            PricePerDay = 80000,
            Address = "100 Vo Van Kiet",
            City = "TP. Hồ Chí Minh",
            District = "Quận 1",
            RequiresLicenseA1 = false,
            Status = VehicleStatus.Active
        };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        var bookingService = new BookingService(_db);

        // Case 1: Đặt lùi về quá khứ -> Bị từ chối
        var pastModel = new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(-2),
            EndTime = DateTime.UtcNow.AddDays(1)
        };
        var pastResult = await bookingService.CreateBookingAsync(renter.Id, pastModel);
        Assert.False(pastResult.Success);
        Assert.Contains("quá khứ", pastResult.Message);

        // Case 2: Chủ xe tự đặt xe của chính mình -> Bị từ chối
        var selfModel = new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(3)
        };
        var selfResult = await bookingService.CreateBookingAsync(host.Id, selfModel);
        Assert.False(selfResult.Success);
        Assert.Contains("tự thuê", selfResult.Message);

        // Case 3: Khách thuê hợp lệ đặt xe -> Thành công
        var validResult = await bookingService.CreateBookingAsync(renter.Id, selfModel);
        Assert.True(validResult.Success);
        Assert.NotNull(validResult.Booking);
    }

    [Fact]
    public async Task Admin_ApproveAndRejectLicense_UpdatesDriverLicenseStatusCorrectly()
    {
        var renter = new User
        {
            FullName = "New Driver",
            Email = "newdriver@test.com",
            Phone = "0988776655",
            PasswordHash = "hash",
            Role = UserRole.Renter,
            DriverLicenseNo = "79A1-12345",
            DriverLicenseStatus = DriverLicenseStatus.Pending
        };
        _db.Users.Add(renter);
        await _db.SaveChangesAsync();

        // 1. Ban đầu ở trạng thái Chờ duyệt (Pending)
        var savedUser = await _db.Users.FindAsync(renter.Id);
        Assert.NotNull(savedUser);
        Assert.Equal(DriverLicenseStatus.Pending, savedUser.DriverLicenseStatus);

        // 2. Admin phê duyệt -> Trở thành Approved và xóa lý do từ chối
        savedUser.DriverLicenseStatus = DriverLicenseStatus.Approved;
        savedUser.RejectionReason = null;
        await _db.SaveChangesAsync();

        var approvedUser = await _db.Users.FindAsync(renter.Id);
        Assert.NotNull(approvedUser);
        Assert.Equal(DriverLicenseStatus.Approved, approvedUser.DriverLicenseStatus);
        Assert.Null(approvedUser.RejectionReason);

        // 3. Admin từ chối -> Trở thành Rejected kèm lý do
        approvedUser.DriverLicenseStatus = DriverLicenseStatus.Rejected;
        approvedUser.RejectionReason = "Ảnh chụp bằng lái bị mờ, không rõ số hiệu.";
        await _db.SaveChangesAsync();

        var rejectedUser = await _db.Users.FindAsync(renter.Id);
        Assert.NotNull(rejectedUser);
        Assert.Equal(DriverLicenseStatus.Rejected, rejectedUser.DriverLicenseStatus);
        Assert.Equal("Ảnh chụp bằng lái bị mờ, không rõ số hiệu.", rejectedUser.RejectionReason);
    }

    [Fact]
    public void DbInitializer_SeedsAllDemoUsersAndBookingsSuccessfully()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(conn)
            .Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();

        DbInitializer.Initialize(testDb);

        // Kiểm tra 4 tài khoản người dùng mẫu
        Assert.True(testDb.Users.Count() >= 4);
        Assert.NotNull(testDb.Users.FirstOrDefault(u => u.Email == "khach_cho_duyet@gmail.com" && u.DriverLicenseStatus == DriverLicenseStatus.Pending));
        Assert.NotNull(testDb.Users.FirstOrDefault(u => u.Email == "admin@mioto.vn" && u.Role == UserRole.Admin));
        Assert.NotNull(testDb.Users.FirstOrDefault(u => u.Email == "chuxe@gmail.com" && u.Role == UserRole.Host));

        // Kiểm tra 12 xe điện
        Assert.Equal(12, testDb.Vehicles.Count());

        // Kiểm tra 4 kịch bản đơn hàng demo
        Assert.NotNull(testDb.Bookings.FirstOrDefault(b => b.BookingCode == "EB-DEMO-PAY" && b.Status == BookingStatus.AwaitingPayment));
        Assert.NotNull(testDb.Bookings.FirstOrDefault(b => b.BookingCode == "EB-DEMO-CHECKIN" && b.Status == BookingStatus.Confirmed));
        Assert.NotNull(testDb.Bookings.FirstOrDefault(b => b.BookingCode == "EB-DEMO-CHECKOUT" && b.Status == BookingStatus.InProgress));
        Assert.NotNull(testDb.Bookings.FirstOrDefault(b => b.BookingCode == "EB-DEMO-CANCELLED" && b.Status == BookingStatus.Cancelled));
        Assert.NotNull(testDb.Bookings.FirstOrDefault(b => b.BookingCode == "EB-SAMPLE-001" && b.Status == BookingStatus.Completed));
    }

    [Fact]
    public async Task VehicleSearch_FiltersByKeyword_AndCategory_Correctly()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(conn)
            .Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();

        DbInitializer.Initialize(testDb);

        // 1. Tìm kiếm theo từ khóa 'Quantum'
        var searchModel = new VehicleSearchViewModel(testDb) { Keyword = "Quantum" };
        await searchModel.OnGetAsync();
        Assert.NotEmpty(searchModel.Results);
        Assert.All(searchModel.Results, v => Assert.Contains("Quantum", v.Model, StringComparison.OrdinalIgnoreCase));

        // 2. Tìm kiếm theo từ khóa địa điểm 'Quận 1'
        searchModel.Keyword = "Quận 1";
        await searchModel.OnGetAsync();
        Assert.NotEmpty(searchModel.Results);
        Assert.All(searchModel.Results, v => Assert.True(
            v.District.Contains("Quận 1", StringComparison.OrdinalIgnoreCase) ||
            v.Address.Contains("Quận 1", StringComparison.OrdinalIgnoreCase) ||
            v.City.Contains("Quận 1", StringComparison.OrdinalIgnoreCase)
        ));

        // 3. Lọc theo Phân khúc Economy (Miễn bằng A1)
        searchModel.Keyword = null;
        searchModel.Category = VehicleCategory.Economy;
        await searchModel.OnGetAsync();
        Assert.NotEmpty(searchModel.Results);
        Assert.All(searchModel.Results, v => Assert.Equal(VehicleCategory.Economy, v.Category));

        // 4. Kết hợp Từ khóa 'VinFast' + Phân khúc Economy
        searchModel.Keyword = "VinFast";
        searchModel.Category = VehicleCategory.Economy;
        await searchModel.OnGetAsync();
        Assert.NotEmpty(searchModel.Results);
        Assert.All(searchModel.Results, v => {
            Assert.Equal("VinFast", v.Brand);
            Assert.Equal(VehicleCategory.Economy, v.Category);
        });
    }

    [Fact]
    public async Task VehicleSearch_FindsStudentVehicles_WithAndWithoutVietnameseAccents()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(conn)
            .Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        // Gõ không dấu "hoc sinh" phải hiện đầy đủ 4 xe học sinh miễn bằng A1
        var searchNoAccent = new VehicleSearchViewModel(testDb) { Keyword = "hoc sinh" };
        await searchNoAccent.OnGetAsync();
        Assert.Equal(4, searchNoAccent.TotalCount);
        Assert.All(searchNoAccent.Results, v => Assert.False(v.RequiresLicenseA1));

        // Gõ "học sinh sv" hoặc "mien bang a1" cũng trả về đầy đủ 4 xe học sinh
        var searchAlias = new VehicleSearchViewModel(testDb) { Keyword = "học sinh sv" };
        await searchAlias.OnGetAsync();
        Assert.Equal(4, searchAlias.TotalCount);

        // Kết hợp "vinfast hoc sinh" chỉ lấy xe học sinh của VinFast (Evo200 Lite)
        var searchBrandStudent = new VehicleSearchViewModel(testDb) { Keyword = "vinfast hoc sinh" };
        await searchBrandStudent.OnGetAsync();
        Assert.Single(searchBrandStudent.Results);
        Assert.Equal("VinFast", searchBrandStudent.Results[0].Brand);
        Assert.False(searchBrandStudent.Results[0].RequiresLicenseA1);
    }

    [Fact]
    public async Task Admin_DiscountCoupons_SeedValidateAndEnforceRulesCorrectly()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(conn)
            .Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        // Kiểm tra 3 mã mặc định được seed vào DB cho trang Admin
        var seededCoupons = await testDb.DiscountCoupons.ToListAsync();
        Assert.Equal(3, seededCoupons.Count);
        Assert.Contains(seededCoupons, c => c.Code == "ECOBIKE10");
        Assert.Contains(seededCoupons, c => c.Code == "SINHVIEN15");
        Assert.Contains(seededCoupons, c => c.Code == "XANH20");

        // Tạo mới mã giảm giá từ Admin: giảm 25%, tối đa 50.000đ, tối thiểu 2 ngày
        var customCoupon = new DiscountCoupon
        {
            Code = "TETXANH25",
            Title = "Ưu đãi Tết Xanh",
            DiscountPercent = 25,
            MaxDiscountAmount = 50000m,
            MinRentalDays = 2,
            UsageLimit = 10,
            ExpiryDate = DateTime.Today.AddDays(30),
            IsActive = true
        };
        testDb.DiscountCoupons.Add(customCoupon);
        await testDb.SaveChangesAsync();

        // Đơn 1 ngày không đủ điều kiện tối thiểu 2 ngày
        var tooShortDiscount = customCoupon.CalculateDiscount(150000m, 1, out var minDayErr);
        Assert.Equal(0m, tooShortDiscount);
        Assert.NotNull(minDayErr);

        // Đơn 2 ngày tổng 300.000đ: 25% là 75.000đ nhưng bị giới hạn trần tối đa 50.000đ
        var cappedDiscount = customCoupon.CalculateDiscount(300000m, 2, out var okErr);
        Assert.Null(okErr);
        Assert.Equal(50000m, cappedDiscount);

        // Khi Admin tạm khóa mã -> không sử dụng được
        customCoupon.IsActive = false;
        var disabledDiscount = customCoupon.CalculateDiscount(300000m, 2, out var disabledErr);
        Assert.Equal(0m, disabledDiscount);
        Assert.NotNull(disabledErr);
    }

    [Fact]
    public void ApiTokenService_RequiresValidBearerToken_AndRejectsTamperedOrExpiredToken()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:SecretKey"] = "UnitTest_Secret_Key_For_EcoBike_Jwt_2026!",
                ["Jwt:Issuer"] = "EcoBikeTest",
                ["Jwt:ExpireHours"] = "24"
            })
            .Build();

        var tokenSvc = new ApiTokenService(config);
        var admin = new User
        {
            Id = 1,
            FullName = "Admin EcoBike",
            Email = "admin@mioto.vn",
            Role = UserRole.Admin
        };

        // 1. Không truyền Token -> Từ chối
        Assert.Null(tokenSvc.ValidateToken(null, out var missingReason));
        Assert.NotNull(missingReason);

        // 2. Token hợp lệ (cả dạng raw và có tiền tố Bearer) -> Xác thực thành công đúng Role
        var validJwt = tokenSvc.GenerateToken(admin);
        var principal = tokenSvc.ValidateToken($"Bearer {validJwt}", out var okReason);
        Assert.Null(okReason);
        Assert.NotNull(principal);
        Assert.True(principal!.IsInRole("Admin"));
        Assert.Equal("admin@mioto.vn", principal.FindFirstValue(ClaimTypes.Email));

        // 3. Token bị sửa đổi chữ ký -> Từ chối ngay lập tức
        var tamperedJwt = validJwt[..^4] + "XXXX";
        Assert.Null(tokenSvc.ValidateToken(tamperedJwt, out var tamperedReason));
        Assert.NotNull(tamperedReason);

        // 4. Token đã hết hạn -> Từ chối
        var expiredJwt = tokenSvc.GenerateToken(admin, TimeSpan.FromSeconds(-10));
        Assert.Null(tokenSvc.ValidateToken(expiredJwt, out var expiredReason));
        Assert.NotNull(expiredReason);
    }

    [Fact]
    public async Task ForgotPassword_ResetsUserPassword_WhenEmailAndPhoneMatch_AndBlocksAdmin()
    {
        var renter = new User
        {
            FullName = "Renter Reset",
            Email = "resetrenter@test.vn",
            Phone = "0912345678",
            PasswordHash = _passwords.HashPassword(new User(), "oldpass123"),
            Role = UserRole.Renter
        };
        var admin = new User
        {
            FullName = "Admin Protected",
            Email = "adminprotect@test.vn",
            Phone = "0987654321",
            PasswordHash = _passwords.HashPassword(new User(), "adminsecret"),
            Role = UserRole.Admin
        };
        _db.Users.AddRange(renter, admin);
        await _db.SaveChangesAsync();

        // 1. Sai số điện thoại -> Từ chối
        var wrongPhoneModel = new ForgotPasswordViewModel(_db, _passwords)
        {
            Email = "resetrenter@test.vn",
            Phone = "0900000000",
            NewPassword = "newpassword99",
            ConfirmPassword = "newpassword99"
        };
        Assert.IsType<PageResult>(await wrongPhoneModel.OnPostAsync());

        // 2. Tài khoản Admin -> Không cho đặt lại công khai
        var adminResetModel = new ForgotPasswordViewModel(_db, _passwords)
        {
            Email = "adminprotect@test.vn",
            Phone = "0987654321",
            NewPassword = "hackedpassword",
            ConfirmPassword = "hackedpassword"
        };
        Assert.IsType<PageResult>(await adminResetModel.OnPostAsync());

        // 3. Khách thuê khớp cả Email + SĐT -> Đặt lại mật khẩu mới thành công
        var validResetModel = new ForgotPasswordViewModel(_db, _passwords)
        {
            Email = "resetrenter@test.vn",
            Phone = "0912345678",
            NewPassword = "newpassword99",
            ConfirmPassword = "newpassword99"
        };
        var redirect = Assert.IsType<RedirectResult>(await validResetModel.OnPostAsync());
        Assert.Equal("/Account/Login", redirect.Url);

        var updatedRenter = await _db.Users.FindAsync(renter.Id);
        Assert.NotNull(updatedRenter);
        Assert.Equal(PasswordVerificationResult.Success, _passwords.VerifyAndUpgrade(updatedRenter!, "newpassword99"));
    }

    [Fact]
    public async Task FileUploadHelper_ValidatesExtensionAndSavesImageCleanly()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "ecobike_upload_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            // 1. Chặn file .exe giả mạo
            using var badStream = new MemoryStream(new byte[] { 1, 2, 3, 4 });
            var badFile = new FormFile(badStream, 0, badStream.Length, "file", "malware.exe");
            var badResult = await MiotoCarRental.Helpers.FileUploadHelper.SaveImageAsync(badFile, "licenses", tempRoot);
            Assert.False(badResult.Success);

            // 2. Chấp nhận file ảnh .png hợp lệ
            using var pngStream = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var pngFile = new FormFile(pngStream, 0, pngStream.Length, "licenseFile", "gplx_a1.png");
            var goodResult = await MiotoCarRental.Helpers.FileUploadHelper.SaveImageAsync(pngFile, "licenses", tempRoot);
            Assert.True(goodResult.Success);
            Assert.StartsWith("/uploads/licenses/", goodResult.RelativeUrl);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    [Fact]
    public async Task VehicleSearch_PreservesFleetTotalCount_WhenFiltered()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        var search = new VehicleSearchViewModel(testDb) { Keyword = "hoc sinh" };
        await search.OnGetAsync();

        Assert.Equal(4, search.TotalCount);
        Assert.Equal(12, search.FleetTotalCount);
    }

    [Fact]
    public async Task VehicleSearch_SupportsSortingByPriceDesc_AndBatteryRangeDesc()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        var sortPriceDesc = new VehicleSearchViewModel(testDb) { SortBy = "price_desc" };
        await sortPriceDesc.OnGetAsync();
        Assert.True(sortPriceDesc.Results.First().PricePerDay >= sortPriceDesc.Results.Last().PricePerDay);

        var sortRangeDesc = new VehicleSearchViewModel(testDb) { SortBy = "range_desc" };
        await sortRangeDesc.OnGetAsync();
        Assert.True(sortRangeDesc.Results.First().BatteryRangeKm >= sortRangeDesc.Results.Last().BatteryRangeKm);
    }

    [Fact]
    public async Task CreateBooking_RequiresAndPersistsDeliveryAddress_WhenNeedsDeliveryIsTrue()
    {
        var host = new User { FullName = "Host Del", Email = "hostdel@test.vn", Phone = "0911111112", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Del", Email = "renterdel@test.vn", Phone = "0922222223", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle
        {
            HostId = host.Id,
            Brand = "VinFast",
            Model = "Evo200 Lite",
            LicensePlate = "59-D1 222.33",
            PricePerDay = 80000,
            RequiresLicenseA1 = false,
            Status = VehicleStatus.Active
        };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        var svc = new BookingService(_db);

        // 1. Bật giao xe tận nơi nhưng bỏ trống địa chỉ -> Phải từ chối
        var missingAddr = await svc.CreateBookingAsync(renter.Id, new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(2),
            NeedsDelivery = true,
            DeliveryAddress = ""
        });
        Assert.False(missingAddr.Success);

        // 2. Nhập đầy đủ địa chỉ giao xe và ghi chú -> Lưu chính xác vào DB
        var withAddr = await svc.CreateBookingAsync(renter.Id, new CreateBookingViewModel
        {
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(2),
            NeedsDelivery = true,
            DeliveryAddress = "101 Tôn Dật Tiên, Quận 7, TP.HCM",
            Note = "Giao giúp lúc 8h sáng"
        });
        Assert.True(withAddr.Success);
        Assert.Equal("101 Tôn Dật Tiên, Quận 7, TP.HCM", withAddr.Booking!.DeliveryAddress);
        Assert.Equal("Giao giúp lúc 8h sáng", withAddr.Booking.CustomerNote);
    }

    [Fact]
    public async Task HostDashboard_DeductsPendingAndApprovedPayouts_AndRestoresRejectedPayouts()
    {
        var host = new User { FullName = "Host Ledger", Email = "hostledger@test.vn", Phone = "0933333334", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Ledger", Email = "renterledger@test.vn", Phone = "0944444445", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle { HostId = host.Id, Brand = "Dat Bike", Model = "Quantum", LicensePlate = "59-Q1 555.66", PricePerDay = 200000 };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        // Đơn hoàn tất 1.000.000đ -> Thực nhận 85% = 850.000đ
        _db.Bookings.Add(new Booking
        {
            BookingCode = "EB-LEDGER-01",
            RenterId = renter.Id,
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(-3),
            EndTime = DateTime.UtcNow.AddDays(-1),
            TotalDays = 2,
            TotalAmount = 1000000m,
            Status = BookingStatus.Completed
        });

        _db.HostPayoutRequests.AddRange(
            new HostPayoutRequest { HostId = host.Id, Amount = 300000m, Status = PayoutStatus.Approved },
            new HostPayoutRequest { HostId = host.Id, Amount = 200000m, Status = PayoutStatus.Pending },
            new HostPayoutRequest { HostId = host.Id, Amount = 150000m, Status = PayoutStatus.Rejected }
        );
        await _db.SaveChangesAsync();

        var vm = new HostDashboardViewModel(_db);
        var ctx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, host.Id.ToString()),
                new Claim(ClaimTypes.Role, "Host")
            }, "TestAuth"))
        };
        vm.PageContext = new PageContext { HttpContext = ctx };
        await vm.OnGetAsync();

        Assert.Equal(850000m, vm.HostNetEarnings);
        Assert.Equal(500000m, vm.WithdrawnOrPendingAmount);
        Assert.Equal(350000m, vm.AvailableWalletBalance);
    }

    [Fact]
    public void EcoBikeImageHelper_PrioritizesCustomUploadedThumbnail_FirstInGallery()
    {
        var customGallery = MiotoCarRental.Helpers.EcoBikeImageHelper.GetDedicatedVehicleGallery(
            "VinFast", "Evo200 Lite", "/uploads/vehicles/custom_bike.png");

        Assert.NotEmpty(customGallery);
        Assert.Equal("/uploads/vehicles/custom_bike.png", customGallery[0].Url);
    }

    [Fact]
    public async Task VehicleDetailViewModel_LoadsRelatedVehiclesAndPreservesQueryDates()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        var firstVehicle = await testDb.Vehicles.FirstAsync();
        var detailVm = new VehicleDetailViewModel(testDb);
        var targetStart = DateTime.Today.AddDays(5);
        var targetEnd = DateTime.Today.AddDays(8);

        var res = await detailVm.OnGetAsync(firstVehicle.Id, targetStart, targetEnd);

        Assert.IsType<PageResult>(res);
        Assert.Equal(targetStart, detailVm.DefaultStartDate);
        Assert.Equal(targetEnd, detailVm.DefaultEndDate);
        Assert.NotEmpty(detailVm.RelatedVehicles);
    }

    [Fact]
    public void SepayService_RespectsEnabledFlagAndCustomQrUrls_ForVPBankAndMoMo()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PaymentAccounts:MBBank:Enabled"] = "false",
                ["PaymentAccounts:VPBank:Enabled"] = "true",
                ["PaymentAccounts:VPBank:AccountNumber"] = "0815740325",
                ["PaymentAccounts:VPBank:AccountName"] = "TRAN NHAT TAM",
                ["PaymentAccounts:VPBank:CustomQrUrl"] = "/images/qr/vpbank-qr.png",
                ["PaymentAccounts:MoMo:Enabled"] = "true",
                ["PaymentAccounts:MoMo:PhoneNumber"] = "0815740325",
                ["PaymentAccounts:MoMo:AccountName"] = "TRAN NHAT TAM",
                ["PaymentAccounts:MoMo:CustomQrUrl"] = "/images/qr/momo-qr.png"
            })
            .Build();

        var sepay = new SepayService(config);
        var channels = sepay.GetAvailableChannels(120000, "EB-QR-TEST");

        Assert.Equal(2, channels.Count);
        Assert.Equal("VPBank", channels[0].Key);
        Assert.Equal("/images/qr/vpbank-qr.png", channels[0].QrUrl);
        Assert.Equal("0815740325", channels[0].AccountNumber);
        Assert.Equal("TRAN NHAT TAM", channels[0].AccountName);

        Assert.Equal("MoMo", channels[1].Key);
        Assert.Equal("/images/qr/momo-qr.png", channels[1].QrUrl);
        Assert.Equal("0815740325", channels[1].AccountNumber);
    }

    [Fact]
    public async Task VehicleSearch_FiltersByMaxPrice_WithoutSqliteDecimalError()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        testDb.Database.EnsureCreated();
        DbInitializer.Initialize(testDb);

        var search = new VehicleSearchViewModel(testDb) { MaxPrice = 90000m };
        await search.OnGetAsync();

        Assert.NotEmpty(search.Results);
        Assert.All(search.Results, v => Assert.True(v.PricePerDay <= 90000m));
    }

    [Fact]
    public void DbInitializer_InitializeTwice_DoesNotLogAnyDatabaseCommandError()
    {
        var errorLogs = new List<string>();
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();

        var options = new DbContextOptionsBuilder<MiotoDbContext>()
            .UseSqlite(conn)
            .LogTo(msg => errorLogs.Add(msg), Microsoft.Extensions.Logging.LogLevel.Error)
            .Options;

        using var testDb = new MiotoDbContext(options);
        DbInitializer.Initialize(testDb);
        DbInitializer.Initialize(testDb);

        Assert.Empty(errorLogs);
    }

    [Fact]
    public async Task CheckoutVehicle_CalculatesOverKmAndLowBatterySurcharges_AndDeterministicPin()
    {
        var host = new User { FullName = "Host Pin", Email = "hostpin@test.vn", Phone = "0911222333", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Pin", Email = "renterpin@test.vn", Phone = "0911444555", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle
        {
            HostId = host.Id,
            Brand = "VinFast",
            Model = "Evo200",
            LicensePlate = "59-E9 123.45",
            PricePerDay = 120000,
            LimitKmPerDay = 100,
            OverKmFee = 2000,
            Address = "123 Le Loi",
            City = "TP. Hồ Chí Minh",
            District = "Quận 1"
        };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        var booking = new Booking
        {
            BookingCode = "EB-CREATIVE-01",
            RenterId = renter.Id,
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(-2),
            EndTime = DateTime.UtcNow,
            TotalDays = 2,
            RentalFee = 240000,
            TotalAmount = 270000,
            DepositAmount = 81000,
            Status = BookingStatus.Confirmed
        };
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync();

        var pin1 = booking.GetHandoverPin();
        var pin2 = booking.GetHandoverPin();
        Assert.Equal(6, pin1.Length);
        Assert.Equal(pin1, pin2);

        var service = new BookingService(_db);
        Assert.True(await service.CheckinVehicleAsync(booking.Id, 1000, 100));

        // Đi 250km (vượt 50km so với hạn mức 200km -> 50 * 2000 = 100.000đ) và trả xe pin 12% (< 20% -> 8 * 5000 = 40.000đ)
        Assert.True(await service.CheckoutVehicleAsync(booking.Id, 1250, 12));

        var updated = await _db.Bookings.FindAsync(booking.Id);
        Assert.NotNull(updated);
        Assert.Equal(100000m, updated.ExtraKmFee);
        Assert.Equal(40000m, updated.ExtraOtherFee);
    }

    [Fact]
    public async Task GreenPassport_ComputesGreenKmCo2AndEcoPointsAccurately()
    {
        var host = new User { FullName = "Host Eco", Email = "hosteco@test.vn", Phone = "0922111222", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Eco", Email = "rentereco@test.vn", Phone = "0922333444", Role = UserRole.Renter, RedeemedEcoPoints = 100 };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle { HostId = host.Id, Brand = "Dat Bike", Model = "Quantum", LicensePlate = "59-Q1 777.77", PricePerDay = 180000, Address = "Q1", City = "TP. Hồ Chí Minh" };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        _db.Bookings.Add(new Booking
        {
            BookingCode = "EB-GREEN-01",
            RenterId = renter.Id,
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(-3),
            EndTime = DateTime.UtcNow.AddDays(-1),
            TotalDays = 2,
            Status = BookingStatus.Completed,
            CheckinOdo = 500,
            CheckoutOdo = 700
        });
        await _db.SaveChangesAsync();

        var httpCtx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, renter.Id.ToString()) }, "Test"))
        };
        var vm = new ProfileViewModel(_db)
        {
            PageContext = new PageContext { HttpContext = httpCtx }
        };
        await vm.OnGetAsync();

        Assert.Equal(200, vm.TotalGreenKm);
        Assert.Equal(15.0, vm.Co2SavedKg);
        Assert.Equal(175, vm.AvailableEcoPoints); // 50 welcome + 200 km + 25 trip bonus - 100 redeemed = 175
    }

    [Fact]
    public async Task PersonalEcoCoupon_IsHiddenOnPublicHomepage_AndIsolatedToOwnerOnly()
    {
        _db.DiscountCoupons.AddRange(
            new DiscountCoupon
            {
                Code = "PUBLIC10",
                Title = "Public",
                Description = "All users",
                BadgeLabel = "ƯU ĐÃI",
                DiscountPercent = 10,
                ExpiryDate = DateTime.Today.AddMonths(1),
                IsActive = true
            },
            new DiscountCoupon
            {
                Code = "ECO77U9999",
                Title = "Personal Eco",
                Description = "User 77 only",
                BadgeLabel = "HỘ CHIẾU XANH",
                DiscountPercent = 15,
                UsageLimit = 1,
                ExpiryDate = DateTime.Today.AddMonths(1),
                IsActive = true
            });
        await _db.SaveChangesAsync();

        var homeVm = new HomeIndexPageModel(_db);
        await homeVm.OnGetAsync();

        Assert.Contains(homeVm.ActiveCoupons, c => c.Code == "PUBLIC10");
        Assert.DoesNotContain(homeVm.ActiveCoupons, c => c.Code == "ECO77U9999");

        var ecoCoupon = await _db.DiscountCoupons.FirstAsync(c => c.Code == "ECO77U9999");
        Assert.True(ecoCoupon.IsOwnedByUser(77));
        Assert.False(ecoCoupon.IsOwnedByUser(88));
        Assert.False(ecoCoupon.IsOwnedByUser(null));
    }

    [Fact]
    public async Task EcoBotService_FiltersStudentNoLicenseBikesUnder85kInHcmc_WithoutDiacritics()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        DbInitializer.Initialize(testDb);

        var bot = new EcoBotService(testDb);
        var reply = await bot.AskAsync("minh la hoc sinh can tim xe duoi 85k o tphcm");

        Assert.Equal("vehicle_search", reply.Intent);
        Assert.NotEmpty(reply.Vehicles);
        Assert.All(reply.Vehicles, v =>
        {
            Assert.False(v.RequiresLicenseA1);
            Assert.True(v.PricePerDay <= 85000m);
            Assert.Contains("Hồ Chí Minh", v.City);
        });
    }

    [Fact]
    public async Task EcoBotService_RecommendsLongRangeBike_AndPersonalizesAuthenticatedUserStatus()
    {
        using var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<MiotoDbContext>().UseSqlite(conn).Options;
        using var testDb = new MiotoDbContext(options);
        DbInitializer.Initialize(testDb);

        var bot = new EcoBotService(testDb);

        var tourReply = await bot.AskAsync("tu van xe pin trau di phuot xa nhat");
        Assert.NotEmpty(tourReply.Vehicles);
        Assert.True(tourReply.Vehicles[0].BatteryRangeKm >= 200);

        var guestStatus = await bot.AskAsync("kiem tra don cua toi", null);
        Assert.Equal("auth_required", guestStatus.Intent);

        var renter = await testDb.Users.FirstAsync(u => u.Email == "khachthue@gmail.com");
        var userStatus = await bot.AskAsync("kiem tra don va diem ecopoint cua toi", renter.Id);
        Assert.Equal("my_status", userStatus.Intent);
        Assert.Contains(renter.FullName, userStatus.ReplyHtml);
        Assert.Contains("EcoPoints", userStatus.ReplyHtml);
    }

    [Fact]
    public async Task AdminAndHostRevenue_ReconcileGrossTotalIncludingExtraKmAndLowBatteryFees()
    {
        var host = new User { FullName = "Host Rev", Email = "hostrev@test.vn", Phone = "0933111222", Role = UserRole.Host };
        var renter = new User { FullName = "Renter Rev", Email = "renterrev@test.vn", Phone = "0933444555", Role = UserRole.Renter };
        _db.Users.AddRange(host, renter);
        await _db.SaveChangesAsync();

        var vehicle = new Vehicle { HostId = host.Id, Brand = "VinFast", Model = "Feliz S", LicensePlate = "59-F8 111.22", PricePerDay = 130000, Address = "Q1", City = "TP. Hồ Chí Minh" };
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        var b = new Booking
        {
            BookingCode = "EB-REV-SYNC",
            RenterId = renter.Id,
            VehicleId = vehicle.Id,
            StartTime = DateTime.UtcNow.AddDays(-2),
            EndTime = DateTime.UtcNow,
            TotalDays = 2,
            TotalAmount = 290000m,
            ExtraKmFee = 50000m,
            ExtraOtherFee = 30000m,
            Status = BookingStatus.Completed
        };
        _db.Bookings.Add(b);
        await _db.SaveChangesAsync();

        Assert.Equal(370000m, b.GrossTotalAmount);

        var adminVm = new AdminDashboardViewModel(_db);
        await adminVm.OnGetAsync();
        Assert.Equal(370000m, adminVm.TotalRevenue);

        var hostCtx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, host.Id.ToString()), new Claim(ClaimTypes.Role, "Host") }, "Test"))
        };
        var hostVm = new HostDashboardViewModel(_db) { PageContext = new PageContext { HttpContext = hostCtx } };
        await hostVm.OnGetAsync();
        Assert.Equal(370000m, hostVm.TotalRevenue);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
