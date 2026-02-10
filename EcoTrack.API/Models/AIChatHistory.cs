
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class AIChatHistory
    {
        [Key]
        public int ChatId { get; set; }

        public int? UserId { get; set; } // Nullable for anonymous users

        [Required]
        [StringLength(50)]
        public string SessionId { get; set; }

        [Required]
        [StringLength(20)]
        public string ChatType { get; set; } // "inventory", "waste", "sales", "general"

        [Required]
        public string UserMessage { get; set; }

        [Required]
        public string AssistantResponse { get; set; }

        public string Intent { get; set; } // Detected intent: "stock_query", "waste_analysis", "forecast_request", etc.

        public string Entities { get; set; } // JSON string of extracted entities

        [Column(TypeName = "decimal(18,2)")]
        public decimal? ConfidenceScore { get; set; }

        [Required]
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        public string UserFeedback { get; set; } // "helpful", "not_helpful", null

        public string Metadata { get; set; } // Additional metadata in JSON format

        // Navigation property
        [ForeignKey("UserId")]
        public virtual User User { get; set; }
    }
}

namespace EcoTrack.API.Models
{
    public enum ChatIntent
    {
        StockQuery,
        WasteAnalysis,
        SalesForecast,
        ExpiryAlert,
        ReorderSuggestion,
        GeneralHelp,
        ReportGeneration,
        TrendAnalysis,
        OptimizationTip
    }

    public enum ChatFeedback
    {
        Helpful,
        NotHelpful,
        Neutral
    }
}