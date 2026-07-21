using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace EyemekpazariCore.Models
{
    public class Customers
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string MobilePhone { get; set; }

        public bool Status { get; set; } = true; // DEFAULT ((1)) karşılığı

        public DateTime CreatedDate { get; set; } = DateTime.Now;

        public string? Email { get; set; }
        public DateTime? Birthdate { get; set; }
        public string? Password { get; set; }
        public bool CampaignEmailOptIn { get; set; } = false;
        public bool CampaignSmsOptIn { get; set; } = false;

        public virtual ICollection<CustomerAddresses> customerAddresses { get; set; } = new List<CustomerAddresses>();
        /*public int ProvinceId { get; set; }
        public int DistrictId { get; set; }
        public int NeighborhoodId { get; set; }
        public string AddressDetail { get; set; }
 
        public string StreetName  { get; set; }
 
        public string BuildingNo { get; set; }
 
        public string FloorNo { get; set; }
 
        public string ApartmentNo { get; set; }
 
        public string? AvenueName { get; set; }
 
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }*/
    }
}