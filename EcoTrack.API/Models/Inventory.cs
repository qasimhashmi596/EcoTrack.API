using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class InventoryItem
    {
        [Key]
        public int ItemId { get; set; }

        [Required]
        [MaxLength(200)]
        public string ItemName { get; set; }

        [MaxLength(500)]
        public string Description { get; set; }

        [Required]
        [MaxLength(50)]
        public string Category { get; set; }

        [Required]
        public decimal UnitPrice { get; set; }

        [Required]
        public int Quantity { get; set; }
        [Required]
        public string UnitOfMeasure { get; set; } = "Unit";

       // public int ReorderLevel { get; set; }

        [Required]
        public DateTime ExpiryDate { get; set; }
        [Required]
        public DateTime ManufactureDate { get; set; }   

        [Required]
        public DateTime AddedDate { get; set; } = DateTime.UtcNow;

        public DateTime? LastUpdated { get; set; }

        [MaxLength(50)]
        public string Supplier { get; set; }

        [MaxLength(100)]
        public string Location { get; set; }
        [Required]
        public string BatchNumber { get; set; }
        [Required]
        public string Barcode { get; set; }

        public bool IsActive { get; set; } = true;

        // Navigation property
        public virtual ICollection<StockMovement> StockMovements { get; set; }
    }

    public class InventoryDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }

        public string UnitOfMeasure { get; set; } = "Unit";
       // public int ReorderLevel { get; set; }
        public DateTime ExpiryDate { get; set; }
        public DateTime ManufactureDate { get; set; }   
        public string Supplier { get; set; }
        public string Location { get; set; }
        public string BatchNumber { get; set; }
        public string Barcode { get; set; }
    }
}