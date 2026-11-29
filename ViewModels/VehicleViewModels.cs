using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiotoCarRental.Data;
using MiotoCarRental.Helpers;
using MiotoCarRental.Models.Entities;

namespace MiotoCarRental.ViewModels
{
    [IgnoreAntiforgeryToken]
    public class VehicleSearchViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;

        public VehicleSearchViewModel() { }

        [ActivatorUtilitiesConstructor]
        public VehicleSearchViewModel(MiotoDbContext context)
        {
            _context = context;
        }

        [BindProperty(SupportsGet = true)]
        public string? Keyword { get; set; }

        [BindProperty(SupportsGet = true)]
        public VehicleCategory? Category { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? City { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? Brand { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? StartDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public DateTime? EndDate { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool? RequiresLicenseA1 { get; set; }

        [BindProperty(SupportsGet = true)]
        public int? MinBatteryRangeKm { get; set; }

        [BindProperty(SupportsGet = true)]
        public decimal? MaxPrice { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool? InstantBookingOnly { get; set; }

        [BindProperty(SupportsGet = true)]
        public string? SortBy { get; set; }

        public List<Vehicle> Results { get; set; } = new();
        public int TotalCount { get; set; }
        public int FleetTotalCount { get; set; }

        public async Task OnGetAsync()
        {
            if (_context == null) return;

            FleetTotalCount = await _context.Vehicles.CountAsync(v => v.Status == VehicleStatus.Active);

            var query = _context.Vehicles
                .Where(v => v.Status == VehicleStatus.Active)
                .AsQueryable();

            if (Category.HasValue)
                query = query.Where(v => v.Category == Category.Value);

            if (RequiresLicenseA1.HasValue)
                query = query.Where(v => v.RequiresLicenseA1 == RequiresLicenseA1.Value);

            if (MinBatteryRangeKm.HasValue && MinBatteryRangeKm.Value > 0)
                query = query.Where(v => v.BatteryRangeKm >= MinBatteryRangeKm.Value);

            if (InstantBookingOnly == true)
                query = query.Where(v => v.InstantBooking);

            if (StartDate.HasValue && EndDate.HasValue)
            {
                var sDate = StartDate.Value;
                var eDate = EndDate.Value;
                var busyVehicleIds = await _context.CalendarBlockeds
                    .Where(c => c.StartDate < eDate && c.EndDate > sDate)
                    .Select(c => c.VehicleId)
                    .Distinct()
                    .ToListAsync();

                query = query.Where(v => !busyVehicleIds.Contains(v.Id));
            }

            var vehiclesList = await query.ToListAsync();

            // Lọc MaxPrice trên bộ nhớ sau ToListAsync để tránh lỗi SQLite decimal comparison
            if (MaxPrice.HasValue && MaxPrice.Value > 0)
            {
                vehiclesList = vehiclesList
                    .Where(v => v.PricePerDay <= MaxPrice.Value)
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(City))
            {
                vehiclesList = vehiclesList
                    .Where(v => VietnameseSearchHelper.MatchesText(v.City, City)
                             || VietnameseSearchHelper.MatchesText(v.Address, City))
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(Brand))
            {
                vehiclesList = vehiclesList
                    .Where(v => VietnameseSearchHelper.MatchesText(v.Brand, Brand))
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(Keyword))
            {
                vehiclesList = vehiclesList
                    .Where(v => VietnameseSearchHelper.MatchesVehicle(v, Keyword))
                    .ToList();
            }

            Results = (SortBy?.ToLowerInvariant()) switch
            {
                "price_desc" => vehiclesList.OrderByDescending(v => v.PricePerDay).ToList(),
                "range_desc" => vehiclesList.OrderByDescending(v => v.BatteryRangeKm).ThenBy(v => v.PricePerDay).ToList(),
                "newest" => vehiclesList.OrderByDescending(v => v.YearManufacture).ThenByDescending(v => v.Id).ToList(),
                _ => vehiclesList.OrderBy(v => v.PricePerDay).ToList()
            };
            TotalCount = Results.Count;
        }
    }

    [IgnoreAntiforgeryToken]
    public class VehicleDetailViewModel : PageModel
    {
        private readonly MiotoDbContext? _context;

        public VehicleDetailViewModel() { }

        [ActivatorUtilitiesConstructor]
        public VehicleDetailViewModel(MiotoDbContext context)
        {
            _context = context;
        }

        public Vehicle Vehicle { get; set; } = null!;
        public List<Review> Reviews { get; set; } = new();
        public List<DiscountCoupon> ActiveCoupons { get; set; } = new();
        public List<CalendarBlocked> BusyRanges { get; set; } = new();
        public List<Vehicle> RelatedVehicles { get; set; } = new();
        public double AverageRating { get; set; } = 5.0;

        public DateTime DefaultStartDate { get; set; } = DateTime.Today.AddDays(1);
        public DateTime DefaultEndDate { get; set; } = DateTime.Today.AddDays(3);

        public async Task<IActionResult> OnGetAsync(int id, DateTime? startDate = null, DateTime? endDate = null)
        {
            if (_context == null) return NotFound();

            var vehicle = await _context.Vehicles
                .Include(v => v.Host)
                .Include(v => v.Images)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (vehicle == null) return NotFound();

            if (startDate.HasValue && startDate.Value.Date >= DateTime.Today)
            {
                DefaultStartDate = startDate.Value.Date;
                DefaultEndDate = (endDate.HasValue && endDate.Value.Date > DefaultStartDate)
                    ? endDate.Value.Date
                    : DefaultStartDate.AddDays(2);
            }

            Vehicle = vehicle;
            Reviews = await _context.Reviews
                .Include(r => r.Reviewer)
                .Where(r => r.Booking.VehicleId == id)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            int? viewerUserId = null;
            var viewerIdClaim = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(viewerIdClaim, out int parsedViewerId)) viewerUserId = parsedViewerId;

            var allActiveCoupons = await _context.DiscountCoupons
                .Where(c => c.IsActive && c.ExpiryDate >= DateTime.Today && (c.UsageLimit <= 0 || c.UsedCount < c.UsageLimit))
                .OrderBy(c => c.Id)
                .ToListAsync();
            ActiveCoupons = allActiveCoupons.Where(c => c.IsOwnedByUser(viewerUserId)).ToList();

            BusyRanges = await _context.CalendarBlockeds
                .Where(c => c.VehicleId == id && c.EndDate >= DateTime.Today)
                .OrderBy(c => c.StartDate)
                .ToListAsync();

            var sameCategoryActive = await _context.Vehicles
                .Where(v => v.Id != id && v.Status == VehicleStatus.Active && v.Category == vehicle.Category)
                .ToListAsync();

            RelatedVehicles = sameCategoryActive
                .OrderBy(v => v.PricePerDay)
                .Take(3)
                .ToList();

            AverageRating = Reviews.Any() ? Reviews.Average(r => r.Rating) : 5.0;
            return Page();
        }
    }

    public class CreateBookingViewModel
    {
        public int VehicleId { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public bool NeedsDelivery { get; set; }
        public string? DeliveryAddress { get; set; }
        public string? Note { get; set; }
    }
}
