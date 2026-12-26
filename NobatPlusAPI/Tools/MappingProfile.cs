using AutoMapper;
using Domain;
using Microsoft.AspNetCore.JsonPatch.Adapters;
using MTPermissionCenter.EFCore.Entities;
using NobatPlusAPI.ViewModels;
using NobatPlusAPI.ViewModels;
using NobatPlusDATA.Domain;
using NobatPlusDATA.ResultObjects;
using NobatPlusDATA.Tools;
using NobatPlusDATA.ViewModels;



namespace NobatPlusAPI.Tools
{

    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            CreateMap<SubscriptionPlan, NobatPlusAPI.ViewModels.Billing.SubscriptionPlanVM>();
            CreateMap<BillingRefund, NobatPlusAPI.ViewModels.Billing.BillingRefundVM>();
            CreateMap<BusinessSubscription, NobatPlusAPI.ViewModels.Billing.BusinessSubscriptionVM>()
                .ForMember(dest => dest.StartsAt, opt => opt.MapFrom(src => SubscriptionCalendar.AsUtc(src.StartsAt)))
                .ForMember(dest => dest.EndsAt, opt => opt.MapFrom(src => SubscriptionCalendar.AsUtc(src.EndsAt)))
                .ForMember(dest => dest.CreateDate, opt => opt.MapFrom(src => SubscriptionCalendar.AsUtc(src.CreateDate)))
                .ForMember(dest => dest.UpdateDate, opt => opt.MapFrom(src => SubscriptionCalendar.AsUtc(src.UpdateDate)));
            CreateMap<BillingAccount, NobatPlusAPI.ViewModels.Billing.BillingAccountVM>();
            CreateMap<BusinessBillingSetting, NobatPlusAPI.ViewModels.Billing.BusinessBillingSettingVM>();
            CreateMap<WorkerBillingSetting, NobatPlusAPI.ViewModels.Billing.WorkerBillingSettingVM>();
            CreateMap<BookingPlatformFee, NobatPlusAPI.ViewModels.Billing.BookingPlatformFeeVM>();
            CreateMap<BillingTransaction, NobatPlusAPI.ViewModels.Billing.BillingTransactionVM>();
            CreateMap<BillingInvoice, NobatPlusAPI.ViewModels.Billing.BillingInvoiceVM>();
            CreateMap<BillingInvoiceItem, NobatPlusAPI.ViewModels.Billing.BillingInvoiceItemVM>();
            CreateMap<BillingPayment, NobatPlusAPI.ViewModels.Billing.BillingPaymentVM>();
            CreateMap<BillingAllocation, NobatPlusAPI.ViewModels.Billing.BillingAllocationVM>();
            CreateMap<BillingSettingHistory, NobatPlusAPI.ViewModels.Billing.BillingSettingHistoryVM>();
            CreateMap(typeof(ListResultObject<>), typeof(ListResultObject<>));
            CreateMap(typeof(RowResultObject<>), typeof(RowResultObject<>));
            CreateMap(typeof(BitResultObject), typeof(BitResultObject));

            CreateMap<RateHistoryDTO, RateHistoryVM>()
.ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
.ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
.ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Customer.Person.FirstName + " " + src.Customer.Person.LastName))
.ForMember(dest => dest.RateQuestionText, opt => opt.MapFrom(src => src.RateQuestion.RateQuestionText))
;

            CreateMap<BookingServiceOptionValueDTO, BookingSelectedServiceOptionValueVM>();
            CreateMap<BookingServiceSelectionDTO, BookingSelectedServiceVM>();
            CreateMap<BookingTag, BookingTagVM>();
            CreateMap<WorkerScheduleBlockDTO, WorkerScheduleBlockVM>();
            CreateMap<PublicBookingSlotDTO, PublicBookingSlotVM>();

            CreateMap<BookingDTO, BookingVM>()
           .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
           .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
           .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Customer.Person.FirstName + " " + src.Customer.Person.LastName))
           .ForMember(dest => dest.CustomerPhoneNumber, opt => opt.MapFrom(src => src.Customer.Person.PhoneNumber))
           ;

            CreateMap<ReviewDto, ReviewVM>();

            CreateMap<SocialNetwork, SocialNetworkVM>()
          .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
          .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
          ;

            CreateMap<CheckAvailability,CheckAvailabilityVM>()
          .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
          .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
          ;

            CreateMap<WorkTime, WorkTimeVM>()
       .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
       .ForMember(dest => dest.WorkerRestTime, opt => opt.MapFrom(src => src.Worker.RestTime))
       .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
       ;
            CreateMap<WorkerPacific, WorkerPacificVM>()
      .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
      .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
      ;

            CreateMap<BookingService, BookingServiceVM>()
          .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Booking.Worker.WorkerName))
          .ForMember(dest => dest.WorkerID, opt => opt.MapFrom(src => src.Booking.Worker.Person.ID))
          .ForMember(dest => dest.CustomerID, opt => opt.MapFrom(src => src.Booking.Customer.Person.ID))
          .ForMember(dest => dest.ServiceTitle, opt => opt.MapFrom(src => src.ServiceManagement.ServiceName))
          .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Booking.Worker.Person.FirstName + " " + src.Booking.Worker.Person.LastName))
          .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Booking.Customer.Person.FirstName + " " + src.Booking.Customer.Person.LastName))
          ;

            CreateMap<PaymentBooking, PaymentBookingVM>()
          .ForMember(dest => dest.BookingDate, opt => opt.MapFrom(src => src.Booking.BookingDate))
          .ForMember(dest => dest.CustomerID, opt => opt.MapFrom(src => src.Booking.CustomerID))
          .ForMember(dest => dest.WorkerID, opt => opt.MapFrom(src => src.Booking.WorkerID))
          .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Booking.Customer.Person.FirstName + " " + src.Booking.Customer.Person.LastName))
          .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Booking.Worker.Person.FirstName + " " + src.Booking.Worker.Person.LastName))
          .ForMember(dest => dest.PaymentStatus, opt => opt.MapFrom(src => PaymentStatusLevels.ForRead(src.Payment)))
          .ForMember(dest => dest.AllPaymentAmount, opt => opt.MapFrom(src => src.Payment.AllPaymentAmount))
          ;

            CreateMap<BookingServiceOptionValue, BookingServiceOptionValueVM>()
          .ForMember(dest => dest.ServiceName, opt => opt.MapFrom(src => src.BookingService.ServiceManagement.ServiceName))
          .ForMember(dest => dest.ServiceOptionID, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOptionID))
          .ForMember(dest => dest.OptionName, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOption.OptionName))
          .ForMember(dest => dest.ValueName, opt => opt.MapFrom(src => src.ServiceOptionValue.ValueName))
          ;

            CreateMap<WorkerServicePriceVariantOptionValue, WorkerServicePriceVariantOptionValueVM>()
          .ForMember(dest => dest.WorkerID, opt => opt.MapFrom(src => src.WorkerServicePriceVariant.WorkerID))
          .ForMember(dest => dest.ServiceManagementID, opt => opt.MapFrom(src => src.WorkerServicePriceVariant.ServiceManagementID))
          .ForMember(dest => dest.Price, opt => opt.MapFrom(src => src.WorkerServicePriceVariant.Price))
          .ForMember(dest => dest.Duration, opt => opt.MapFrom(src => src.WorkerServicePriceVariant.Duration))
          .ForMember(dest => dest.ServiceOptionID, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOptionID))
          .ForMember(dest => dest.OptionName, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOption.OptionName))
          .ForMember(dest => dest.ValueName, opt => opt.MapFrom(src => src.ServiceOptionValue.ValueName))
          ;

            CreateMap<WorkerServicePriceVariant, WorkerServicePriceVariantVM>()
          .ForMember(dest => dest.OptionValueIDs, opt => opt.MapFrom(src => src.OptionValues.Select(x => x.ServiceOptionValueID).ToList()))
          .ForMember(dest => dest.OptionSummary, opt => opt.MapFrom(src => string.Join("، ", src.OptionValues.OrderBy(x => x.ServiceOptionValue.ServiceOption.SortOrder).ThenBy(x => x.ServiceOptionValue.SortOrder).Select(x => x.ServiceOptionValue.ServiceOption.OptionName + ": " + x.ServiceOptionValue.ValueName))))
          .ForMember(dest => dest.BookingTagTitle, opt => opt.MapFrom(src => src.BookingTag != null ? src.BookingTag.Title : ""))
          .ForMember(dest => dest.BookingTagColor, opt => opt.MapFrom(src => src.BookingTag != null ? src.BookingTag.Color : ""));

            CreateMap<PaymentDetailOptionValue, PaymentDetailOptionValueVM>()
          .ForMember(dest => dest.PaymentID, opt => opt.MapFrom(src => src.PaymentDetail.PaymentID))
          .ForMember(dest => dest.BookingID, opt => opt.MapFrom(src => src.PaymentDetail.BookingID))
          .ForMember(dest => dest.ServiceManagementID, opt => opt.MapFrom(src => src.PaymentDetail.ServiceManagementID))
          .ForMember(dest => dest.ServiceName, opt => opt.MapFrom(src => src.PaymentDetail.ServiceManagement.ServiceName))
          .ForMember(dest => dest.ServiceOptionID, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOptionID))
          .ForMember(dest => dest.OptionName, opt => opt.MapFrom(src => src.ServiceOptionValue.ServiceOption.OptionName))
          .ForMember(dest => dest.ValueName, opt => opt.MapFrom(src => src.ServiceOptionValue.ValueName))
          ;

            CreateMap<Payment, PaymentVM>()
         .ForMember(dest => dest.PaymentStatus, opt => opt.MapFrom(src => PaymentStatusLevels.ForRead(src)))
         .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src =>
            src.PaymentBookings != null && src.PaymentBookings.Any()
                ? src.PaymentBookings.First().Booking.Worker.WorkerName
                : ""))
         .ForMember(dest => dest.WorkerID, opt => opt.MapFrom(src =>
            src.PaymentBookings != null && src.PaymentBookings.Any()
                ? src.PaymentBookings.First().Booking.WorkerID
                : 0))
         .ForMember(dest => dest.CustomerID, opt => opt.MapFrom(src =>
            src.PaymentBookings != null && src.PaymentBookings.Any()
                ? src.PaymentBookings.First().Booking.CustomerID
                : 0))
         .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src =>
            src.PaymentBookings != null && src.PaymentBookings.Any()
                ? src.PaymentBookings.First().Booking.Worker.Person.FirstName + " " + src.PaymentBookings.First().Booking.Worker.Person.LastName
                : ""))
         .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src =>
            src.PaymentBookings != null && src.PaymentBookings.Any()
                ? src.PaymentBookings.First().Booking.Customer.Person.FirstName + " " + src.PaymentBookings.First().Booking.Customer.Person.LastName
                : ""))
         .ForMember(dest => dest.Bookings,
        opt => opt.MapFrom(src => (src.PaymentBookings != null && src.PaymentBookings.Any()
            ? src.PaymentBookings.Select(pb => new PaymentBookingItemVM()
            {
                BookingID = pb.BookingID,
                BookingDate = pb.Booking.BookingDate,
                BookingStatus = pb.Booking.Status,
                WorkerID = pb.Booking.WorkerID,
                CustomerID = pb.Booking.CustomerID,
                WorkshopName = pb.Booking.Worker.WorkerName,
                WorkerName = $"{pb.Booking.Worker.Person.FirstName} {pb.Booking.Worker.Person.LastName}",
                PaymentItems = src.PaymentDetails
                    .Where(ss => ss.BookingID == pb.BookingID)
                    .Select(ss => new PaymentItemVM()
                    {
                        BookingID = ss.BookingID,
                        DiscountAmount = ss.DiscountAmount,
                        PriceAfterDiscount = ss.WorkerServiceAmount - ss.DiscountAmount,
                        WorkerID = ss.WorkerID,
                        DiscountPercent = ss.DiscountPercent,
                        WorkerServicePriceVariantID = ss.WorkerServicePriceVariantID,
                        AppliedOptionSummary = ss.AppliedOptionSummary,
                        AppliedOptionValueIDs = ss.OptionValues.Select(x => x.ServiceOptionValueID).ToList(),
                        ServiceManagementID = ss.ServiceManagementID,
                        WorkerServiceAmount = ss.WorkerServiceAmount,
                        WorkshopName = ss.Worker.WorkerName,
                        WorkerName = $"{ss.Worker.Person.FirstName} {ss.Worker.Person.LastName}",
                        ServiceTitle = ss.ServiceManagement.ServiceName,
                    }).ToList()
            }).ToList()
            : new List<PaymentBookingItemVM>())));

            ;

            CreateMap<PaymentHistory, PaymentHistoryVM>()
           .ForMember(dest => dest.PaymentMethod, opt => opt.MapFrom(src => (int)src.GetDisplayPaymentMethod()))
           .ForMember(dest => dest.Purpose, opt => opt.MapFrom(src => src.Payment.Purpose))
           .ForMember(dest => dest.CurrencyCode, opt => opt.MapFrom(src => src.Payment.CurrencyCode))
         .ForMember(dest => dest.BookingIDs, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.BookingID).ToList()))
         .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.Booking.Worker.WorkerName).FirstOrDefault()))
         .ForMember(dest => dest.WorkerID, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.Booking.Worker.PersonID).FirstOrDefault()))
         .ForMember(dest => dest.CustomerID, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.Booking.Customer.PersonID).FirstOrDefault()))
         .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.Booking.Worker.Person.FirstName + " " + x.Booking.Worker.Person.LastName).FirstOrDefault()))
         .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Payment.PaymentBookings.Select(x => x.Booking.Customer.Person.FirstName + " " + x.Booking.Customer.Person.LastName).FirstOrDefault()))
         .ForMember(dest => dest.AllPaymentAmount, opt => opt.MapFrom(src => src.Payment.AllPaymentAmount))
         .ForMember(dest => dest.DepositAmount, opt => opt.MapFrom(src => src.Payment.DepositAmount))
         .ForMember(dest => dest.PlatformAmount, opt => opt.MapFrom(src => src.Payment.PlarformAmount))
         .ForMember(dest => dest.WorkerAmount, opt => opt.MapFrom(src => src.Payment.WorkerAmount))
         .ForMember(dest => dest.TotalServiceAmount, opt => opt.MapFrom(src => src.Payment.TotalServiceAmount))
         ;

            CreateMap<CustomerDiscount, CustomerDiscountVM>()
      .ForMember(dest => dest.DiscountDateMode, opt => opt.MapFrom(src =>
          src.Discount == null ? (DiscountDateMode?)null : src.Discount.DiscountDateMode))

      .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src =>
          src.Worker != null
              ? src.Worker.WorkerName ?? string.Empty
              : string.Empty))

      .ForMember(dest => dest.DiscountCode, opt => opt.MapFrom(src =>
          src.Discount != null
              ? src.Discount.DiscountCode ?? string.Empty
              : string.Empty))

      .ForMember(dest => dest.DiscountAmount, opt => opt.MapFrom(src =>
          src.Discount != null
              ? src.Discount.DiscountAmount
              : 0))

      .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src =>
          src.Worker != null && src.Worker.Person != null
              ? ((src.Worker.Person.FirstName ?? string.Empty) + " " +
                 (src.Worker.Person.LastName ?? string.Empty)).Trim()
              : string.Empty))

      .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src =>
          src.Customer != null && src.Customer.Person != null
              ? ((src.Customer.Person.FirstName ?? string.Empty) + " " +
                 (src.Customer.Person.LastName ?? string.Empty)).Trim()
              : string.Empty));

            CreateMap<DiscountAssignment, DiscountAssignmentVM>()
      .ForMember(dest => dest.DiscountDateMode, opt => opt.MapFrom(src =>
          src.Discount == null ? (DiscountDateMode?)null : src.Discount.DiscountDateMode))

      .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src =>
          src.Worker != null
              ? src.Worker.WorkerName ?? string.Empty
              : string.Empty))

      .ForMember(dest => dest.DiscountCode, opt => opt.MapFrom(src =>
          src.Discount != null
              ? src.Discount.DiscountCode ?? string.Empty
              : string.Empty))

      .ForMember(dest => dest.DiscountAmount, opt => opt.MapFrom(src =>
          src.Discount != null
              ? src.Discount.DiscountAmount
              : 0))

      .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src =>
          src.Worker != null && src.Worker.Person != null
              ? ((src.Worker.Person.FirstName ?? string.Empty) + " " +
                 (src.Worker.Person.LastName ?? string.Empty)).Trim()
              : string.Empty))

      .ForMember(dest => dest.AdminFullName, opt => opt.MapFrom(src =>
          src.Admin != null && src.Admin.Person != null
              ? ((src.Admin.Person.FirstName ?? string.Empty) + " " +
                 (src.Admin.Person.LastName ?? string.Empty)).Trim()
              : string.Empty));

            CreateMap<Discount, DiscountVM>()

    .ForMember(dest => dest.IsActive, opt => opt.MapFrom(src =>
        src.IsActive && (src.DiscountDateMode == DiscountDateMode.Booking
            ? src.EndDate.Date >= DateTime.Today
            : src.StartDate <= DateTime.Now && src.EndDate >= DateTime.Now)))

    .ForMember(dest => dest.IsExpired, opt => opt.MapFrom(src =>
        src.DiscountDateMode == DiscountDateMode.Booking
            ? src.EndDate.Date < DateTime.Today
            : src.EndDate < DateTime.Now))

    .ForMember(dest => dest.AssignmentCount, opt => opt.MapFrom(src =>
        src.DiscountAssignments != null
            ? src.DiscountAssignments.Count(x =>
                x.AdminId.HasValue || x.WorkerId.HasValue)
            : 0))

    .ForMember(dest => dest.CustomerCount, opt => opt.MapFrom(src =>
        src.CustomerDiscounts != null
            ? src.CustomerDiscounts.Count
            : 0))

    .ForMember(dest => dest.ServiceCount, opt => opt.MapFrom(src =>
        src.ServiceDiscounts != null
            ? src.ServiceDiscounts.Count
            : 0))

    .ForMember(dest => dest.WorkerIds, opt => opt.MapFrom(src =>
        src.DiscountAssignments != null
            ? src.DiscountAssignments
                .Where(x => x.WorkerId.HasValue)
                .Select(x => x.WorkerId.Value)
                .ToList()
            : new List<long>()))

    .ForMember(dest => dest.CustomerIds, opt => opt.MapFrom(src =>
        src.CustomerDiscounts != null
            ? src.CustomerDiscounts
                .Select(x => x.CustomerId)
                .ToList()
            : new List<long>()))

    .ForMember(dest => dest.ServiceIds, opt => opt.MapFrom(src =>
        src.ServiceDiscounts != null
            ? src.ServiceDiscounts
                .Select(x => x.ServiceManagementId)
                .ToList()
            : new List<long>()));

            CreateMap<ServiceDiscount, ServiceDiscountVM>()
     .ForMember(dest => dest.DiscountDateMode, opt => opt.MapFrom(src =>
         src.Discount == null ? (DiscountDateMode?)null : src.Discount.DiscountDateMode))

     .ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src =>
         src.Worker != null
             ? src.Worker.WorkerName ?? string.Empty
             : string.Empty))

     .ForMember(dest => dest.DiscountCode, opt => opt.MapFrom(src =>
         src.Discount != null
             ? src.Discount.DiscountCode ?? string.Empty
             : string.Empty))

     .ForMember(dest => dest.DiscountAmount, opt => opt.MapFrom(src =>
         src.Discount != null
             ? src.Discount.DiscountAmount
             : 0))

     .ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src =>
         src.Worker != null && src.Worker.Person != null
             ? ((src.Worker.Person.FirstName ?? string.Empty) + " " +
                (src.Worker.Person.LastName ?? string.Empty)).Trim()
             : string.Empty))

     .ForMember(dest => dest.AdminFullName, opt => opt.MapFrom(src =>
         src.Admin != null && src.Admin.Person != null
             ? ((src.Admin.Person.FirstName ?? string.Empty) + " " +
                (src.Admin.Person.LastName ?? string.Empty)).Trim()
             : string.Empty))

     .ForMember(dest => dest.ServiceTitle, opt => opt.MapFrom(src =>
         src.ServiceManagement != null
             ? src.ServiceManagement.ServiceName ?? string.Empty
             : string.Empty));

            CreateMap<ServiceOption, ServiceOptionVM>()
                .ForMember(dest => dest.ServiceName, opt => opt.MapFrom(src => src.ServiceManagement.ServiceName));
            CreateMap<ServiceOptionValue, ServiceOptionValueVM>()
                .ForMember(dest => dest.OptionName, opt => opt.MapFrom(src => src.ServiceOption.OptionName));
            CreateMap<WorkerServicePriceVariant, WorkerServicePriceVariantVM>()
                .ForMember(dest => dest.OptionValueIDs, opt => opt.MapFrom(src =>
                    src.OptionValues.Select(x => x.ServiceOptionValueID).ToList()))
                .ForMember(dest => dest.OptionSummary, opt => opt.MapFrom(src =>
                    string.Join("، ", src.OptionValues
                        .OrderBy(x => x.ServiceOptionValue.ServiceOption.SortOrder)
                        .ThenBy(x => x.ServiceOptionValue.SortOrder)
                        .Select(x => x.ServiceOptionValue.ServiceOption.OptionName + ": " + x.ServiceOptionValue.ValueName))));
            CreateMap<WorkerServicePriceVariantPriceDto, WorkerServicePriceVariantPriceVM>();
            CreateMap<WorkerServiceWithDiscountDto, WorkerServiceVM>()
 
  ;

            CreateMap<WorkerDTO, WorkerVM>()
.ForMember(dest => dest.JobTypeTitle, opt => opt.MapFrom(src => src.JobType.JobTitle))
.ForMember(dest => dest.PersonFirstName, opt => opt.MapFrom(src => src.Person.FirstName))
.ForMember(dest => dest.PersonLastName, opt => opt.MapFrom(src => src.Person.LastName))
.ForMember(dest => dest.PersonNationalCode, opt => opt.MapFrom(src => src.Person.NaCode))
.ForMember(dest => dest.PersonPhoneNumber, opt => opt.MapFrom(src => src.Person.PhoneNumber))
.ForMember(dest => dest.PersonIsActive, opt => opt.MapFrom(src => src.Person.IsActive))
.ForMember(dest => dest.Gender, opt => opt.MapFrom(src => src.Person.Gender))
.ForMember(dest => dest.Email, opt => opt.MapFrom(src => src.Person.Email))
.ForMember(dest => dest.DateOfBirth, opt => opt.MapFrom(src => src.Person.DateOfBirth))
.ForMember(dest => dest.AddressID, opt => opt.MapFrom(src => src.Person.AddressID))
.ForMember(dest => dest.CityID, opt => opt.MapFrom(src => src.Person.Address != null ? src.Person.Address.CityID : (long?)null))
.ForMember(dest => dest.AddressLocationHorizentalPoint, opt => opt.MapFrom(src => src.Person.Address.AddressLocationHorizentalPoint))
.ForMember(dest => dest.AddressLocationVerticalPoint, opt => opt.MapFrom(src => src.Person.Address.AddressLocationVerticalPoint))
.ForMember(dest => dest.AddressStreet, opt => opt.MapFrom(src => src.Person.Address.AddressStreet))
.ForMember(dest => dest.AddressPostalCode, opt => opt.MapFrom(src => src.Person.Address.AddressPostalCode))
  .ForMember(dest => dest.ServiceNames,
        opt => opt.MapFrom(src => src.WorkerServices
            .Where(x => x.ServiceManagement != null &&
                        !string.IsNullOrWhiteSpace(x.ServiceManagement.ServiceName))
            .Select(x => x.ServiceManagement.ServiceName)
            .Distinct()
            .ToList()));
            ;
            CreateMap<Address, AddressVM>()
                          .ForMember(dest => dest.CityName, opt => opt.MapFrom(src => src.City.CityName))
;

            CreateMap<Admin, AdminVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
           ;

            CreateMap<Register, RegisterVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
      ;

            CreateMap<Login, LoginVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
           ;

            CreateMap<CustomerDTO, CustomerVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
.ForMember(dest => dest.FirstName, opt => opt.MapFrom(src => src.Person.FirstName))
.ForMember(dest => dest.LastName, opt => opt.MapFrom(src => src.Person.LastName))
.ForMember(dest => dest.PhoneNumber, opt => opt.MapFrom(src => src.Person.PhoneNumber))
.ForMember(dest => dest.Email, opt => opt.MapFrom(src => src.Person.Email))
.ForMember(dest => dest.NaCode, opt => opt.MapFrom(src => src.Person.NaCode))
.ForMember(dest => dest.Gender, opt => opt.MapFrom(src => src.Person.Gender))
.ForMember(dest => dest.IsActive, opt => opt.MapFrom(src => src.Person.IsActive))
.ForMember(dest => dest.DateOfBirth, opt => opt.MapFrom(src => src.Person.DateOfBirth))
.ForMember(dest => dest.AddressID, opt => opt.MapFrom(src => src.Person.AddressID))
.ForMember(dest => dest.CityID, opt => opt.MapFrom(src => src.Person.Address != null ? src.Person.Address.CityID : (long?)null))
.ForMember(dest => dest.CityName, opt => opt.MapFrom(src => src.Person.Address != null && src.Person.Address.City != null ? src.Person.Address.City.CityName : ""))
.ForMember(dest => dest.AddressStreet, opt => opt.MapFrom(src => src.Person.Address != null ? src.Person.Address.AddressStreet : ""))
.ForMember(dest => dest.AddressPostalCode, opt => opt.MapFrom(src => src.Person.Address != null ? src.Person.Address.AddressPostalCode : ""))
.ForMember(dest => dest.CustomerDescription, opt => opt.MapFrom(src => src.Description))
           ;
            CreateMap<City, CityVM>();
            CreateMap<ExpenseCategory, ExpenseCategoryVM>()
                .ForMember(dest => dest.OwnerWorkerName, opt => opt.MapFrom(src => src.OwnerWorker != null ? src.OwnerWorker.WorkerName : ""));
            CreateMap<Expense, ExpenseVM>()
                .ForMember(dest => dest.OwnerWorkerName, opt => opt.MapFrom(src => src.OwnerWorker != null ? src.OwnerWorker.WorkerName : ""))
                .ForMember(dest => dest.ExpenseCategoryName, opt => opt.MapFrom(src => src.ExpenseCategory != null ? src.ExpenseCategory.Name : ""));
            CreateMap<JobType, JobTypeVM>().ForMember(dest => dest.RoleName, opt => opt.MapFrom(src => src.Role.Name))
          ;
            CreateMap<Role, RoleVM>();
            CreateMap<Setting, SettingVM>()
.ForMember(dest => dest.ParentKey, opt => opt.MapFrom(src => src.Parent != null ? src.Parent.Key : ""))
.ForMember(dest => dest.ChildrenCount, opt => opt.MapFrom(src => src.Children != null ? src.Children.Count : 0));
            CreateMap<Person, PersonVM>().ForMember(dest => dest.RoleName, opt => opt.MapFrom(src => src.Role.Name))
          ;

            CreateMap<ServiceManagementDTO, ServiceManagementVM>();
            CreateMap<MTPermissionCenter_Permission, PermissionVM>();


            CreateMap<Notification, NotificationVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
          ;

            CreateMap<WorkerServiceFollowUpSetting, WorkerServiceFollowUpSettingVM>()
.ForMember(dest => dest.ServiceName, opt => opt.MapFrom(src => src.ServiceManagement != null ? src.ServiceManagement.ServiceName : ""))
.ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker != null ? src.Worker.WorkerName : ""))
.ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker != null && src.Worker.Person != null ? src.Worker.Person.FirstName + " " + src.Worker.Person.LastName : ""));

            CreateMap<BookingScheduledMessage, BookingScheduledMessageVM>()
.ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Customer.Person.FirstName + " " + src.Customer.Person.LastName))
.ForMember(dest => dest.CustomerPhoneNumber, opt => opt.MapFrom(src => src.Customer.Person.PhoneNumber))
.ForMember(dest => dest.WorkshopName, opt => opt.MapFrom(src => src.Worker.WorkerName))
.ForMember(dest => dest.WorkerName, opt => opt.MapFrom(src => src.Worker.Person.FirstName + " " + src.Worker.Person.LastName))
.ForMember(dest => dest.ServiceName, opt => opt.MapFrom(src => src.ServiceManagement != null ? src.ServiceManagement.ServiceName : ""))
.ForMember(dest => dest.FollowUpSettingIsActive, opt => opt.MapFrom(src => src.WorkerServiceFollowUpSetting != null && src.WorkerServiceFollowUpSetting.IsActive))
.ForMember(dest => dest.BookingDate, opt => opt.MapFrom(src => src.Booking.BookingDate))
.ForMember(dest => dest.MessageTypeTitle, opt => opt.MapFrom(src => src.MessageType == 1 ? "مراقبت بعد از خدمت" : src.MessageType == 2 ? "یادآوری ترمیم" : "نامشخص"))
.ForMember(dest => dest.StatusTitle, opt => opt.MapFrom(src => src.Status == 0 ? "در انتظار" : src.Status == 1 ? "ارسال شده" : src.Status == 2 ? "ناموفق" : src.Status == 3 ? "لغو شده" : "نامشخص"));


            CreateMap<SMSMessage, SMSMessageVM>()
.ForMember(dest => dest.PersonFullName, opt => opt.MapFrom(src => src.Person.FirstName + " " + src.Person.LastName))
          ;

            CreateMap<MTPermissionCenter_PermissionRole, PermissionRoleVM>()
.ForMember(dest => dest.PermissionName, opt => opt.MapFrom(src => src.Permission.Name))
.ForMember(dest => dest.RouteName, opt => opt.MapFrom(src => src.Permission.Routename))
.ForMember(dest => dest.PermissionType, opt => opt.MapFrom(src => src.Permission.PermissionType));

            CreateMap<MTPermissionCenter_UserPermission, UserPermissionVM>()
.ForMember(dest => dest.PermissionName, opt => opt.MapFrom(src => src.Permission.Name))
.ForMember(dest => dest.RouteName, opt => opt.MapFrom(src => src.Permission.Routename))
.ForMember(dest => dest.PermissionType, opt => opt.MapFrom(src => src.Permission.PermissionType));
        }
    }

}
