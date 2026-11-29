namespace MiotoCarRental.Models.Entities
{
    public class DiscountCoupon
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;            // VD: "ECOBIKE10", "SINHVIEN15"
        public string Title { get; set; } = string.Empty;           // VD: "Giảm 10% đơn thuê đầu"
        public string Description { get; set; } = string.Empty;     // VD: "Áp dụng mọi dòng xe điện"
        public string BadgeLabel { get; set; } = "ƯU ĐÃI";          // VD: "ĐƠN ĐẦU", "HỌC SINH", "TỪ 3 NGÀY"

        public int DiscountPercent { get; set; } = 10;              // 1 - 100 (%)
        public decimal MaxDiscountAmount { get; set; } = 0;         // 0 = Không giới hạn trần giảm
        public int MinRentalDays { get; set; } = 1;                 // Số ngày thuê tối thiểu

        public int UsageLimit { get; set; } = 100;                  // Tổng lượt sử dụng tối đa
        public int UsedCount { get; set; } = 0;                     // Số lượt đã sử dụng
        public DateTime ExpiryDate { get; set; } = new DateTime(2027, 12, 31);
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsPersonalEcoCoupon =>
            string.Equals(BadgeLabel, "HỘ CHIẾU XANH", StringComparison.OrdinalIgnoreCase);

        public bool IsOwnedByUser(int? userId)
        {
            if (!IsPersonalEcoCoupon) return true;
            if (!userId.HasValue || userId.Value <= 0) return false;
            return Code.StartsWith($"ECO{userId.Value}U", StringComparison.OrdinalIgnoreCase);
        }

        public decimal CalculateDiscount(decimal originalRentalFee, int rentalDays, out string? errorMessage)
        {
            errorMessage = null;

            if (!IsActive)
            {
                errorMessage = $"Mã ưu đãi '{Code}' hiện đang tạm khóa.";
                return 0m;
            }

            if (ExpiryDate.Date < DateTime.Today)
            {
                errorMessage = $"Mã ưu đãi '{Code}' đã hết hạn sử dụng ({ExpiryDate:dd/MM/yyyy}).";
                return 0m;
            }

            if (UsageLimit > 0 && UsedCount >= UsageLimit)
            {
                errorMessage = $"Mã ưu đãi '{Code}' đã hết lượt sử dụng ({UsedCount}/{UsageLimit}).";
                return 0m;
            }

            if (rentalDays < MinRentalDays)
            {
                errorMessage = $"Mã '{Code}' áp dụng cho đơn thuê từ {MinRentalDays} ngày trở lên (đơn hiện tại: {rentalDays} ngày).";
                return 0m;
            }

            var pct = Math.Clamp(DiscountPercent, 1, 100);
            decimal discount = Math.Round(originalRentalFee * (pct / 100m), 0);

            if (MaxDiscountAmount > 0 && discount > MaxDiscountAmount)
            {
                discount = MaxDiscountAmount;
            }

            return Math.Min(originalRentalFee, Math.Max(0m, discount));
        }
    }
}
