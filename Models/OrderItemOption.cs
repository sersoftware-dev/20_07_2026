using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyemekpazariCore.Models
{
    [Table("OrderItemOptions")]
    public class OrderItemOption
    {
        [Key]
        public int Id { get; set; }

        public int OrderItemId { get; set; }

        public int MenuOptionId { get; set; }

        public string OptionName { get; set; }

        [Column(TypeName = "decimal(18, 2)")]
        public decimal PriceAdjustment { get; set; }

        [ForeignKey("OrderItemId")]
        public virtual OrderItems OrderItem { get; set; }

        [ForeignKey("MenuOptionId")]
        public virtual MenuOptions MenuOption { get; set; }
    }
}
