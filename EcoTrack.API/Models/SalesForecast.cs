using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class SalesForecast
    {
        [Key]
        public int ForecastId { get; set; }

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
        //[ForeignKey("InventoryItem")]
        public int Quantity { get; set; }
        [Required]
        //[ForeignKey("InventoryItem")]
        public string UnitOfMeasure { get; set; } = "Unit";

        [Required]
        public DateTime ForecastDate { get; set; }

        [Required]
        [MaxLength(20)]
        public string Period { get; set; } // Daily, Weekly, Monthly

        [Required]
        public int PredictedSales { get; set; }

        public decimal ConfidenceLevel { get; set; }

        public int ActualSales { get; set; }

        public decimal AccuracyPercentage { get; set; }

        [Required]
        public DateTime GeneratedDate { get; set; } = DateTime.UtcNow;

        [MaxLength(500)]
        public string FactorsConsidered { get; set; }

        // Navigation property
        public virtual InventoryItem InventoryItem { get; set; }
    }

    public class SalesForecastDto
    {
        public int ForecastId { get; set; }
        public int ItemId { get; set; }

        public string ItemName { get; set; }
        public string BatchNumber { get; set; }
      
        public string Barcode { get; set; }
        public int Quantity { get; set; }   
        public string UnitOfMeasure { get; set; }   = " Unit";
        public DateTime ForecastDate { get; set; }
        public string Period { get; set; }
        public int PredictedSales { get; set; }
        public decimal ConfidenceLevel { get; set; }
        public int ActualSales { get; set; }
        public decimal AccuracyPercentage { get; set; }
        public string FactorsConsidered { get; set; }
    }
}