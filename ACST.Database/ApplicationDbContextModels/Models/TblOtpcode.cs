namespace ACST.Database.ApplicationDbContextModels.Models
{
    public partial class TblOtpcode
    {
        public int OtpCodeId { get; set; }

        public int UserId { get; set; }

        public string Purpose { get; set; } = null!;

        public string CodeHash { get; set; } = null!;

        public DateTime ExpiresAt { get; set; }

        public int FailedAttempts { get; set; }

        public DateTime? ConsumedAt { get; set; }

        public DateTime? CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public bool? DeleteFlag { get; set; }

        public virtual TblUser User { get; set; } = null!;
    }
}
