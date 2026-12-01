using Domain;
using System.ComponentModel.DataAnnotations;

namespace NobatPlusAPI.Models.Public
{
    public class GetIdListRequestBody
    {
        [Display(Name = "شناسه ها")]
        public List<long> IdList { get; set; } = new List<long>();
    }
}
