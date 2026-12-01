using Domain;
using System.ComponentModel.DataAnnotations;

namespace NobatPlusAPI.Models.ServiceDiscount
{
   
    public class AddEditServiceDiscountRequestBodyList
    {

        [Display(Name = "خدمات مورد تخفیف")]
        public List<AddEditServiceDiscountRequestBody> ServiceDiscounts { get; set; } = new List<AddEditServiceDiscountRequestBody>();
    }

    public class AddEditServiceDiscountRequestBody
    {
        public long ID { get; set; } = 0;

        [Display(Name = "شناسه تخفیف")]
        [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public long DiscountID { get; set; }
        [Display(Name = "کد خدمت")]
        [Required(ErrorMessage = "لطفا {0} را وارد کنید")]
        public long ServiceID { get; set; }

        [Display(Name = "کد خدمات دهنده")]
        public long? WorkerID { get; set; }

        [Display(Name = "کد مدیر")]
        public long? AdminID { get; set; }
        public string? Description { get; set; }
    }
}
