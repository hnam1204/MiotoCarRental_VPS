using Microsoft.EntityFrameworkCore;
using MiotoCarRental.Data;
using MiotoCarRental.Models.Entities;
using MiotoCarRental.ViewModels;

namespace MiotoCarRental.Services
{
    public interface IBookingService
    {
        Task<bool> IsVehicleAvailableAsync(int vehicleId, DateTime startDate, DateTime endDate);
        Task<(bool Success, string Message, Booking? Booking)> CreateBookingAsync(int renterId, CreateBookingViewModel model);
        Task<bool> ConfirmDepositAsync(int bookingId, string transactionCode, string? paymentMethod = "VNPAY", string? bankCode = null);
        Task<bool> CheckinVehicleAsync(int bookingId, int odo, int batteryPercent);
        Task<bool> CheckoutVehicleAsync(int bookingId, int odo, int batteryPercent);
    }

    public class BookingService : IBookingService
    {
        private readonly MiotoDbContext _context;

        public BookingService(MiotoDbContext context)
        {
            _context = context;
        }

        public async Task<bool> IsVehicleAvailableAsync(int vehicleId, DateTime startDate, DateTime endDate)
        {
            // Chống Double Booking: ExistingStart < ReqEnd AND ExistingEnd > ReqStart
            var hasConflict = await _context.CalendarBlockeds
                .AnyAsync(c => c.VehicleId == vehicleId &&
                               c.StartDate < endDate &&
                               c.EndDate > startDate);

            return !hasConflict;
        }

        public async Task<(bool Success, string Message, Booking? Booking)> CreateBookingAsync(int renterId, CreateBookingViewModel model)
        {
            if (model.StartTime < DateTime.UtcNow.AddMinutes(-10))
            {
                return (false, "Thời gian nhận xe không thể ở quá khứ.", null);
            }

            if (model.StartTime >= model.EndTime)
            {
                return (false, "Thời gian trả xe phải sau thời gian nhận xe.", null);
            }

            if (model.NeedsDelivery && string.IsNullOrWhiteSpace(model.DeliveryAddress))
            {
                return (false, "Vui lòng nhập địa chỉ giao xe tận nơi khi chọn dịch vụ giao xe.", null);
            }

            var vehicle = await _context.Vehicles.FindAsync(model.VehicleId);
            if (vehicle == null || vehicle.Status != VehicleStatus.Active)
            {
                return (false, "Xe máy điện không tồn tại hoặc tạm ngưng cho thuê.", null);
            }

            // Chống chủ xe tự thuê xe của chính mình
            if (vehicle.HostId == renterId)
            {
                return (false, "Bạn là chủ sở hữu của chiếc xe này, không thể tự thuê xe của chính mình.", null);
            }

            // Kiểm tra chống trùng lịch xe
            var isAvailable = await IsVehicleAvailableAsync(model.VehicleId, model.StartTime, model.EndTime);
            if (!isAvailable)
            {
                return (false, "Chiếc xe máy điện này đã có người đặt trong khoảng thời gian bạn chọn.", null);
            }

            // Tính toán tài chính
            var timeSpan = model.EndTime - model.StartTime;
            int totalDays = (int)Math.Ceiling(timeSpan.TotalDays);
            if (totalDays < 1) totalDays = 1;

            decimal rentalFee = vehicle.PricePerDay * totalDays;
            decimal insuranceFee = 15000 * totalDays; // 15.000đ/ngày bảo hiểm xe máy
            decimal deliveryFee = model.NeedsDelivery ? 30000 : 0; // Giao xe máy tận nơi: 30k
            decimal totalAmount = rentalFee + insuranceFee + deliveryFee;
            decimal depositAmount = Math.Round(totalAmount * 0.3m, 0); // 30% cọc giữ chỗ

            var bookingCode = $"EB-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

            var booking = new Booking
            {
                BookingCode = bookingCode,
                RenterId = renterId,
                VehicleId = model.VehicleId,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                TotalDays = totalDays,
                RentalFee = rentalFee,
                InsuranceFee = insuranceFee,
                DeliveryFee = deliveryFee,
                TotalAmount = totalAmount,
                DepositAmount = depositAmount,
                DeliveryAddress = model.NeedsDelivery ? model.DeliveryAddress?.Trim() : null,
                CustomerNote = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim(),
                Status = vehicle.InstantBooking ? BookingStatus.AwaitingPayment : BookingStatus.Pending
            };

            // Khóa lịch
            var blockedDate = new CalendarBlocked
            {
                VehicleId = model.VehicleId,
                StartDate = model.StartTime,
                EndDate = model.EndTime,
                Reason = "BOOKED"
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.Bookings.Add(booking);
                await _context.SaveChangesAsync();

                blockedDate.BookingId = booking.Id;
                _context.CalendarBlockeds.Add(blockedDate);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
                return (true, "Đặt xe máy điện thành công!", booking);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, $"Lỗi hệ thống: {ex.Message}", null);
            }
        }

        public async Task<bool> ConfirmDepositAsync(int bookingId, string transactionCode, string? paymentMethod = "VNPAY", string? bankCode = null)
        {
            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return false;

            // Chỉ cho phép xác nhận cọc khi trạng thái đang là Chờ thanh toán
            if (booking.Status != BookingStatus.AwaitingPayment)
            {
                return false;
            }

            booking.Status = BookingStatus.Confirmed;
            booking.PaymentMethod = paymentMethod ?? "VNPAY";
            booking.PaymentTransactionId = transactionCode;
            booking.PaymentBankCode = bankCode;
            booking.DepositPaidAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CheckinVehicleAsync(int bookingId, int odo, int batteryPercent)
        {
            var booking = await _context.Bookings.FindAsync(bookingId);
            if (booking == null) return false;

            if (booking.Status != BookingStatus.Confirmed)
            {
                return false;
            }

            if (odo < 0 || batteryPercent < 0 || batteryPercent > 100)
            {
                return false;
            }

            booking.CheckinOdo = odo;
            booking.CheckinBatteryPercent = batteryPercent;
            booking.CheckinTime = DateTime.UtcNow;
            booking.Status = BookingStatus.InProgress;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CheckoutVehicleAsync(int bookingId, int odo, int batteryPercent)
        {
            var booking = await _context.Bookings.Include(b => b.Vehicle).FirstOrDefaultAsync(b => b.Id == bookingId);
            if (booking == null) return false;

            if (booking.Status != BookingStatus.InProgress)
            {
                return false;
            }

            // ODO khi trả xe không thể nhỏ hơn ODO khi nhận xe
            if (booking.CheckinOdo.HasValue && odo < booking.CheckinOdo.Value)
            {
                return false;
            }

            if (batteryPercent < 0 || batteryPercent > 100)
            {
                return false;
            }

            booking.CheckoutOdo = odo;
            booking.CheckoutBatteryPercent = batteryPercent;
            booking.CheckoutTime = DateTime.UtcNow;
            booking.Status = BookingStatus.Completed;

            // Tính phụ phí nếu vượt quãng đường ODO cam kết
            booking.ExtraKmFee = 0;
            if (booking.CheckinOdo.HasValue && booking.Vehicle != null)
            {
                int distanceDriven = odo - booking.CheckinOdo.Value;
                int maxAllowedDistance = booking.Vehicle.LimitKmPerDay * booking.TotalDays;
                if (distanceDriven > maxAllowedDistance)
                {
                    int extraKm = distanceDriven - maxAllowedDistance;
                    booking.ExtraKmFee = extraKm * booking.Vehicle.OverKmFee;
                }
            }

            // Tính phụ phí hỗ trợ sạc khẩn cấp nếu trả xe kiệt pin dưới ngưỡng bảo vệ 20% LFP (5.000đ / 1% thiếu dưới 20%)
            booking.ExtraOtherFee = batteryPercent < 20
                ? (20 - batteryPercent) * 5000m
                : 0m;

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
