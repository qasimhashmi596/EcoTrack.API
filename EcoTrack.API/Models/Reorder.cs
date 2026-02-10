using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class Reorder
    {
        [Key]
        public int ReorderId { get; set; }

        [Required]
        [ForeignKey("InventoryItem")]
        public int ItemId { get; set; }
        [Required]
       // [ForeignKey("InventoryItem")]
        [MaxLength(200)]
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
        public int SuggestedQuantity { get; set; }

        [Required]
        public decimal EstimatedCost { get; set; }

        [Required]
        public DateTime SuggestedDate { get; set; } = DateTime.UtcNow;

        [Required]
        [MaxLength(20)]
        public string Priority { get; set; } // High, Medium, Low

        public bool IsApproved { get; set; } = false;

        [ForeignKey("ApprovedBy")]
        public int? ApprovedByUserId { get; set; }

        public DateTime? ApprovalDate { get; set; }

        public bool IsOrdered { get; set; } = false;

        public DateTime? OrderDate { get; set; }

        [MaxLength(500)]
        public string OrderNotes { get; set; }

        public int? PurchaseOrderNumber { get; set; }

        public DateTime? ExpectedDeliveryDate { get; set; }

        // Navigation properties
        public virtual InventoryItem InventoryItem { get; set; }
        public virtual User ApprovedBy { get; set; }
    }

    public class ReorderDto
    {
        public int ReorderId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; }


        public string BatchNumber { get; set; }
       
        public string Barcode { get; set; }
        public int Quantity { get; set; }   
        public string UnitOfMeasure { get; set; }="Unit";

        public int SuggestedQuantity { get; set; }
        public decimal EstimatedCost { get; set; }
        public string Priority { get; set; }
        public bool IsApproved { get; set; }
        public bool IsOrdered { get; set; }
        public string OrderNotes { get; set; }
        public int? PurchaseOrderNumber { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
    }
}