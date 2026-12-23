using System.ComponentModel.DataAnnotations;
using NobatPlusDATA.Domain;

namespace NobatPlusAPI.Models.Payment;

public class SetBookingRefundDecisionRequest
{
    [Range(1, long.MaxValue)] public long BookingID { get; set; }
    [Range(1, long.MaxValue)] public long PaymentID { get; set; }
    public BookingRefundDecision RefundDecision { get; set; }
    public BookingRefundMethod RefundMethod { get; set; }
    public Guid RequestID { get; set; }
    [MaxLength(1000)] public string? Description { get; set; }
}

public class ChooseBookingRefundMethodRequest
{
    [Range(1, long.MaxValue)] public long RefundID { get; set; }
    public BookingRefundMethod RefundMethod { get; set; }
}
