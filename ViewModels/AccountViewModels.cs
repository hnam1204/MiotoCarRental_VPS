using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiotoCarRental.Data;
using MiotoCarRental.Endpoints;
using MiotoCarRental.Models.Entities;
using MiotoCarRental.Services;

namespace MiotoCarRental.ViewModels
{
    [IgnoreAntiforgeryToken]
    public class LoginViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;
        private readonly PasswordService? _passwordService;

        public LoginViewModel() { }

        [ActivatorUtilitiesConstructor]
        public LoginViewModel(MiotoDbContext context, PasswordService? passwordService = null)
        {
            _context = context;
            _passwordService = passwordService;
        }

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Mật khẩu")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [BindProperty]
        public bool RememberMe { get; set; } = true;

        [BindProperty(SupportsGet = true)]
        public string? ReturnUrl { get; set; }

        public IActionResult OnGet(string? returnUrl = null)
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                return Redirect("/");
            }
            ReturnUrl = returnUrl;
            ViewData["ReturnUrl"] = returnUrl;
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid || _context == null)
            {
                return Page();
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == Email.ToLower().Trim());
            bool passwordValid = false;

            if (user != null)
            {
                if (_passwordService != null)
                {
                    var verifyResult = _passwordService.VerifyAndUpgrade(user, Password);
                    if (verifyResult != Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
                    {
                        passwordValid = true;
                        if (verifyResult == Microsoft.AspNetCore.Identity.PasswordVerificationResult.SuccessRehashNeeded)
                        {
                            await _context.SaveChangesAsync();
                        }
                    }
                }
                else
                {
                    passwordValid = (user.PasswordHash == Password || user.PasswordHash == $"{Password}_hash_123" || user.PasswordHash == $"{Password.ToLower()}123");
                }
            }

            if (!passwordValid || user == null)
            {
                ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không chính xác.");
                return Page();
            }

            if (HttpContext != null)
            {
                await EcoBikeEndpoints.SignInUserAsync(HttpContext, user, RememberMe);
            }

            if (TempData != null)
            {
                TempData["SuccessMessage"] = $"Đăng nhập thành công! Chào mừng {user.FullName}.";
            }

            if (!string.IsNullOrEmpty(ReturnUrl) && Url != null && Url.IsLocalUrl(ReturnUrl))
            {
                return Redirect(ReturnUrl);
            }

            if (user.Role == UserRole.Admin) return Redirect("/Admin");
            if (user.Role == UserRole.Host) return Redirect("/Host");
            return Redirect("/");
        }
    }

    [IgnoreAntiforgeryToken]
    public class RegisterViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;
        private readonly PasswordService? _passwordService;

        public RegisterViewModel() { }

        [ActivatorUtilitiesConstructor]
        public RegisterViewModel(MiotoDbContext context, PasswordService? passwordService = null)
        {
            _context = context;
            _passwordService = passwordService;
        }

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Tên tài khoản")]
        [StringLength(100, ErrorMessage = "Tên tài khoản tối đa 100 ký tự")]
        public string FullName { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Số điện thoại")]
        [RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại phải bắt đầu bằng số 0 và có 10 chữ số")]
        public string Phone { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng chọn vai trò")]
        public UserRole Role { get; set; } = UserRole.Renter;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Mật khẩu")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng xác nhận Mật khẩu")]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Mật khẩu xác nhận không trùng khớp")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public IActionResult OnGet()
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                return Redirect("/");
            }
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (Role == UserRole.Admin)
            {
                ModelState.AddModelError("Role", "Không thể đăng ký tài khoản với quyền Quản trị viên.");
                return Page();
            }

            if (!ModelState.IsValid || _context == null)
            {
                return Page();
            }

            if (await _context.Users.AnyAsync(u => u.Email.ToLower() == Email.ToLower().Trim()))
            {
                ModelState.AddModelError("Email", "Email này đã được sử dụng trên hệ thống.");
                return Page();
            }

            if (await _context.Users.AnyAsync(u => u.Phone == Phone.Trim()))
            {
                ModelState.AddModelError("Phone", "Số điện thoại này đã được đăng ký.");
                return Page();
            }

            var newUser = new User
            {
                FullName = FullName.Trim(),
                Email = Email.ToLower().Trim(),
                Phone = Phone.Trim(),
                PasswordHash = Password,
                Role = Role,
                AvatarUrl = "https://images.unsplash.com/photo-1535713875002-d1d0cf377fde?w=100",
                DriverLicenseStatus = DriverLicenseStatus.Approved,
                DriverLicenseNo = "GPLX-" + Random.Shared.Next(10000000, 99999999).ToString(),
                CreatedAt = DateTime.UtcNow
            };

            if (_passwordService != null)
            {
                newUser.PasswordHash = _passwordService.HashPassword(newUser, Password);
            }

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            if (HttpContext != null)
            {
                await EcoBikeEndpoints.SignInUserAsync(HttpContext, newUser, true);
            }

            if (TempData != null)
            {
                TempData["SuccessMessage"] = "Đăng ký tài khoản thành công! Bạn đã được tự động đăng nhập.";
            }
            return Redirect("/");
        }
    }

    [Authorize]
    [IgnoreAntiforgeryToken]
    public class ProfileViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;

        public ProfileViewModel() { }

        [ActivatorUtilitiesConstructor]
        public ProfileViewModel(MiotoDbContext context)
        {
            _context = context;
        }

        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public UserRole Role { get; set; }
        public string? DriverLicenseNo { get; set; }
        public string? DriverLicenseImage { get; set; }
        public DriverLicenseStatus DriverLicenseStatus { get; set; }
        public string? RejectionReason { get; set; }

        // Hộ chiếu Xanh (ESG Gamification & EcoPoints)
        public int CompletedGreenTrips { get; set; }
        public int TotalGreenKm { get; set; }
        public double Co2SavedKg { get; set; }
        public int EquivalentTrees { get; set; }
        public decimal FuelMoneySaved { get; set; }
        public int EarnedEcoPoints { get; set; }
        public int RedeemedEcoPoints { get; set; }
        public int AvailableEcoPoints { get; set; }
        public string GreenRankTitle { get; set; } = "Mầm Xanh Đô Thị";
        public List<DiscountCoupon> RedeemedPersonalCoupons { get; set; } = new();

        public async Task<IActionResult> OnGetAsync()
        {
            if (_context == null) return Redirect("/Account/Login");

            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out int userId)) return Redirect("/Account/Login");

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            Id = user.Id;
            FullName = user.FullName;
            Email = user.Email;
            Phone = user.Phone;
            AvatarUrl = user.AvatarUrl;
            Role = user.Role;
            DriverLicenseNo = user.DriverLicenseNo;
            DriverLicenseImage = user.DriverLicenseImage;
            DriverLicenseStatus = user.DriverLicenseStatus;
            RejectionReason = user.RejectionReason;

            var completedBookings = await _context.Bookings
                .Where(b => b.RenterId == userId && b.Status == BookingStatus.Completed)
                .ToListAsync();

            CompletedGreenTrips = completedBookings.Count;
            TotalGreenKm = completedBookings.Sum(b =>
                (b.CheckoutOdo.HasValue && b.CheckinOdo.HasValue && b.CheckoutOdo.Value > b.CheckinOdo.Value)
                    ? (b.CheckoutOdo.Value - b.CheckinOdo.Value)
                    : Math.Max(40, b.TotalDays * 45));

            Co2SavedKg = Math.Round(TotalGreenKm * 0.075, 2);
            EquivalentTrees = Math.Max(0, (int)Math.Ceiling(Co2SavedKg / 5.0));
            FuelMoneySaved = TotalGreenKm * 428m;
            EarnedEcoPoints = 50 + TotalGreenKm + (CompletedGreenTrips * 25);
            RedeemedEcoPoints = user.RedeemedEcoPoints;
            AvailableEcoPoints = Math.Max(0, EarnedEcoPoints - RedeemedEcoPoints);

            GreenRankTitle = TotalGreenKm >= 500
                ? "Chiến Binh Net-Zero 🌏"
                : (TotalGreenKm >= 150 ? "Đại Sứ Giao Thông Xanh 🌿" : "Công Dân Mầm Xanh 🌱");

            var prefix = $"ECO{userId}U";
            RedeemedPersonalCoupons = await _context.DiscountCoupons
                .Where(c => c.Code.StartsWith(prefix) && c.IsActive && c.UsedCount < c.UsageLimit)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            return Page();
        }
    }

    [IgnoreAntiforgeryToken]
    public class ForgotPasswordViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;
        private readonly PasswordService? _passwordService;

        public ForgotPasswordViewModel() { }

        [ActivatorUtilitiesConstructor]
        public ForgotPasswordViewModel(MiotoDbContext context, PasswordService? passwordService = null)
        {
            _context = context;
            _passwordService = passwordService;
        }

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Email đã đăng ký")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Số điện thoại đã đăng ký để xác minh")]
        [RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại gồm 10 chữ số bắt đầu bằng số 0")]
        public string Phone { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng nhập Mật khẩu mới")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu mới tối thiểu 6 ký tự")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [BindProperty]
        [Required(ErrorMessage = "Vui lòng xác nhận Mật khẩu mới")]
        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Mật khẩu xác nhận không trùng khớp")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public IActionResult OnGet()
        {
            if (User?.Identity?.IsAuthenticated == true)
            {
                return Redirect("/Account/Profile");
            }
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid || _context == null)
            {
                return Page();
            }

            var cleanEmail = Email.Trim().ToLowerInvariant();
            var cleanPhone = Phone.Trim();

            var user = await _context.Users.FirstOrDefaultAsync(u =>
                u.Email.ToLower() == cleanEmail && u.Phone == cleanPhone);

            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Thông tin Email và Số điện thoại không khớp với bất kỳ tài khoản nào.");
                return Page();
            }

            if (user.Role == UserRole.Admin)
            {
                ModelState.AddModelError(string.Empty, "Tài khoản Quản trị viên không được phép đặt lại mật khẩu công khai. Vui lòng liên hệ quản trị hệ thống.");
                return Page();
            }

            user.PasswordHash = _passwordService != null
                ? _passwordService.HashPassword(user, NewPassword)
                : NewPassword;

            await _context.SaveChangesAsync();

            if (TempData != null)
            {
                TempData["SuccessMessage"] = "Đặt lại mật khẩu thành công! Vui lòng đăng nhập bằng mật khẩu mới.";
            }

            return Redirect("/Account/Login");
        }
    }
}
