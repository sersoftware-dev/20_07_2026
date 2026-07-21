using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyemekpazariCore.Models
{
    [Table("CustomerFavorites")]
    public class CustomerFavorites
    {
        [Key]
        public int Id { get; set; }
        
        public int CustomerId { get; set; }
        
        public int RestaurantId { get; set; }
    }
}
