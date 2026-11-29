namespace MiotoCarRental.Models.Entities
{
    public enum PayoutStatus
    {
        Pending,
        Approved,
        Rejected
    }

    public class HostPayoutRequest
    {
        public int Id { get; set; }
        public int HostId { get; set; }
        public User Host { get; set; } = null!;

        public decimal Amount { get; set; }
        public string BankName { get; set; } = "Vietcombank";
        public string AccountNumber { get; set; } = string.Empty;
        public string AccountHolder { get; set; } = string.Empty;

        public PayoutStatus Status { get; set; } = PayoutStatus.Pending;
        public string? AdminNote { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ProcessedAt { get; set; }
    }
}
