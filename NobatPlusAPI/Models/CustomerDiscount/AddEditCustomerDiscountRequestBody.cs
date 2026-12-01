using Domain;
using NobatPlusAPI.Models.ServiceDiscount;
using System.ComponentModel.DataAnnotations;

namespace NobatPlusAPI.Models.CustomerDiscount
{
    public class AddEditCustomerDiscountRequestBody
    {
        public long ID { get; set; } = 0;

        [Display(Name = "شناسه تخفیف")]
        [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        [Range(1, long.MaxValue, ErrorMessage = "مقدار {0} باید بزرگتر از 0 باشد")]
        public long DiscountId { get; set; }

        [Display(Name = "کد مشتری")]
        [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        [Range(1, long.MaxValue, ErrorMessage = "مقدار {0} باید بزرگتر از 0 باشد")]
        public long CustomerId { get; set; }

        [Display(Name = "کد خدمات دهنده")]
        [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        [Range(1, long.MaxValue, ErrorMessage = "مقدار {0} باید بزرگتر از 0 باشد")]
        public long WorkerId { get; set; }

        public string? Description { get; set; }

    }

    public class AddEditCustomerDiscountRequestBodyList
    {
        [Display(Name = "مشتریان مورد تخفیف")]
        public List<AddEditCustomerDiscountRequestBody> CustomerDiscounts { get; set; } = new List<AddEditCustomerDiscountRequestBody>();


    }
}
