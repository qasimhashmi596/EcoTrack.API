using Microsoft.ML.Data;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoTrack.API.Models
{
    public class ChatConversation
    {
        [Key]
        public int ConversationId { get; set; }

        [Required]
        [ForeignKey("User")]
        public int UserId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Title { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastActivity { get; set; }

        public bool IsActive { get; set; } = true;

        // Navigation property
        public virtual User User { get; set; }
        public virtual ICollection<ChatMessage> Messages { get; set; }
    }

    public class ChatMessage
    {
        [Key]
        public int MessageId { get; set; }

        [Required]
        [ForeignKey("ChatConversation")]
        public int ConversationId { get; set; }

        [Required]
        [MaxLength(20)]
        public string Role { get; set; } // user, assistant, system

        [Required]
        public string Content { get; set; }

        [Required]
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        [MaxLength(50)]
        public string MessageType { get; set; } // text, query, report, suggestion

        public string ContextData { get; set; } // JSON data for context

        // Navigation property
        public virtual ChatConversation Conversation { get; set; }
    }

    public class ChatbotConfig
    {
        [Key]
        public int ConfigId { get; set; }

        [Required]
        [MaxLength(50)]
        public string ConfigKey { get; set; }

        public string ConfigValue { get; set; }

        [MaxLength(500)]
        public string Description { get; set; }

        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }

    public class ChatbotTrainingData
    {
        [Key]
        public int TrainingId { get; set; }

        [Required]
        [MaxLength(200)]
        public string UserQuery { get; set; }

        [Required]
        public string AssistantResponse { get; set; }

        [Required]
        [MaxLength(50)]
        public string Intent { get; set; } // inventory, waste, forecast, etc.

        [MaxLength(500)]
        public string Entities { get; set; } // JSON entities extracted

        public int UsageCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastUsed { get; set; }

        public bool IsActive { get; set; } = true;
    }

    // DTOs
    public class ChatMessageDto
    {
        public string Message { get; set; }
        public int? ConversationId { get; set; }
        public string MessageType { get; set; } = "text";
    }

    public class ChatResponseDto
    {
        public int MessageId { get; set; }
        public int ConversationId { get; set; }
        public string Response { get; set; }
        public string MessageType { get; set; }
        public object Data { get; set; }
        public List<string> Suggestions { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public class ConversationDto
    {
        public int ConversationId { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastActivity { get; set; }
        public List<ChatMessageDto> Messages { get; set; }
    }

    public class IntentPrediction
    {
        [ColumnName("PredictedLabel")]
        public string Intent { get; set; }

        [ColumnName("Score")]
        public float[] Scores { get; set; }
    }
}