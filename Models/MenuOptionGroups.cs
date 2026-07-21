#nullable enable
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EyemekpazariCore.Models
{
    [Table("MenuOptionGroups")]
    public class MenuOptionGroups
    {
        [Key]
        public int Id { get; set; }

        public int MenuId { get; set; }

        public string GroupName { get; set; } = string.Empty;

        public bool IsRequired { get; set; }

        public int? MinSelection { get; set; }

        public int? MaxSelection { get; set; }

        public bool AllowMultipleSelection { get; set; }

        public int DisplayOrder { get; set; }

        // Navigation Properties
        [ForeignKey("MenuId")]
        public virtual Menus? Menu { get; set; }

        public virtual ICollection<MenuOptions>? MenuOptions { get; set; }

        public MenuOptionGroups()
        {
            MenuOptions = new HashSet<MenuOptions>();
        }
    }
}