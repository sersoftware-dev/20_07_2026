using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyemekpazariCore.Models
{
    [Table("MenuOptions")]
    public class MenuOptions
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("MenuOptionGroup")]
        public int MenuOptionGroupId { get; set; }

        public string OptionName { get; set; }

        [Column(TypeName = "decimal(18, 2)")]
        public decimal PriceAdjustment { get; set; }

        public bool IsDefault { get; set; }

        public int DisplayOrder { get; set; }

        // Navigation Property
        public virtual MenuOptionGroups MenuOptionGroup { get; set; }
        
        public virtual ICollection<OrderItemOption> OrderItemOptions { get; set; }

        public MenuOptions()
        {
            OrderItemOptions = new HashSet<OrderItemOption>();
        }
    }
}
