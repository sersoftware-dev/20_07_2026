using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyemekpazariCore.Models
{
    public class OrderItems
    {
        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }
        public int MenuId { get; set; } 
        public int Quantity { get; set; }   
        [Column(TypeName = "decimal(18, 2)")]
        public decimal Price { get; set; }
        // public string? Notes { get; set; } // HATA: Bu alan veritabanında bulunmuyor, bu yüzden kaldırılmalı.

        [ForeignKey("OrderId")]
        public virtual Orders? Order { get; set; }

        [ForeignKey("MenuId")]
        public virtual Menus? Menu { get; set; }

        public virtual ICollection<OrderItemOption> OrderItemOptions { get; set; }

        public OrderItems()
        {
            OrderItemOptions = new HashSet<OrderItemOption>();
        }
    }
}