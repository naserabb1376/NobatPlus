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

        public PaymentMethod GetDisplayPaymentMethod()
        {
            if (GatewayRequestState == RecordedInPerson)
                return Domain.PaymentMethod.OnSite;

            var gateway = GatewayName?.Trim();
            if (!string.IsNullOrEmpty(gateway))
                return gateway.Equals("Wallet", StringComparison.OrdinalIgnoreCase)
                    ? Domain.PaymentMethod.Wallet : Domain.PaymentMethod.Gateway;

            return PaymentMethod switch
            {
                (int)Domain.PaymentMethod.Gateway => Domain.PaymentMethod.Gateway,
                (int)Domain.PaymentMethod.Wallet => Domain.PaymentMethod.Wallet,
                // Legacy records used separate codes for cash, terminal and unspecified in-person.
                3 or 4 or 5 => Domain.PaymentMethod.OnSite,
                _ => Domain.PaymentMethod.Unknown
            };
        }

        public Payment Payment { get; set; }
    }
}
