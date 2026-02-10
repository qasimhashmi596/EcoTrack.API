using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class ExpiryAlert
    {
        [Key]
        public int AlertId { get; set; }

        [Required]
        [ForeignKey("InventoryItem")]
        public int ItemId { get; set; }

        [Required]
        [MaxLength(200)]
        //[ForeignKey("InventoryItem")]
        public string ItemName { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string BatchNumber { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string Barcode { get; set; }

        [Required]
        //[ForeignKey("InventoryItem")]
        public int Quantity { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string UnitOfMeasure { get; set; } = "Unit";


        [Required]
        public DateTime ExpiryDate { get; set; }
        [Required]  
        public DateTime ManufactureDate { get; set; }


        [Required]
        public int DaysUntilExpiry { get; set; }

        [Required]
        [MaxLength(20)]
        public string AlertLevel { get; set; } // Critical, Warning, Info

        [Required]
        public DateTime AlertGeneratedDate { get; set; } = DateTime.UtcNow;

        public DateTime? AlertSentDate { get; set; }

        public bool IsRead { get; set; } = false;

        public bool IsResolved { get; set; } = false;

        [ForeignKey("ResolvedBy")]
        public int? ResolvedByUserId { get; set; }

        public DateTime? ResolutionDate { get; set; }

        [MaxLength(500)]
        public string ResolutionNotes { get; set; }

        // Navigation properties
        public virtual InventoryItem InventoryItem { get; set; }
        public virtual User ResolvedBy { get; set; }
    }

    public class ExpiryAlertDto
    {
        public int AlertId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; }


        
        public string BatchNumber { get; set; }
       
        public string Barcode { get; set; }

        public int Quantity { get; set; }
        public string UnitOfMeasure { get; set; } = "Unit";
        public DateTime ExpiryDate { get; set; }
        public DateTime ManufactureDate { get; set; }   
        public int DaysUntilExpiry { get; set; }
        public string AlertLevel { get; set; }
        public bool IsRead { get; set; }
        public bool IsResolved { get; set; }
    }
}