using System.ComponentModel.DataAnnotations;

namespace NobatPlusAPI.Models.Payment;

public sealed class RegisterInPersonPaymentRequestBody
{
    [Range(1, long.MaxValue)]
    public long ID { get; set; }

    [Range(typeof(decimal), "1", "9999999999999999")]
    public decimal Amount { get; set; }

}
