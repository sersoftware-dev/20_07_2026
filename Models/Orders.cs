﻿using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;

namespace EyemekpazariCore.Models
{
    public class Orders
    {
        [Key] public int Id { get; set; }
        public int CustomerId { get; set; }

        // Yeni sütun: Veritabanına ekleyeceğimiz ID alanı
        public int? CustomerAddressId { get; set; }

        public int RestaurantId { get; set; }
        public int PaymentMethodId { get; set; }
        public int OrderStatusId { get; set; }
        [Column(TypeName = "decimal(18, 2)")]
        public decimal TotalPrice { get; set; }
        public string? Status { get; set; }
        public string? CustomerNote { get; set; }
        [Column(TypeName = "decimal(18, 2)")]
        public decimal? CommissionAmount { get; set; }
        public System.DateTime CreatedDate { get; set; }

        // Navigation Properties
        [ForeignKey("CustomerAddressId")] // Bu ID ile aşağıdaki özelliği bağlıyoruz
        public virtual CustomerAddresses? CustomerAddress { get; set; }

        [ForeignKey("CustomerId")] public virtual Customers? Customer { get; set; }

        public virtual Restaurants2? Restaurant { get; set; }

        [ForeignKey("PaymentMethodId")] 
        public virtual PaymentMethods2? PaymentMethods { get; set; }

        public virtual ICollection<OrderItems> OrderItems { get; set; }

        public Orders()
        {
            OrderItems = new HashSet<OrderItems>();
        }
    }
}