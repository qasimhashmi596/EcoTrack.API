using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace EcoTrack.API.Migrations
{
    /// <inheritdoc />
    public partial class codefirst : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatbotConfigs",
                columns: table => new
                {
                    ConfigId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConfigKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ConfigValue = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    LastUpdated = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatbotConfigs", x => x.ConfigId);
                });

            migrationBuilder.CreateTable(
                name: "ChatbotTrainingData",
                columns: table => new
                {
                    TrainingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserQuery = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AssistantResponse = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Intent = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Entities = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UsageCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastUsed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatbotTrainingData", x => x.TrainingId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryItems",
                columns: table => new
                {
                    ItemId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExpiryDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ManufactureDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AddedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastUpdated = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Supplier = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Location = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryItems", x => x.ItemId);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Username = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastLogin = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "WasteAnalytics",
                columns: table => new
                {
                    AnalyticsId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AnalyticsDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Period = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TotalWasteCount = table.Column<int>(type: "int", nullable: false),
                    TotalWasteValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ExpiredItemsCount = table.Column<int>(type: "int", nullable: false),
                    DamagedItemsCount = table.Column<int>(type: "int", nullable: false),
                    TopWasteCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    GeneratedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WasteAnalytics", x => x.AnalyticsId);
                });

            migrationBuilder.CreateTable(
                name: "SalesForecasts",
                columns: table => new
                {
                    ForecastId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ForecastDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Period = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PredictedSales = table.Column<int>(type: "int", nullable: false),
                    ConfidenceLevel = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    ActualSales = table.Column<int>(type: "int", nullable: false),
                    AccuracyPercentage = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    GeneratedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FactorsConsidered = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesForecasts", x => x.ForecastId);
                    table.ForeignKey(
                        name: "FK_SalesForecasts_InventoryItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AIChatHistories",
                columns: table => new
                {
                    ChatId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: true),
                    SessionId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ChatType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UserMessage = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AssistantResponse = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Intent = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Entities = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConfidenceScore = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserFeedback = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AIChatHistories", x => x.ChatId);
                    table.ForeignKey(
                        name: "FK_AIChatHistories_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ChatConversations",
                columns: table => new
                {
                    ConversationId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastActivity = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatConversations", x => x.ConversationId);
                    table.ForeignKey(
                        name: "FK_ChatConversations_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExpiryAlerts",
                columns: table => new
                {
                    AlertId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExpiryDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ManufactureDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DaysUntilExpiry = table.Column<int>(type: "int", nullable: false),
                    AlertLevel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AlertGeneratedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AlertSentDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    IsResolved = table.Column<bool>(type: "bit", nullable: false),
                    ResolvedByUserId = table.Column<int>(type: "int", nullable: true),
                    ResolutionDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpiryAlerts", x => x.AlertId);
                    table.ForeignKey(
                        name: "FK_ExpiryAlerts_InventoryItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ExpiryAlerts_Users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Reorders",
                columns: table => new
                {
                    ReorderId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SuggestedQuantity = table.Column<int>(type: "int", nullable: false),
                    EstimatedCost = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    SuggestedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false),
                    ApprovedByUserId = table.Column<int>(type: "int", nullable: true),
                    ApprovalDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsOrdered = table.Column<bool>(type: "bit", nullable: false),
                    OrderDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OrderNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PurchaseOrderNumber = table.Column<int>(type: "int", nullable: true),
                    ExpectedDeliveryDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reorders", x => x.ReorderId);
                    table.ForeignKey(
                        name: "FK_Reorders_InventoryItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reorders_Users_ApprovedByUserId",
                        column: x => x.ApprovedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                columns: table => new
                {
                    MovementId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MovementType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MovementDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    PerformedByUserId = table.Column<int>(type: "int", nullable: false),
                    UnitPriceAtMovement = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TotalValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMovements", x => x.MovementId);
                    table.ForeignKey(
                        name: "FK_StockMovements_InventoryItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockMovements_Users_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WasteRecords",
                columns: table => new
                {
                    WasteId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    QuantityWasted = table.Column<int>(type: "int", nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TotalValue = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    WasteReason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ReasonDetails = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    WasteDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    DisposalMethod = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WasteRecords", x => x.WasteId);
                    table.ForeignKey(
                        name: "FK_WasteRecords_InventoryItems_ItemId",
                        column: x => x.ItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "ItemId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WasteRecords_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessages",
                columns: table => new
                {
                    MessageId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ContextData = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.MessageId);
                    table.ForeignKey(
                        name: "FK_ChatMessages_ChatConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "ChatConversations",
                        principalColumn: "ConversationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "ChatbotConfigs",
                columns: new[] { "ConfigId", "ConfigKey", "ConfigValue", "Description", "LastUpdated" },
                values: new object[,]
                {
                    { 1, "SystemPrompt", "You are EcoTrack AI Assistant, a helpful chatbot for inventory and waste management system. You help users manage inventory, track expiry dates, reduce waste, forecast sales, and handle reorders. Provide accurate, concise information and suggest actions when needed.", "System prompt for AI chatbot", new DateTime(2026, 1, 23, 14, 12, 4, 976, DateTimeKind.Utc).AddTicks(9779) },
                    { 2, "Temperature", "0.3", "AI temperature setting", new DateTime(2026, 1, 23, 14, 12, 4, 976, DateTimeKind.Utc).AddTicks(9781) },
                    { 3, "MaxTokens", "500", "Maximum response tokens", new DateTime(2026, 1, 23, 14, 12, 4, 976, DateTimeKind.Utc).AddTicks(9790) },
                    { 4, "DefaultIntent", "GeneralHelp", "Default intent when classification fails", new DateTime(2026, 1, 23, 14, 12, 4, 976, DateTimeKind.Utc).AddTicks(9792) }
                });

            migrationBuilder.InsertData(
                table: "ChatbotTrainingData",
                columns: new[] { "TrainingId", "AssistantResponse", "CreatedAt", "Entities", "Intent", "IsActive", "LastUsed", "UsageCount", "UserQuery" },
                values: new object[,]
                {
                    { 1, "I'll retrieve the low stock items for you. Based on reorder levels, here are items that need attention:", new DateTime(2026, 1, 23, 14, 12, 4, 977, DateTimeKind.Utc).AddTicks(431), "{\"action\":\"show\",\"target\":\"low_stock\"}", "inventory_query", true, null, 0, "Show me low stock items" },
                    { 2, "Let me check items expiring in the next 7 days. Here's what I found:", new DateTime(2026, 1, 23, 14, 12, 4, 977, DateTimeKind.Utc).AddTicks(585), "{\"timeframe\":\"soon\",\"days\":7}", "expiry_query", true, null, 0, "What items are expiring soon?" },
                    { 3, "I'll analyze waste records for this month. Here's the waste analytics:", new DateTime(2026, 1, 23, 14, 12, 4, 977, DateTimeKind.Utc).AddTicks(615), "{\"period\":\"month\",\"metric\":\"waste\"}", "waste_query", true, null, 0, "How much waste did we generate this month?" },
                    { 4, "I'll generate sales forecasts for the next month based on historical data. Here are the predictions:", new DateTime(2026, 1, 23, 14, 12, 4, 977, DateTimeKind.Utc).AddTicks(656), "{\"period\":\"next_month\",\"action\":\"generate\"}", "forecast_request", true, null, 0, "Generate sales forecast for next month" },
                    { 5, "I'll check items below reorder levels. Here are suggested reorders:", new DateTime(2026, 1, 23, 14, 12, 4, 977, DateTimeKind.Utc).AddTicks(677), "{\"action\":\"suggest\",\"target\":\"reorders\"}", "reorder_suggestion", true, null, 0, "What items should I reorder?" }
                });

            migrationBuilder.InsertData(
                table: "InventoryItems",
                columns: new[] { "ItemId", "AddedDate", "Barcode", "BatchNumber", "Category", "Description", "ExpiryDate", "IsActive", "ItemName", "LastUpdated", "Location", "ManufactureDate", "Quantity", "Supplier", "UnitOfMeasure", "UnitPrice" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9411), "8901234567890", "APP20240101", "Fruits", "Fresh organic apples", new DateTime(2026, 2, 22, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9401), true, "Organic Apples", null, "Cold Storage A1", new DateTime(2025, 12, 24, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9410), 150, "Green Farms", "kg", 2.50m },
                    { 2, new DateTime(2026, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9420), "8901234567891", "MIL20240115", "Dairy", "Fresh whole milk 1L", new DateTime(2026, 1, 30, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9419), true, "Whole Milk", null, "Refrigerator B2", new DateTime(2025, 12, 24, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9419), 200, "Dairy Co", "bottle", 1.20m },
                    { 3, new DateTime(2026, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9424), "8901234567892", "BRD20240120", "Bakery", "Fresh whole wheat bread", new DateTime(2026, 1, 26, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9423), true, "Whole Wheat Bread", null, "Shelf C3", new DateTime(2025, 12, 24, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9423), 75, "Bakery Fresh", "loaf", 3.00m },
                    { 4, new DateTime(2026, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9428), "8901234567893", "CAN20231201", "Canned Goods", "Whole canned tomatoes 400g", new DateTime(2027, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9426), true, "Canned Tomatoes", null, "Shelf D4", new DateTime(2025, 12, 24, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(9427), 300, "Canning Corp", "can", 1.80m }
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "UserId", "CreatedAt", "Email", "IsActive", "LastLogin", "PasswordHash", "Role", "Username" },
                values: new object[,]
                {
                    { 1, new DateTime(2026, 1, 23, 14, 12, 5, 134, DateTimeKind.Utc).AddTicks(6447), "admin@ecotrack.com", true, null, "$2a$11$0SMBVQW2YM9UOAIXHeCjE.j7TiSrXv4oxmedvvqkSaI4XexsRfFmi", "Admin", "admin" },
                    { 2, new DateTime(2026, 1, 23, 14, 12, 5, 296, DateTimeKind.Utc).AddTicks(5207), "manager@ecotrack.com", true, null, "$2a$11$GYM6Cl637ban2Hsjcc9sHO7LfW7apth7dyW1bnmTcAd5pJ7kEvjDu", "Manager", "manager" },
                    { 3, new DateTime(2026, 1, 23, 14, 12, 5, 453, DateTimeKind.Utc).AddTicks(8681), "staff@ecotrack.com", true, null, "$2a$11$FrCVtxCDBXMMlc6n3u6UReowjKHZd6IJtd/cbB4.nDbDiRtHV3Yei", "User", "staff" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AIChatHistories_SessionId",
                table: "AIChatHistories",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AIChatHistories_Timestamp",
                table: "AIChatHistories",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AIChatHistories_UserId",
                table: "AIChatHistories",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatbotConfigs_ConfigKey",
                table: "ChatbotConfigs",
                column: "ConfigKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatbotTrainingData_Intent",
                table: "ChatbotTrainingData",
                column: "Intent");

            migrationBuilder.CreateIndex(
                name: "IX_ChatbotTrainingData_IsActive",
                table: "ChatbotTrainingData",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_CreatedAt",
                table: "ChatConversations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_UserId",
                table: "ChatConversations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId",
                table: "ChatMessages",
                column: "ConversationId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_Timestamp",
                table: "ChatMessages",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_ExpiryAlerts_ItemId",
                table: "ExpiryAlerts",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpiryAlerts_ResolvedByUserId",
                table: "ExpiryAlerts",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryItems_Barcode",
                table: "InventoryItems",
                column: "Barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryItems_Category",
                table: "InventoryItems",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryItems_ExpiryDate",
                table: "InventoryItems",
                column: "ExpiryDate");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryItems_ItemName",
                table: "InventoryItems",
                column: "ItemName");

            migrationBuilder.CreateIndex(
                name: "IX_Reorders_ApprovedByUserId",
                table: "Reorders",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reorders_ItemId",
                table: "Reorders",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SalesForecasts_ItemId",
                table: "SalesForecasts",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ItemId",
                table: "StockMovements",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_PerformedByUserId",
                table: "StockMovements",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WasteRecords_ItemId",
                table: "WasteRecords",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_WasteRecords_RecordedByUserId",
                table: "WasteRecords",
                column: "RecordedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AIChatHistories");

            migrationBuilder.DropTable(
                name: "ChatbotConfigs");

            migrationBuilder.DropTable(
                name: "ChatbotTrainingData");

            migrationBuilder.DropTable(
                name: "ChatMessages");

            migrationBuilder.DropTable(
                name: "ExpiryAlerts");

            migrationBuilder.DropTable(
                name: "Reorders");

            migrationBuilder.DropTable(
                name: "SalesForecasts");

            migrationBuilder.DropTable(
                name: "StockMovements");

            migrationBuilder.DropTable(
                name: "WasteAnalytics");

            migrationBuilder.DropTable(
                name: "WasteRecords");

            migrationBuilder.DropTable(
                name: "ChatConversations");

            migrationBuilder.DropTable(
                name: "InventoryItems");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
