using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domains;

namespace NobatPlusDATA.Domain
{
    public class PaymentHistory : BaseEntity
    {
        public const string RecordedInPerson = "recorded_in_person";

        public long PaymentID { get; set; }
        public string GatewayRequestState { get; set; } = "legacy";
        public DateTime? RequestExpiresAt { get; set; }
        public string? GatewayUrl { get; set; }
        public DateTime PaymentDate { get; set; }
        public int PaymentMethod { get; set; }
        public decimal Amount { get; set; }
        public bool PaymentStatus { get; set; }
        public string? TransactionCode { get; set; }
        public string? TrackingNumber { get; set; }
        public string? GatewayName { get; set; }
        public string? GatewayMessage { get; set; }
        public string? PaymentToken { get; set; }

        public Payment Payment { get; set; }
    }
}
