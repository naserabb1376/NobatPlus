using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Domains;

namespace NobatPlusDATA.ViewModels
{
    public class CustomerDiscountVM : BaseEntity
    {
        public string WorkerName { get; set; }
        public string WorkshopName { get; set; }
        public string CustomerName { get; set; }
        public string DiscountCode { get; set; }
        public int DiscountAmount { get; set; }
        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public NobatPlusDATA.Domain.DiscountDateMode? DiscountDateMode { get; set; }

    }
}
