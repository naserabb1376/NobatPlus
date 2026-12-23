using Domain;
using NobatPlusAPI.Models.Public;
using System.ComponentModel.DataAnnotations;

namespace NobatPlusAPI.Models.Payment
{
    public class GetPaymentListRequestBody : GetListRequestBody
    {
        [Display(Name = "کد مشتری")]
        // [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public long? CustomerId { get; set; }

        [Display(Name = "کد رزرو")]
       // [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public long BookingId { get; set; } = 0;

        [Display(Name = "کد پرداخت")]
        // [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public long DiscountId { get; set; } = 0;

        [Display(Name = "وضعیت پرداخت")]
        // [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public int? PaymentIncludes { get; set; }

        [Display(Name = "متن وضعیت پرداخت")]
        public string PaymentStatus { get; set; } = "";

        [Display(Name = "مرحله پرداخت")]
        [Range(-1, 7)]
        public int? PaymentLevel { get; set; }
        [Range(-1, 7)]
        public int? PaymentStatusLevel { get; set; }

        [Display(Name = "از تاریخ")]
        public DateTime? FromDate { get; set; }

        [Display(Name = "تا تاریخ")]
        public DateTime? ToDate { get; set; }
    }
}
