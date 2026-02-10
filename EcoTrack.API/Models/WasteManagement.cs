using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class WasteRecord
    {
        [Key]
        public int WasteId { get; set; }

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
        public int QuantityWasted { get; set; }
       
        [Required]
       // [ForeignKey("InventoryItem")]
        public string UnitOfMeasure { get; set; } = "Unit";

        [Required]
        public decimal TotalValue { get; set; }

        [Required]
        [MaxLength(50)]
        public string WasteReason { get; set; } // Expired, Damaged, Spoiled, etc.

        [MaxLength(500)]
        public string ReasonDetails { get; set; }

        [Required]
        public DateTime WasteDate { get; set; } = DateTime.UtcNow;

        [ForeignKey("RecordedBy")]
        public int RecordedByUserId { get; set; }

        [MaxLength(100)]
        public string DisposalMethod { get; set; } // Recycle, Compost, Landfill, Donation

        // Navigation properties
        public virtual InventoryItem InventoryItem { get; set; }
        public virtual User RecordedBy { get; set; }
    }

    public class WasteAnalytics
    {
        [Key]
        public int AnalyticsId { get; set; }

        [Required]
        public DateTime AnalyticsDate { get; set; }

        [Required]
        [MaxLength(50)]
        public string Period { get; set; } // Daily, Weekly, Monthly

        public int TotalWasteCount { get; set; }

        public decimal TotalWasteValue { get; set; }

        public int ExpiredItemsCount { get; set; }

        public int DamagedItemsCount { get; set; }

        [MaxLength(50)]
        public string TopWasteCategory { get; set; }

        public DateTime GeneratedDate { get; set; } = DateTime.UtcNow;
    }

    public class WasteRecordDto
    {
        public int WasteId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; }

        


        public string BatchNumber { get; set; }

        public string Barcode { get; set; }
        public int QuantityWasted { get; set; }
        public string UnitOfMeasure { get; set; } ="Unit";
        public decimal TotalValue { get; set; }
        public string WasteReason { get; set; }
        public string ReasonDetails { get; set; }
        public string DisposalMethod { get; set; }
    }
}