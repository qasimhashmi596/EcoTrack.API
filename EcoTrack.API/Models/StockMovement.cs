using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class StockMovement
    {
        [Key]
        public int MovementId { get; set; }

        [Required]
        [ForeignKey("InventoryItem")]
        public int ItemId { get; set; }

        [Required]
        //[ForeignKey("InventoryItem")]
        [MaxLength(200)]
        public string ItemName { get; set; }

        [Required]
        //[ForeignKey("InventoryItem")]
        public string BatchNumber { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string Barcode { get; set; }

        [Required]
        [MaxLength(20)]
        public string MovementType { get; set; } // IN, OUT

        [Required]
        //[ForeignKey("InventoryItem")]
        public int Quantity { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string UnitOfMeasure { get; set; } = "Unit";
        [Required]
        public DateTime MovementDate { get; set; } = DateTime.UtcNow;

        [MaxLength(100)]
        public string Reference { get; set; } // PO Number, Sale ID, etc.

        [MaxLength(500)]
        public string Notes { get; set; }

        [ForeignKey("PerformedBy")]
        public int PerformedByUserId { get; set; }

        public decimal UnitPriceAtMovement { get; set; }

        public decimal TotalValue { get; set; }

        // Navigation properties
        public virtual InventoryItem InventoryItem { get; set; }
        public virtual User PerformedBy { get; set; }
    }

    public class StockMovementDto
    {
        public int MovementId { get; set; }
        public int ItemId { get; set; }

        public string ItemName { get; set; }


        public string BatchNumber { get; set; }

        public string Barcode { get; set; }
        public string MovementType { get; set; }
        public int Quantity { get; set; }
        public string UnitOfMeasure { get; set; }   ="Unit";    
        public string Reference { get; set; }
        public string Notes { get; set; }
        public decimal UnitPriceAtMovement { get; set; }
        public DateTime MovementDate { get; set; } // Add this line
    }
}