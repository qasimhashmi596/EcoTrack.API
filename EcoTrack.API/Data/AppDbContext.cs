


using Microsoft.EntityFrameworkCore;
using EcoTrack.API.Models;
using System.Text.Json;

namespace EcoTrack.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<InventoryItem> InventoryItems { get; set; }
        public DbSet<ExpiryAlert> ExpiryAlerts { get; set; }
        public DbSet<WasteRecord> WasteRecords { get; set; }
        public DbSet<WasteAnalytics> WasteAnalytics { get; set; }
        public DbSet<StockMovement> StockMovements { get; set; }
        public DbSet<SalesForecast> SalesForecasts { get; set; }
        public DbSet<Reorder> Reorders { get; set; }
        public DbSet<ChatConversation> ChatConversations { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<ChatbotConfig> ChatbotConfigs { get; set; }
        public DbSet<ChatbotTrainingData> ChatbotTrainingData { get; set; }
        public DbSet<AIChatHistory> AIChatHistories { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User configuration
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Username)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // InventoryItem configuration
            modelBuilder.Entity<InventoryItem>()
                .HasIndex(i => i.ItemName);

            modelBuilder.Entity<InventoryItem>()
                .HasIndex(i => i.Category);

            modelBuilder.Entity<InventoryItem>()
                .HasIndex(i => i.ExpiryDate);

            modelBuilder.Entity<InventoryItem>()
                .HasIndex(i => i.Barcode)
                .IsUnique();

            // AIChatHistory configuration
            modelBuilder.Entity<AIChatHistory>()
                .HasIndex(a => a.SessionId);

            modelBuilder.Entity<AIChatHistory>()
                .HasIndex(a => a.Timestamp);

            modelBuilder.Entity<AIChatHistory>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            // ExpiryAlert relationships
            modelBuilder.Entity<ExpiryAlert>()
                .HasOne(e => e.InventoryItem)
                .WithMany()
                .HasForeignKey(e => e.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ExpiryAlert>()
                .HasOne(e => e.ResolvedBy)
                .WithMany()
                .HasForeignKey(e => e.ResolvedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // WasteRecord relationships
            modelBuilder.Entity<WasteRecord>()
                .HasOne(w => w.InventoryItem)
                .WithMany()
                .HasForeignKey(w => w.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<WasteRecord>()
                .HasOne(w => w.RecordedBy)
                .WithMany()
                .HasForeignKey(w => w.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);







            /////



            modelBuilder.Entity<InventoryItem>()
       .Property(i => i.UnitPrice)
       .HasColumnType("decimal(18,2)");

            // 2. WasteRecord
            modelBuilder.Entity<WasteRecord>()
                .Property(w => w.TotalValue)
                .HasColumnType("decimal(18,2)");

            // 3. WasteAnalytics
            modelBuilder.Entity<WasteAnalytics>()
                .Property(w => w.TotalWasteValue)
                .HasColumnType("decimal(18,2)");

            // 4. StockMovement
            modelBuilder.Entity<StockMovement>()
                .Property(s => s.UnitPriceAtMovement)
                .HasColumnType("decimal(18,2)");

            modelBuilder.Entity<StockMovement>()
                .Property(s => s.TotalValue)
                .HasColumnType("decimal(18,2)");

            // 5. SalesForecast
            modelBuilder.Entity<SalesForecast>()
                .Property(s => s.ConfidenceLevel)
                .HasColumnType("decimal(5,2)"); // Percentage: 0.00 to 100.00

            modelBuilder.Entity<SalesForecast>()
                .Property(s => s.AccuracyPercentage)
                .HasColumnType("decimal(5,2)");

            // 6. Reorder
            modelBuilder.Entity<Reorder>()
                .Property(r => r.EstimatedCost)
                .HasColumnType("decimal(18,2)");

            // 7. AIChatHistory
            modelBuilder.Entity<AIChatHistory>()
                .Property(a => a.ConfidenceScore)
                .HasColumnType("decimal(5,4)"); // Score: 0.0000 to 1.0000












            ////



            // StockMovement relationships
            modelBuilder.Entity<StockMovement>()
                .HasOne(s => s.InventoryItem)
                .WithMany(i => i.StockMovements)
                .HasForeignKey(s => s.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StockMovement>()
                .HasOne(s => s.PerformedBy)
                .WithMany()
                .HasForeignKey(s => s.PerformedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // SalesForecast relationships
            modelBuilder.Entity<SalesForecast>()
                .HasOne(s => s.InventoryItem)
                .WithMany()
                .HasForeignKey(s => s.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // Reorder relationships
            modelBuilder.Entity<Reorder>()
                .HasOne(r => r.InventoryItem)
                .WithMany()
                .HasForeignKey(r => r.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Reorder>()
                .HasOne(r => r.ApprovedBy)
                .WithMany()
                .HasForeignKey(r => r.ApprovedByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // ChatConversation relationships
            modelBuilder.Entity<ChatConversation>()
                .HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ChatConversation>()
                .HasIndex(c => c.CreatedAt);

            // ChatMessage relationships
            modelBuilder.Entity<ChatMessage>()
                .HasOne(m => m.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ChatMessage>()
                .HasIndex(m => m.Timestamp);

            // ChatbotConfig configuration
            modelBuilder.Entity<ChatbotConfig>()
                .HasIndex(c => c.ConfigKey)
                .IsUnique();

            // ChatbotTrainingData configuration
            modelBuilder.Entity<ChatbotTrainingData>()
                .HasIndex(t => t.Intent);

            modelBuilder.Entity<ChatbotTrainingData>()
                .HasIndex(t => t.IsActive);

            // Add seed data for chatbot
            modelBuilder.Entity<ChatbotConfig>().HasData(
                new ChatbotConfig
                {
                    ConfigId = 1,
                    ConfigKey = "SystemPrompt",
                    ConfigValue = "You are EcoTrack AI Assistant, a helpful chatbot for inventory and waste management system. You help users manage inventory, track expiry dates, reduce waste, forecast sales, and handle reorders. Provide accurate, concise information and suggest actions when needed.",
                    Description = "System prompt for AI chatbot",
                    LastUpdated = DateTime.UtcNow
                },
                new ChatbotConfig
                {
                    ConfigId = 2,
                    ConfigKey = "Temperature",
                    ConfigValue = "0.3",
                    Description = "AI temperature setting",
                    LastUpdated = DateTime.UtcNow
                },
                new ChatbotConfig
                {
                    ConfigId = 3,
                    ConfigKey = "MaxTokens",
                    ConfigValue = "500",
                    Description = "Maximum response tokens",
                    LastUpdated = DateTime.UtcNow
                },
                new ChatbotConfig
                {
                    ConfigId = 4,
                    ConfigKey = "DefaultIntent",
                    ConfigValue = "GeneralHelp",
                    Description = "Default intent when classification fails",
                    LastUpdated = DateTime.UtcNow
                }
            );

            // Add initial training data
            modelBuilder.Entity<ChatbotTrainingData>().HasData(
                new ChatbotTrainingData
                {
                    TrainingId = 1,
                    UserQuery = "Show me low stock items",
                    AssistantResponse = "I'll retrieve the low stock items for you. Based on reorder levels, here are items that need attention:",
                    Intent = "inventory_query",
                    Entities = JsonSerializer.Serialize(new { action = "show", target = "low_stock" }),
                    UsageCount = 0,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new ChatbotTrainingData
                {
                    TrainingId = 2,
                    UserQuery = "What items are expiring soon?",
                    AssistantResponse = "Let me check items expiring in the next 7 days. Here's what I found:",
                    Intent = "expiry_query",
                    Entities = JsonSerializer.Serialize(new { timeframe = "soon", days = 7 }),
                    UsageCount = 0,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new ChatbotTrainingData
                {
                    TrainingId = 3,
                    UserQuery = "How much waste did we generate this month?",
                    AssistantResponse = "I'll analyze waste records for this month. Here's the waste analytics:",
                    Intent = "waste_query",
                    Entities = JsonSerializer.Serialize(new { period = "month", metric = "waste" }),
                    UsageCount = 0,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new ChatbotTrainingData
                {
                    TrainingId = 4,
                    UserQuery = "Generate sales forecast for next month",
                    AssistantResponse = "I'll generate sales forecasts for the next month based on historical data. Here are the predictions:",
                    Intent = "forecast_request",
                    Entities = JsonSerializer.Serialize(new { period = "next_month", action = "generate" }),
                    UsageCount = 0,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new ChatbotTrainingData
                {
                    TrainingId = 5,
                    UserQuery = "What items should I reorder?",
                    AssistantResponse = "I'll check items below reorder levels. Here are suggested reorders:",
                    Intent = "reorder_suggestion",
                    Entities = JsonSerializer.Serialize(new { action = "suggest", target = "reorders" }),
                    UsageCount = 0,
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                }
            );

            // Add seed data for users and sample inventory
            SeedData(modelBuilder);
        }

        private void SeedData(ModelBuilder modelBuilder)
        {
            // Create password hash for default users
            //CreatePasswordHash("Admin@123", out byte[] passwordHash, out byte[] passwordSalt);

            // Seed default users
            modelBuilder.Entity<User>().HasData(
                new User
                {
                    UserId = 1,
                    Username = "admin",
                    Email = "admin@ecotrack.com",
                    //PasswordHash = passwordHash,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                    //PasswordSalt = passwordSalt,
                    Role = "Admin",
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new User
                {
                    UserId = 2,
                    Username = "manager",
                    Email = "manager@ecotrack.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                    //PasswordSalt = passwordSalt,
                    Role = "Manager",
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                },
                new User
                {
                    UserId = 3,
                    Username = "staff",
                    Email = "staff@ecotrack.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("admin123"),
                    //PasswordSalt = passwordSalt,
                    Role = "User",
                    CreatedAt = DateTime.UtcNow,
                    IsActive = true
                }
            );
            // Add sample sales forecasts
           

            // Seed sample inventory items
            modelBuilder.Entity<InventoryItem>().HasData(
                new InventoryItem
                {
                    ItemId = 1,
                    ItemName = "Organic Apples",
                    Description = "Fresh organic apples",
                    Category = "Fruits",
                    UnitPrice = 2.50m,
                    Quantity = 150,
                    UnitOfMeasure = "kg",
                    //ReorderLevel = 50,
                    ExpiryDate = DateTime.UtcNow.AddDays(30),
                    ManufactureDate = DateTime.UtcNow.AddDays(-30),
                    AddedDate = DateTime.UtcNow,
                    Supplier = "Green Farms",
                    Location = "Cold Storage A1",
                    BatchNumber = "APP20240101",
                    Barcode = "8901234567890",
                    IsActive = true
                },
                new InventoryItem
                {
                    ItemId = 2,
                    ItemName = "Whole Milk",
                    Description = "Fresh whole milk 1L",
                    Category = "Dairy",
                    UnitPrice = 1.20m,
                    Quantity = 200,
                    UnitOfMeasure = "bottle",
                   // ReorderLevel = 100,
                    ExpiryDate = DateTime.UtcNow.AddDays(7),
                    ManufactureDate = DateTime.UtcNow.AddDays(-30),
                    AddedDate = DateTime.UtcNow,
                    Supplier = "Dairy Co",
                    Location = "Refrigerator B2",
                    BatchNumber = "MIL20240115",
                    Barcode = "8901234567891",
                    IsActive = true
                },
                new InventoryItem
                {
                    ItemId = 3,
                    ItemName = "Whole Wheat Bread",
                    Description = "Fresh whole wheat bread",
                    Category = "Bakery",
                    UnitPrice = 3.00m,
                    Quantity = 75,
                    UnitOfMeasure = "loaf",
                    //ReorderLevel = 30,
                    ExpiryDate = DateTime.UtcNow.AddDays(3),
                    ManufactureDate = DateTime.UtcNow.AddDays(-30),
                    AddedDate = DateTime.UtcNow,
                    Supplier = "Bakery Fresh",
                    Location = "Shelf C3",
                    BatchNumber = "BRD20240120",
                    Barcode = "8901234567892",
                    IsActive = true
                },
                new InventoryItem
                {
                    ItemId = 4,
                    ItemName = "Canned Tomatoes",
                    Description = "Whole canned tomatoes 400g",
                    Category = "Canned Goods",
                    UnitPrice = 1.80m,
                    Quantity = 300,
                    UnitOfMeasure = "can",
                    //ReorderLevel = 150,
                    ExpiryDate = DateTime.UtcNow.AddDays(365),
                    ManufactureDate = DateTime.UtcNow.AddDays(-30),
                    AddedDate = DateTime.UtcNow,
                    Supplier = "Canning Corp",
                    Location = "Shelf D4",
                    BatchNumber = "CAN20231201",
                    Barcode = "8901234567893",
                    IsActive = true
                }
            );
        }

        //private void CreatePasswordHash(string password, out byte[] passwordHash, out byte[] passwordSalt)
        //{
        //    using var hmac = new System.Security.Cryptography.HMACSHA512();
        //    passwordSalt = hmac.Key;
        //    passwordHash = hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(password));
        //}
    }
}