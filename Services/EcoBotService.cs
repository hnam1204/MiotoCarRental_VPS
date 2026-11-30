using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiotoCarRental.Data;
using MiotoCarRental.Helpers;
using MiotoCarRental.Models.Entities;

namespace MiotoCarRental.Services
{
    public class EcoBotQuestionDto
    {
        public string Message { get; set; } = string.Empty;
    }

    public class EcoBotVehicleCardDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string District { get; set; } = string.Empty;
        public int BatteryRangeKm { get; set; }
        public int MaxSpeedKmH { get; set; }
        public bool RequiresLicenseA1 { get; set; }
        public decimal PricePerDay { get; set; }
        public string ThumbnailUrl { get; set; } = string.Empty;
        public string HighlightTag { get; set; } = string.Empty;
    }

    public class EcoBotCouponCardDto
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int DiscountPercent { get; set; }
        public decimal MaxDiscountAmount { get; set; }
        public int MinRentalDays { get; set; }
        public bool IsPersonal { get; set; }
    }

    public class EcoBotActionLinkDto
    {
        public string Label { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Icon { get; set; } = "bi-arrow-right-circle";
    }

    public class EcoBotReplyDto
    {
        public string Intent { get; set; } = "general";
        public string ReplyHtml { get; set; } = string.Empty;
        public List<EcoBotVehicleCardDto> Vehicles { get; set; } = new();
        public List<EcoBotCouponCardDto> Coupons { get; set; } = new();
        public List<EcoBotActionLinkDto> Actions { get; set; } = new();
        public List<string> SuggestedFollowUps { get; set; } = new();
    }

    public interface IEcoBotService
    {
        Task<EcoBotReplyDto> AskAsync(string rawMessage, int? currentUserId = null);
    }

    public class EcoBotService : IEcoBotService
    {
        private readonly MiotoDbContext _db;

        public EcoBotService(MiotoDbContext db)
        {
            _db = db;
        }

        public async Task<EcoBotReplyDto> AskAsync(string rawMessage, int? currentUserId = null)
        {
            var cleanRaw = (rawMessage ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanRaw))
            {
                return BuildWelcomeReply(null);
            }

            User? currentUser = null;
            if (currentUserId.HasValue && currentUserId.Value > 0)
            {
                currentUser = await _db.Users.FindAsync(currentUserId.Value);
            }

            var norm = VietnameseSearchHelper.Normalize(cleanRaw);

            // 1. KIỂM TRA ĐƠN THUÊ CÁ NHÂN / ECOPOINTS / HỘ CHIẾU XANH / BẰNG LÁI CỦA TÔI
            if (ContainsAny(norm, "don cua toi", "chuyen cua toi", "kiem tra don", "lich su thue", "ecopoint", "diem xanh", "ho chieu xanh", "ma pin nhan xe", "bang lai cua toi", "trang thai gplx"))
            {
                return await BuildPersonalStatusReplyAsync(currentUser);
            }

            // 2. KHUYẾN MÃI / VOUCHER / MÃ GIẢM GIÁ
            if (ContainsAny(norm, "ma giam", "giam gia", "voucher", "coupon", "khuyen mai", "uu dai", "code giam"))
            {
                return await BuildCouponsReplyAsync(currentUser);
            }

            // 3. TRẠM SẠC / ĐỔI PIN / HẾT PIN GIỮA ĐƯỜNG / CỨU HỘ SOS
            if (ContainsAny(norm, "tram sac", "het pin", "sac o dau", "cuu ho", "sos", "hong xe", "thung lop", "su co", "tu doi pin")
                && !ContainsAny(norm, "co xe nao", "tim xe", "thue xe", "gia duoi"))
            {
                return BuildStationAndRescueReply();
            }

            // 4. THỦ TỤC GIẤY TỜ / ĐẶT CỌC / THANH TOÁN QR VPBANK - MOMO / PHỤ PHÍ / HỦY ĐƠN
            if (ContainsAny(norm, "thu tuc", "giay to", "can giay", "the chap", "cccd", "dat coc", "thanh toan", "chuyen khoan", "momo", "vpbank", "phu phi", "vuot km", "bao hiem", "huy don"))
            {
                return BuildPolicyAndPaymentReply();
            }

            // 5. ĐĂNG KÝ CHỦ XE / HỢP TÁC CHO THUÊ XE
            if (ContainsAny(norm, "lam chu xe", "tro thanh chu xe", "dang xe", "hop tac", "chia doanh thu", "hoa hong", "85%"))
            {
                return BuildBecomeHostReply();
            }

            // 6. TƯ VẤN & TÌM KIẾM XE THÔNG MINH TRỰC TIẾP TỪ CSDL SQLITE
            if (IsVehicleQuery(norm))
            {
                return await BuildSmartVehicleSearchReplyAsync(norm, cleanRaw, currentUser);
            }

            // 7. CHÀO HỎI HOẶC CÂU HỎI CHUNG -> TRỢ LÝ HƯỚNG DẪN ĐẦY ĐỦ
            if (ContainsAny(norm, "xin chao", "chao bot", "hello", "hi", "alo", "giup minh", "tu van", "ecobot", "ban lam duoc gi"))
            {
                return BuildWelcomeReply(currentUser);
            }

            // Fallback: Thử khớp thông minh trên toàn bộ đội xe trước khi trả lời tổng quát
            var fallbackSearch = await BuildSmartVehicleSearchReplyAsync(norm, cleanRaw, currentUser, isFallbackAttempt: true);
            if (fallbackSearch.Vehicles.Count > 0)
            {
                return fallbackSearch;
            }

            return BuildWelcomeReply(currentUser);
        }

        private static string SafeHtml(string? input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return input
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&#39;");
        }

        private static bool ContainsAny(string normText, params string[] phrases)
        {
            foreach (var p in phrases)
            {
                if (normText.Contains(p, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool IsVehicleQuery(string norm)
        {
            if (ContainsAny(norm,
                "xe", "thue", "hoc sinh", "sinh vien", "mien bang", "mien a1", "chua co bang", "khong bang",
                "phuot", "duong dai", "pin trau", "pin khung", "di xa", "doi pin", "vinfast", "evo", "feliz",
                "theon", "klara", "dat bike", "datbike", "quantum", "weaver", "selex", "camel", "yadea",
                "ocean", "voltguard", "pega", "aura", "tphcm", "hcm", "sai gon", "ha noi", "da nang",
                "re nhat", "gia re", "duoi "))
            {
                return true;
            }

            return Regex.IsMatch(norm, @"\b\d{2,3}\s*(k|km|ngan|nghin)\b");
        }

        private async Task<EcoBotReplyDto> BuildSmartVehicleSearchReplyAsync(string norm, string rawQuery, User? user, bool isFallbackAttempt = false)
        {
            var allActive = await _db.Vehicles
                .Where(v => v.Status == VehicleStatus.Active)
                .ToListAsync();

            // 1. Trích xuất Thành phố
            string? cityFilter = null;
            if (ContainsAny(norm, "tphcm", "hcm", "ho chi minh", "sai gon", "quan 1", "thu duc", "binh thanh", "quan 7", "vung tau"))
                cityFilter = "TP. Hồ Chí Minh";
            else if (ContainsAny(norm, "ha noi", "cau giay", "thanh xuan", "hoan kiem", "hai ba trung", "tam dao"))
                cityFilter = "Hà Nội";
            else if (ContainsAny(norm, "da nang", "hai chau", "son tra", "ngu hanh son", "hoi an"))
                cityFilter = "Đà Nẵng";
            else if (Regex.IsMatch(norm, @"\b(sg)\b"))
                cityFilter = "TP. Hồ Chí Minh";
            else if (Regex.IsMatch(norm, @"\b(hn)\b"))
                cityFilter = "Hà Nội";
            else if (Regex.IsMatch(norm, @"\b(dn)\b"))
                cityFilter = "Đà Nẵng";

            // 2. Trích xuất Yêu cầu Miễn bằng lái A1 (Học sinh / Sinh viên)
            bool freeA1Only = ContainsAny(norm, "hoc sinh", "sinh vien", "mien bang", "mien a1", "chua co bang", "khong co bang", "khong bang", "khong can bang", "khong can a1", "cap 3", "duoi 50")
                              || Regex.IsMatch(norm, @"\b(hs|sv)\b");

            // 3. Trích xuất Ngân sách tối đa (vd: 80k, 85k, 120.000, 90 ngan)
            decimal? maxPrice = null;
            var priceMatchK = Regex.Match(norm, @"\b(\d{2,3})\s*(k|ngan|nghin)\b");
            if (priceMatchK.Success && int.TryParse(priceMatchK.Groups[1].Value, out int priceK))
            {
                maxPrice = priceK * 1000m;
            }
            else
            {
                var priceMatchFull = Regex.Match(norm, @"\b(\d{2,3})[.,]?000\b");
                if (priceMatchFull.Success && int.TryParse(priceMatchFull.Groups[1].Value, out int priceFull))
                {
                    maxPrice = priceFull * 1000m;
                }
            }

            // 4. Trích xuất Quãng đường Pin / Đi phượt
            int? minRangeKm = null;
            var rangeMatch = Regex.Match(norm, @"\b(\d{2,3})\s*km\b");
            if (rangeMatch.Success && int.TryParse(rangeMatch.Groups[1].Value, out int parsedKm) && parsedKm >= 60)
            {
                minRangeKm = parsedKm;
            }
            bool preferLongRange = minRangeKm.HasValue || ContainsAny(norm, "phuot", "duong dai", "pin trau", "pin khung", "di xa", "xa nhat", "vung tau", "tam dao");
            bool preferSwap = ContainsAny(norm, "doi pin", "2 phut", "cho hang");

            // 5. Trích xuất Thương hiệu / Dòng xe cụ thể
            string? brandKeyword = null;
            string[] knownModels = { "vinfast", "evo200", "evo", "feliz", "theon", "klara", "dat bike", "datbike", "quantum", "weaver", "selex", "camel", "yadea", "ocean", "voltguard", "pega", "aura" };
            foreach (var kw in knownModels)
            {
                if (norm.Contains(kw, StringComparison.Ordinal))
                {
                    brandKeyword = kw == "datbike" ? "dat bike" : kw;
                    break;
                }
            }

            var filtered = allActive.AsEnumerable();
            var appliedCriteria = new List<string>();

            if (!string.IsNullOrEmpty(cityFilter))
            {
                filtered = filtered.Where(v => VietnameseSearchHelper.MatchesText(v.City, cityFilter));
                appliedCriteria.Add($"tại <strong>{cityFilter}</strong>");
            }
            if (freeA1Only)
            {
                filtered = filtered.Where(v => !v.RequiresLicenseA1);
                appliedCriteria.Add("<strong>miễn bằng lái A1 (&lt;50km/h)</strong>");
            }
            if (maxPrice.HasValue)
            {
                filtered = filtered.Where(v => v.PricePerDay <= maxPrice.Value);
                appliedCriteria.Add($"giá từ <strong>{maxPrice.Value:N0}đ/ngày trở xuống</strong>");
            }
            if (minRangeKm.HasValue)
            {
                filtered = filtered.Where(v => v.BatteryRangeKm >= minRangeKm.Value);
                appliedCriteria.Add($"pin tối thiểu <strong>{minRangeKm.Value}km/sạc</strong>");
            }
            if (preferSwap)
            {
                filtered = filtered.Where(v => VietnameseSearchHelper.Normalize(v.BatteryType).Contains("doi") || VietnameseSearchHelper.Normalize(v.Brand).Contains("selex"));
                appliedCriteria.Add("<strong>hỗ trợ đổi pin nhanh 2 phút</strong>");
            }
            if (!string.IsNullOrEmpty(brandKeyword))
            {
                filtered = filtered.Where(v => VietnameseSearchHelper.MatchesVehicle(v, brandKeyword));
                appliedCriteria.Add($"dòng <strong>{SafeHtml(brandKeyword.ToUpperInvariant())}</strong>");
            }

            if (isFallbackAttempt && appliedCriteria.Count == 0)
            {
                var directMatches = allActive.Where(v => VietnameseSearchHelper.MatchesVehicle(v, rawQuery)).ToList();
                if (directMatches.Count == 0)
                {
                    return new EcoBotReplyDto();
                }
                filtered = directMatches;
            }

            var matchedList = (preferLongRange
                    ? filtered.OrderByDescending(v => v.BatteryRangeKm).ThenBy(v => v.PricePerDay)
                    : filtered.OrderBy(v => v.PricePerDay).ThenByDescending(v => v.BatteryRangeKm))
                .ToList();

            if (matchedList.Count == 0)
            {
                // Gợi ý phương án gần nhất trên toàn sàn
                var closest = (freeA1Only ? allActive.Where(v => !v.RequiresLicenseA1) : allActive)
                    .OrderBy(v => v.PricePerDay)
                    .Take(3)
                    .ToList();

                return new EcoBotReplyDto
                {
                    Intent = "vehicle_search_closest",
                    ReplyHtml = $"Hiện chưa có xe khớp đồng thời tất cả điều kiện ({string.Join(", ", appliedCriteria)}), nhưng EcoBot tìm được <strong>{closest.Count} mẫu xe gần nhu cầu của bạn nhất</strong> đang sẵn sàng giao ngay:",
                    Vehicles = closest.Select(MapVehicleCard).ToList(),
                    Actions = new List<EcoBotActionLinkDto>
                    {
                        new() { Label = "Mở Trợ lý tính pin chi tiết", Url = "/Planner", Icon = "bi-cpu-fill" },
                        new() { Label = "Xem tất cả đội xe", Url = "/Vehicles", Icon = "bi-scooter" }
                    },
                    SuggestedFollowUps = new List<string> { "Xe học sinh miễn bằng A1", "Mã giảm giá hôm nay", "Xe đi phượt pin trên 200km" }
                };
            }

            var topCards = matchedList.Take(3).Select(MapVehicleCard).ToList();
            string criteriaSummary = appliedCriteria.Count > 0
                ? " theo tiêu chí " + string.Join(", ", appliedCriteria)
                : " nổi bật nhất trên sàn";

            string licenseNote = (user != null && user.DriverLicenseStatus != DriverLicenseStatus.Approved && topCards.Any(c => c.RequiresLicenseA1))
                ? "<br/><span class='text-amber-700 font-semibold'>💡 Lưu ý: Tài khoản của bạn chưa duyệt bằng A1 nên nếu đặt xe trên 50km/h nhớ tải ảnh GPLX tại trang Hồ sơ (có quét AI OCR tự động) nhé!</span>"
                : "";

            return new EcoBotReplyDto
            {
                Intent = "vehicle_search",
                ReplyHtml = $"EcoBot tìm thấy <strong>{matchedList.Count} mẫu xe máy điện</strong>{criteriaSummary}. Dưới đây là top lựa chọn tốt nhất cho bạn:{licenseNote}",
                Vehicles = topCards,
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = $"Xem đủ {matchedList.Count} xe trên sàn", Url = !string.IsNullOrEmpty(cityFilter) ? $"/Vehicles?City={Uri.EscapeDataString(cityFilter)}" : "/Vehicles", Icon = "bi-grid-fill" },
                    new() { Label = "Tính hao hụt pin & tiền xăng", Url = "/Planner", Icon = "bi-cpu-fill" }
                },
                SuggestedFollowUps = new List<string>
                {
                    "Có mã giảm giá nào đang mở?",
                    "Thủ tục đặt cọc & nhận xe thế nào?",
                    "Bản đồ trạm sạc gần nhất"
                }
            };
        }

        private async Task<EcoBotReplyDto> BuildCouponsReplyAsync(User? user)
        {
            var allCoupons = await _db.DiscountCoupons
                .Where(c => c.IsActive && c.ExpiryDate >= DateTime.Today && (c.UsageLimit <= 0 || c.UsedCount < c.UsageLimit))
                .OrderByDescending(c => c.DiscountPercent)
                .ToListAsync();

            var usable = allCoupons
                .Where(c => c.IsOwnedByUser(user?.Id))
                .Take(4)
                .Select(c => new EcoBotCouponCardDto
                {
                    Code = c.Code,
                    Title = c.Title,
                    DiscountPercent = c.DiscountPercent,
                    MaxDiscountAmount = c.MaxDiscountAmount,
                    MinRentalDays = c.MinRentalDays,
                    IsPersonal = c.IsPersonalEcoCoupon
                })
                .ToList();

            string extraTip = user != null
                ? "Ngoài ra bạn có thể đổi điểm <strong>EcoPoints</strong> trong <em>Hộ Chiếu Xanh</em> để lấy thêm Siêu Voucher cá nhân tới <strong>-25%</strong>!"
                : "Đăng nhập và tích điểm <strong>EcoPoints</strong> sau mỗi chuyến đi để đổi thêm Voucher Xanh cá nhân tới <strong>-25%</strong> nhé!";

            return new EcoBotReplyDto
            {
                Intent = "coupons",
                ReplyHtml = $"Hiện sàn EcoBike đang có <strong>{usable.Count} mã ưu đãi khả dụng</strong> cho bạn (bấm vào mã để chép &amp; lưu thẳng vào Ví Voucher). {extraTip}",
                Coupons = usable,
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = "Chọn xe áp mã ngay", Url = "/Vehicles", Icon = "bi-ticket-perforated-fill" },
                    new() { Label = "Mở Hộ Chiếu Xanh đổi điểm", Url = "/Account/Profile#green-passport", Icon = "bi-globe-asia-australia" }
                },
                SuggestedFollowUps = new List<string> { "Xe học sinh dưới 85k", "Xe đi phượt Vũng Tàu", "Thủ tục thuê xe cần gì?" }
            };
        }

        private async Task<EcoBotReplyDto> BuildPersonalStatusReplyAsync(User? user)
        {
            if (user == null)
            {
                return new EcoBotReplyDto
                {
                    Intent = "auth_required",
                    ReplyHtml = "Bạn hiện chưa đăng nhập. Hãy đăng nhập tài khoản để EcoBot tra cứu <strong>đơn đặt xe hiện tại, Mã PIN nhận xe 6 số, trạng thái duyệt bằng A1 và số dư điểm EcoPoints</strong> giúp bạn nhé!",
                    Actions = new List<EcoBotActionLinkDto>
                    {
                        new() { Label = "Đăng nhập tài khoản", Url = "/Account/Login", Icon = "bi-box-arrow-in-right" },
                        new() { Label = "Đăng ký thành viên mới", Url = "/Account/Register", Icon = "bi-person-plus-fill" }
                    },
                    SuggestedFollowUps = new List<string> { "Xe miễn bằng lái A1", "Mã giảm giá hôm nay", "Thủ tục thuê xe" }
                };
            }

            var myBookings = await _db.Bookings
                .Include(b => b.Vehicle)
                .Where(b => b.RenterId == user.Id)
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync();

            var completed = myBookings.Where(b => b.Status == BookingStatus.Completed).ToList();
            int greenKm = completed.Sum(b =>
                (b.CheckoutOdo.HasValue && b.CheckinOdo.HasValue && b.CheckoutOdo.Value > b.CheckinOdo.Value)
                    ? (b.CheckoutOdo.Value - b.CheckinOdo.Value)
                    : Math.Max(40, b.TotalDays * 45));
            int availableEcoPoints = Math.Max(0, 50 + greenKm + (completed.Count * 25) - user.RedeemedEcoPoints);
            double co2Kg = Math.Round(greenKm * 0.075, 1);

            string gplxText = user.DriverLicenseStatus switch
            {
                DriverLicenseStatus.Approved => "✅ Đã phê duyệt hợp lệ (Thuê được mọi dòng xe)",
                DriverLicenseStatus.Pending => "⏳ Đang chờ Admin phê duyệt",
                DriverLicenseStatus.Rejected => "❌ Cần cập nhật lại ảnh GPLX",
                _ => "⚪ Chưa xác thực (Hiện thuê được dòng xe miễn A1)"
            };

            var latest = myBookings.FirstOrDefault();
            string latestTripLine = latest != null
                ? $"• <strong>Đơn gần nhất:</strong> <code>#{SafeHtml(latest.BookingCode)}</code> ({SafeHtml(latest.Vehicle?.Brand + " " + latest.Vehicle?.Model)}) — Trạng thái: <strong>{latest.Status}</strong>" +
                  (latest.Status == BookingStatus.Confirmed ? $" • Mã PIN nhận xe: <strong>{latest.GetHandoverPin()}</strong>" : "")
                : "• <strong>Đơn thuê:</strong> Bạn chưa có chuyến thuê nào, hãy đặt thử chuyến đầu tiên để nhận ưu đãi -10% nhé!";

            var actions = new List<EcoBotActionLinkDto>
            {
                new() { Label = "Mở Hồ sơ & Hộ Chiếu Xanh", Url = "/Account/Profile", Icon = "bi-person-vcard-fill" }
            };
            if (latest != null)
            {
                actions.Insert(0, new EcoBotActionLinkDto
                {
                    Label = $"Xem đơn #{latest.BookingCode}",
                    Url = $"/Bookings/Details/{latest.Id}",
                    Icon = "bi-receipt-cutoff"
                });
            }

            return new EcoBotReplyDto
            {
                Intent = "my_status",
                ReplyHtml = $"Xin chào <strong>{SafeHtml(user.FullName)}</strong>! Dữ liệu tài khoản trực tiếp của bạn:<br/>" +
                            $"• <strong>Giấy phép A1:</strong> {gplxText}<br/>" +
                            $"• <strong>Hộ Chiếu Xanh:</strong> <strong>{availableEcoPoints} EcoPoints</strong> khả dụng (Đã đi {greenKm} km xanh, giảm {co2Kg} kg CO₂)<br/>" +
                            latestTripLine,
                Actions = actions,
                SuggestedFollowUps = new List<string> { "Mã giảm giá hôm nay", "Xe học sinh miễn A1", "Bản đồ trạm sạc gần nhất" }
            };
        }

        private static EcoBotReplyDto BuildStationAndRescueReply()
        {
            return new EcoBotReplyDto
            {
                Intent = "stations_rescue",
                ReplyHtml = "⚡ <strong>Giải pháp Pin &amp; Hỗ trợ trên đường 24/7 tại EcoBike:</strong><br/>" +
                            "• <strong>Sạc tại nhà miễn phí:</strong> 100% xe bàn giao đều kèm <strong>củ sạc di động 220V</strong> sẵn trong cốp.<br/>" +
                            "• <strong>Đổi pin 90 giây &amp; Sạc nhanh:</strong> Tra cứu 11+ trạm sạc V-GREEN, Dat Bike SuperCharge &amp; tủ đổi pin Selex trên bản đồ định vị GPS.<br/>" +
                            "• <strong>Cứu hộ khẩn cấp:</strong> Nếu gặp sự cố hoặc cạn pin dưới 5%, gọi ngay tổng đài hỗ trợ <strong>1900 6868</strong> để đội kỹ thuật tiếp pin tận nơi!",
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = "Mở Bản đồ Trạm sạc & Đổi pin GPS", Url = "/Home/Stations", Icon = "bi-ev-station-fill" },
                    new() { Label = "Ước tính pin theo lộ trình", Url = "/Planner", Icon = "bi-cpu-fill" }
                },
                SuggestedFollowUps = new List<string> { "Xe đổi pin 2 phút Selex", "Xe pin 270km đi phượt", "Phụ phí trả xe hụt pin tính sao?" }
            };
        }

        private static EcoBotReplyDto BuildPolicyAndPaymentReply()
        {
            return new EcoBotReplyDto
            {
                Intent = "payment_policy",
                ReplyHtml = "📋 <strong>Quy trình Thuê xe, Thanh toán QR &amp; Chính sách minh bạch:</strong><br/>" +
                            "• <strong>Giấy tờ nhận xe:</strong> Chỉ cần <strong>CCCD gắn chip</strong>. Các xe dưới 50km/h <em>miễn hoàn toàn bằng lái A1</em>.<br/>" +
                            "• <strong>Đặt cọc giữ xe (30%):</strong> Quét mã QR chuyển khoản tự động qua <strong>VPBank (0815740325)</strong> hoặc <strong>Ví MoMo (TRAN NHAT TAM)</strong>.<br/>" +
                            "• <strong>Nhận &amp; trả xe an toàn:</strong> Ký Hợp đồng điện tử, đối chiếu <strong>Vé QR Pass 6 số</strong>. Trả xe từ <strong>20% pin trở lên được miễn phí sạc 100%</strong> (dưới 20% phụ thu 5.000đ/1%).",
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = "Xem Hướng dẫn thuê & Bảo hiểm MIC", Url = "/Guide", Icon = "bi-shield-check" },
                    new() { Label = "Khám phá xe sẵn sàng giao ngay", Url = "/Vehicles", Icon = "bi-scooter" }
                },
                SuggestedFollowUps = new List<string> { "Xe miễn bằng lái A1 dưới 85k", "Có mã giảm giá nào đang mở?", "Kiểm tra đơn thuê của tôi" }
            };
        }

        private static EcoBotReplyDto BuildBecomeHostReply()
        {
            return new EcoBotReplyDto
            {
                Intent = "become_host",
                ReplyHtml = "🚀 <strong>Hợp tác Chủ xe đối tác cùng EcoBike:</strong><br/>" +
                            "• <strong>Tỷ lệ chia sẻ hấp dẫn nhất thị trường:</strong> Chủ xe nhận trọn <strong>85% doanh thu chuyến đi</strong> (phí vận hành sàn chỉ 15%).<br/>" +
                            "• <strong>Bảo vệ tài sản toàn diện:</strong> Hợp đồng điện tử ký số, Vé QR Pass 6 số chống giao nhầm người, gói bảo hiểm MIC và khóa lịch bảo dưỡng chủ động.<br/>" +
                            "• <strong>Rút tiền linh hoạt:</strong> Gửi lệnh rút doanh thu về ngân hàng trực tiếp trên Bảng điều khiển Chủ xe.",
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = "Tính thử thu nhập & Đăng ký Chủ xe", Url = "/Host/BecomeHost", Icon = "bi-rocket-takeoff-fill" }
                },
                SuggestedFollowUps = new List<string> { "Xem đội xe đang cho thuê", "Thủ tục bảo hiểm chuyến đi", "Mã giảm giá hôm nay" }
            };
        }

        private static EcoBotReplyDto BuildWelcomeReply(User? user)
        {
            string greeting = user != null
                ? $"Xin chào <strong>{SafeHtml(user.FullName)}</strong>! 👋"
                : "Xin chào! Mình là <strong>EcoBot AI</strong> — Trợ lý tư vấn xe máy điện thông minh của EcoBike 👋";

            return new EcoBotReplyDto
            {
                Intent = "welcome",
                ReplyHtml = $"{greeting}<br/>Mình kết nối trực tiếp với cơ sở dữ liệu thời gian thực để giúp bạn:<br/>" +
                            "• 🛵 Tìm xe theo <strong>thành phố, giá tiền, quãng đường pin</strong> hoặc <strong>xe học sinh miễn bằng A1</strong>.<br/>" +
                            "• 🎟️ Săn <strong>mã giảm giá</strong> đang mở &amp; tra cứu điểm <strong>EcoPoints</strong>.<br/>" +
                            "• ⚡ Chỉ đường <strong>trạm sạc / đổi pin 2 phút</strong> &amp; giải đáp thủ tục đặt cọc VPBank/MoMo.",
                Actions = new List<EcoBotActionLinkDto>
                {
                    new() { Label = "Mở Trợ lý tính pin lộ trình", Url = "/Planner", Icon = "bi-cpu-fill" },
                    new() { Label = "Xem Bản đồ Xe & Trạm sạc", Url = "/Home/Stations", Icon = "bi-geo-alt-fill" }
                },
                SuggestedFollowUps = new List<string>
                {
                    "Xe học sinh miễn A1 dưới 85k",
                    "Xe pin trâu đi phượt Vũng Tàu",
                    "Mã giảm giá hôm nay",
                    "Kiểm tra đơn & EcoPoints của tôi"
                }
            };
        }

        private static EcoBotVehicleCardDto MapVehicleCard(Vehicle v)
        {
            return new EcoBotVehicleCardDto
            {
                Id = v.Id,
                Name = $"{v.Brand} {v.Model}",
                City = v.City,
                District = v.District,
                BatteryRangeKm = v.BatteryRangeKm,
                MaxSpeedKmH = v.MaxSpeedKmH,
                RequiresLicenseA1 = v.RequiresLicenseA1,
                PricePerDay = v.PricePerDay,
                ThumbnailUrl = v.ThumbnailUrl ?? "/images/vehicles/evo200.png",
                HighlightTag = !v.RequiresLicenseA1
                    ? "Miễn bằng A1"
                    : (v.BatteryRangeKm >= 200 ? $"Pin khủng {v.BatteryRangeKm}km" : $"Đô thị {v.BatteryRangeKm}km")
            };
        }
    }
}
