using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace EcoTrack.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ChatbotController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ChatbotController> _logger;

        public ChatbotController(AppDbContext context, ILogger<ChatbotController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Main chatbot endpoint - accepts only a message string and provides intelligent responses
        /// </summary>
        /// <param name="message">User's message to the chatbot</param>
        /// <returns>Chatbot response with data and suggestions</returns>
        [HttpPost("chat")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<ChatResponse>> Chat([FromBody] string message)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(message))
                {
                    return BadRequest(new { error = "Message cannot be empty" });
                }

                var userId = GetCurrentUserId();
                var userMessage = message.Trim();
                var response = new ChatResponse
                {
                    Timestamp = DateTime.UtcNow
                };

                // Handle greetings
                if (IsGreeting(userMessage.ToLower()))
                {
                    response.Response = GetGreetingResponse();
                    response.MessageType = "greeting";
                    response.Suggestions = GetGreetingSuggestions();
                }
                else
                {
                    // Detect intent and process query
                    var intent = DetectIntent(userMessage.ToLower());
                    _logger.LogInformation($"Detected intent: {intent} for message: {userMessage}");

                    response = intent switch
                    {
                        ChatIntent.ExpiryAlert => await HandleExpiryQuery(userMessage, response),
                        ChatIntent.ReorderSuggestion => await HandleReorderQuery(userMessage, response),
                        ChatIntent.WasteAnalysis => await HandleWasteQuery(userMessage, response),
                        ChatIntent.StockQuery => await HandleInventoryQuery(userMessage, response),
                        ChatIntent.SalesForecast => await HandleSalesForecastQuery(userMessage, response),
                        ChatIntent.StockMovement => await HandleStockMovementQuery(userMessage, response),
                        _ => await HandleGeneralQuery(userMessage, response)
                    };
                }

                // Log the chat history
                await LogChatHistory(userId, userMessage, response.Response, response.MessageType);

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing chatbot request");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { error = "An error occurred while processing your request" });
            }
        }

        #region Intent Handlers

        //private async Task<ChatResponse> HandleExpiryQuery(string message, ChatResponse response)
        //{
        //    try
        //    {
        //        var days = ExtractDaysFromMessage(message) ?? 30;
        //        var cutoffDate = DateTime.UtcNow.AddDays(days);

        //        var expiringItems = await _context.InventoryItems
        //            .Where(i => i.IsActive && i.ExpiryDate <= cutoffDate && i.ExpiryDate > DateTime.UtcNow)
        //            .OrderBy(i => i.ExpiryDate)
        //            .Take(10)
        //            .Select(i => new
        //            {
        //                i.ItemName,
        //                i.Quantity,
        //                i.UnitOfMeasure,
        //                i.ExpiryDate,
        //                DaysUntilExpiry = (int)Math.Ceiling((i.ExpiryDate - DateTime.UtcNow).TotalDays),
        //                i.Category,
        //                TotalValue = i.Quantity * i.UnitPrice,
        //                AlertLevel = GetExpiryAlertLevel(i.ExpiryDate)
        //            })
        //            .ToListAsync();

        //        if (expiringItems.Any())
        //        {
        //            response.Response = $"🚨 **Expiry Alerts ({days} Days)**\n\n";
        //            response.Response += $"Found {expiringItems.Count} items expiring soon:\n\n";

        //            foreach (var item in expiringItems)
        //            {
        //                var alertIcon = item.AlertLevel == "Critical" ? "🔴" :
        //                               item.AlertLevel == "Warning" ? "🟡" : "🔵";

        //                response.Response += $"{alertIcon} **{item.ItemName}**\n";
        //                response.Response += $"   • Quantity: {item.Quantity} {item.UnitOfMeasure}\n";
        //                response.Response += $"   • Expires in: {item.DaysUntilExpiry} days ({item.ExpiryDate:MMM dd})\n";
        //                response.Response += $"   • Category: {item.Category}\n";
        //                response.Response += $"   • Value at risk: ${item.TotalValue:F2}\n\n";
        //            }

        //            var criticalItems = expiringItems.Where(i => i.AlertLevel == "Critical").ToList();
        //            if (criticalItems.Any())
        //            {
        //                response.Response += $"⚠️ **Critical Items ({criticalItems.Count})**: ";
        //                response.Response += string.Join(", ", criticalItems.Select(i => i.ItemName));
        //                response.Response += "\n";
        //            }

        //            response.Response += $"\n**Total Value at Risk**: ${expiringItems.Sum(i => i.TotalValue):F2}";
        //            response.Data = expiringItems;
        //        }
        //        else
        //        {
        //            response.Response = $"✅ Great news! No items are expiring within the next {days} days.";
        //        }

        //        response.MessageType = "expiry_alerts";
        //        response.Suggestions = new List<string>
        //        {
        //            "Show critical items (7 days)",
        //            "Monthly expiry report",
        //            "Items expiring tomorrow",
        //            "Create waste prevention plan"
        //        };

        //        return response;
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Error handling expiry query");
        //        response.Response = "I encountered an error while checking expiry dates. Please try again.";
        //        return response;
        //    }
        //}



        private async Task<ChatResponse> HandleExpiryQuery(string message, ChatResponse response)
        {
            try
            {
                var days = ExtractDaysFromMessage(message) ?? 30;
                var cutoffDate = DateTime.UtcNow.AddDays(days);

                // Step 1: Query only raw data from DB
                var expiringItemsRaw = await _context.InventoryItems
                    .Where(i => i.IsActive
                             && i.ExpiryDate <= cutoffDate
                             && i.ExpiryDate > DateTime.UtcNow)
                    .OrderBy(i => i.ExpiryDate)
                    .Take(10)
                    .Select(i => new
                    {
                        i.ItemName,
                        i.Quantity,
                        i.UnitOfMeasure,
                        i.ExpiryDate,
                        Category = string.IsNullOrEmpty(i.Category) ? "Uncategorized" : i.Category,
                        //UnitPrice = i.UnitPrice ?? 0m
                        UnitPrice = i.UnitPrice

            })
                    .ToListAsync();

                // Step 2: Compute derived fields in memory (C# side)
                var expiringItems = expiringItemsRaw.Select(i => new
                {
                    i.ItemName,
                    i.Quantity,
                    i.UnitOfMeasure,
                    i.ExpiryDate,
                    DaysUntilExpiry = (int)Math.Ceiling((i.ExpiryDate - DateTime.UtcNow).TotalDays),
                    i.Category,
                    TotalValue = i.Quantity * i.UnitPrice,
                    AlertLevel = GetExpiryAlertLevel(i.ExpiryDate) // safe now, runs in memory
                }).ToList();

                if (expiringItems.Any())
                {
                    response.Response = $"🚨 **Expiry Alerts ({days} Days)**\n\n";
                    response.Response += $"Found {expiringItems.Count} items expiring soon:\n\n";

                    foreach (var item in expiringItems)
                    {
                        var alertIcon = item.AlertLevel == "Critical" ? "🔴" :
                                       item.AlertLevel == "Warning" ? "🟡" : "🔵";

                        response.Response += $"{alertIcon} **{item.ItemName}**\n";
                        response.Response += $"   • Quantity: {item.Quantity} {item.UnitOfMeasure}\n";
                        response.Response += $"   • Expires in: {item.DaysUntilExpiry} days ({item.ExpiryDate:MMM dd})\n";
                        response.Response += $"   • Category: {item.Category}\n";
                        response.Response += $"   • Value at risk: ${item.TotalValue:F2}\n\n";
                    }

                    var criticalItems = expiringItems.Where(i => i.AlertLevel == "Critical").ToList();
                    if (criticalItems.Any())
                    {
                        response.Response += $"⚠️ **Critical Items ({criticalItems.Count})**: ";
                        response.Response += string.Join(", ", criticalItems.Select(i => i.ItemName));
                        response.Response += "\n";
                    }

                    response.Response += $"\n**Total Value at Risk**: ${expiringItems.Sum(i => i.TotalValue):F2}";
                    response.Data = expiringItems;
                }
                else
                {
                    response.Response = $"✅ Great news! No items are expiring within the next {days} days.";
                }

                response.MessageType = "expiry_alerts";
                response.Suggestions = new List<string>
        {
            "Show critical items (7 days)",
            "Monthly expiry report",
            "Items expiring tomorrow",
            "Create waste prevention plan"
        };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling expiry query");
                response.Response = $"Error while checking expiry dates: {ex.Message}";
                return response;
            }
        }


        private async Task<ChatResponse> HandleReorderQuery(string message, ChatResponse response)
        {
            try
            {
                const int reorderThreshold = 100;
                var lowStockItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < reorderThreshold)
                    .OrderBy(i => i.Quantity)
                    .Take(15)
                    .Select(i => new
                    {
                        i.ItemName,
                        i.Quantity,
                        i.UnitOfMeasure,
                        i.UnitPrice,
                        i.Category,
                        SuggestedReorder = Math.Max(150 - i.Quantity, 10),
                        EstimatedCost = (150 - i.Quantity) * i.UnitPrice,
                        Priority = i.Quantity == 0 ? "Critical" :
                                  i.Quantity < 20 ? "High" :
                                  i.Quantity < 50 ? "Medium" : "Low"
                    })
                    .ToListAsync();

                if (lowStockItems.Any())
                {
                    response.Response = $"📦 **Reorder Alerts**\n\n";
                    response.Response += $"Found {lowStockItems.Count} items below reorder threshold ({reorderThreshold} units):\n\n";

                    // Group by priority
                    var criticalItems = lowStockItems.Where(i => i.Priority == "Critical").ToList();
                    var highPriorityItems = lowStockItems.Where(i => i.Priority == "High").ToList();
                    var mediumPriorityItems = lowStockItems.Where(i => i.Priority == "Medium").ToList();
                    var lowPriorityItems = lowStockItems.Where(i => i.Priority == "Low").ToList();

                    if (criticalItems.Any())
                    {
                        response.Response += $"🔴 **CRITICAL - Out of Stock**\n";
                        foreach (var item in criticalItems)
                        {
                            response.Response += $"   • {item.ItemName}: **OUT OF STOCK**\n";
                            response.Response += $"     Suggested: {item.SuggestedReorder} units (${item.EstimatedCost:F2})\n";
                        }
                        response.Response += "\n";
                    }

                    if (highPriorityItems.Any())
                    {
                        response.Response += $"🟡 **HIGH PRIORITY - Very Low Stock**\n";
                        foreach (var item in highPriorityItems)
                        {
                            response.Response += $"   • {item.ItemName}: {item.Quantity} {item.UnitOfMeasure} left\n";
                            response.Response += $"     Suggested: {item.SuggestedReorder} units (${item.EstimatedCost:F2})\n";
                        }
                        response.Response += "\n";
                    }

                    if (mediumPriorityItems.Any())
                    {
                        response.Response += $"🟠 **MEDIUM PRIORITY**\n";
                        foreach (var item in mediumPriorityItems)
                        {
                            response.Response += $"   • {item.ItemName}: {item.Quantity} {item.UnitOfMeasure}\n";
                        }
                        response.Response += "\n";
                    }

                    if (lowPriorityItems.Any())
                    {
                        response.Response += $"🟢 **LOW PRIORITY**\n";
                        foreach (var item in lowPriorityItems)
                        {
                            response.Response += $"   • {item.ItemName}: {item.Quantity} {item.UnitOfMeasure}\n";
                        }
                    }

                    var totalCost = lowStockItems.Sum(i => i.EstimatedCost);
                    response.Response += $"\n📊 **Summary**\n";
                    response.Response += $"   • Total items needing reorder: {lowStockItems.Count}\n";
                    response.Response += $"   • Estimated reorder cost: ${totalCost:F2}\n";
                    response.Response += $"   • Critical items: {criticalItems.Count}\n";
                    response.Response += $"   • High priority items: {highPriorityItems.Count}\n";

                    response.Data = lowStockItems;
                }
                else
                {
                    response.Response = "✅ Excellent! All items are well-stocked above the reorder threshold.";
                }

                response.MessageType = "reorder_alerts";
                response.Suggestions = new List<string>
                {
                    "Generate purchase orders",
                    "View supplier contacts",
                    "Check expiry dates for low stock",
                    "Reorder history"
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling reorder query");
                response.Response = "I encountered an error while checking reorder needs. Please try again.";
                return response;
            }
        }

        private async Task<ChatResponse> HandleWasteQuery(string message, ChatResponse response)
        {
            try
            {
                var days = ExtractDaysFromMessage(message) ?? 30;
                var startDate = DateTime.UtcNow.AddDays(-days);

                // Get waste records
                var wasteRecords = await _context.WasteRecords
                    .Where(w => w.WasteDate >= startDate)
                    .Include(w => w.InventoryItem)
                    .OrderByDescending(w => w.WasteDate)
                    .Take(15)
                    .Select(w => new
                    {
                        w.ItemName,
                        w.QuantityWasted,
                        w.UnitOfMeasure,
                        w.TotalValue,
                        w.WasteReason,
                        w.WasteDate,
                        w.DisposalMethod,
                        Category = w.InventoryItem.Category
                    })
                    .ToListAsync();

                // Get waste summary
                var wasteSummary = await _context.WasteRecords
                    .Where(w => w.WasteDate >= startDate)
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        TotalWasteCount = g.Count(),
                        TotalQuantityWasted = g.Sum(w => w.QuantityWasted),
                        TotalWasteValue = g.Sum(w => w.TotalValue),
                        AverageWasteValue = g.Average(w => w.TotalValue)
                    })
                    .FirstOrDefaultAsync();

                if (wasteRecords.Any())
                {
                    response.Response = $"🗑️ **Waste Analysis (Last {days} Days)**\n\n";

                    if (wasteSummary != null)
                    {
                        response.Response += $"📊 **Summary**\n";
                        response.Response += $"   • Total incidents: {wasteSummary.TotalWasteCount}\n";
                        response.Response += $"   • Quantity wasted: {wasteSummary.TotalQuantityWasted} units\n";
                        response.Response += $"   • Total value lost: ${wasteSummary.TotalWasteValue:F2}\n";
                        response.Response += $"   • Average per incident: ${wasteSummary.AverageWasteValue:F2}\n\n";
                    }

                    response.Response += $"📋 **Recent Waste Records**\n";
                    foreach (var waste in wasteRecords.Take(5))
                    {
                        response.Response += $"   • {waste.ItemName}: {waste.QuantityWasted} {waste.UnitOfMeasure}\n";
                        response.Response += $"     Reason: {waste.WasteReason}, Method: {waste.DisposalMethod}\n";
                        response.Response += $"     Value: ${waste.TotalValue:F2}, Date: {waste.WasteDate:MMM dd}\n\n";
                    }

                    if (wasteRecords.Count > 5)
                    {
                        response.Response += $"... and {wasteRecords.Count - 5} more records\n\n";
                    }

                    // Top waste categories
                    var topCategories = wasteRecords
                        .GroupBy(w => w.Category)
                        .Select(g => new
                        {
                            Category = g.Key,
                            Count = g.Count(),
                            TotalValue = g.Sum(w => w.TotalValue),
                            Percentage = (g.Sum(w => w.TotalValue) / wasteSummary.TotalWasteValue) * 100
                        })
                        .OrderByDescending(g => g.TotalValue)
                        .Take(5)
                        .ToList();

                    if (topCategories.Any())
                    {
                        response.Response += $"🏷️ **Top Waste Categories**\n";
                        foreach (var category in topCategories)
                        {
                            response.Response += $"   • {category.Category}: ${category.TotalValue:F2} ({category.Percentage:F1}%)\n";
                        }
                    }

                    response.Data = new
                    {
                        Summary = wasteSummary,
                        RecentRecords = wasteRecords.Take(10),
                        TopCategories = topCategories,
                        TotalRecords = wasteRecords.Count
                    };
                }
                else
                {
                    response.Response = $"✅ Excellent! No waste recorded in the last {days} days.";
                }

                response.MessageType = "waste_analysis";
                response.Suggestions = new List<string>
                {
                    "Waste by category details",
                    "Compare with previous period",
                    "Waste reduction strategies",
                    "Export waste report"
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling waste query");
                response.Response = "I encountered an error while analyzing waste data. Please try again.";
                return response;
            }
        }

        private async Task<ChatResponse> HandleInventoryQuery(string message, ChatResponse response)
        {
            try
            {
                // Get inventory overview
                var totalItems = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .CountAsync();

                var totalValue = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .SumAsync(i => i.Quantity * i.UnitPrice);

                var totalQuantity = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .SumAsync(i => i.Quantity);

                var categories = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .GroupBy(i => i.Category)
                    .Select(g => new
                    {
                        Category = g.Key,
                        ItemCount = g.Count(),
                        TotalQuantity = g.Sum(i => i.Quantity),
                        TotalValue = g.Sum(i => i.Quantity * i.UnitPrice),
                        Percentage = (g.Sum(i => i.Quantity * i.UnitPrice) / totalValue) * 100
                    })
                    .OrderByDescending(g => g.TotalValue)
                    .Take(8)
                    .ToListAsync();

                response.Response = $"📊 **Inventory Overview**\n\n";
                response.Response += $"🏪 **Total Inventory**\n";
                response.Response += $"   • Active items: {totalItems}\n";
                response.Response += $"   • Total quantity: {totalQuantity} units\n";
                response.Response += $"   • Total value: ${totalValue:F2}\n\n";

                response.Response += $"🏷️ **Top Categories by Value**\n";
                foreach (var category in categories)
                {
                    response.Response += $"   • {category.Category}: {category.ItemCount} items, ${category.TotalValue:F2} ({category.Percentage:F1}%)\n";
                }

                // Get low stock summary
                var lowStockCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < 100)
                    .CountAsync();

                var expiringSoonCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= DateTime.UtcNow.AddDays(30) && i.ExpiryDate > DateTime.UtcNow)
                    .CountAsync();

                if (lowStockCount > 0 || expiringSoonCount > 0)
                {
                    response.Response += $"\n⚠️ **Alerts Summary**\n";
                    if (lowStockCount > 0)
                        response.Response += $"   • Low stock items: {lowStockCount}\n";
                    if (expiringSoonCount > 0)
                        response.Response += $"   • Items expiring soon: {expiringSoonCount}\n";
                }

                response.Data = new
                {
                    TotalItems = totalItems,
                    TotalQuantity = totalQuantity,
                    TotalValue = totalValue,
                    Categories = categories,
                    LowStockCount = lowStockCount,
                    ExpiringSoonCount = expiringSoonCount
                };

                response.MessageType = "inventory_overview";
                response.Suggestions = new List<string>
                {
                    "Show low stock items",
                    "Check specific item details",
                    "Category breakdown",
                    "Inventory valuation report"
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling inventory query");
                response.Response = "I encountered an error while accessing inventory data. Please try again.";
                return response;
            }
        }

        private async Task<ChatResponse> HandleStockMovementQuery(string message, ChatResponse response)
        {
            try
            {
                var isIn = message.Contains("in") || message.Contains("received") || message.Contains("restock");
                var isOut = message.Contains("out") || message.Contains("sold") || message.Contains("used") || message.Contains("waste");

                var movementType = isIn ? "IN" : isOut ? "OUT" : null;
                var days = ExtractDaysFromMessage(message) ?? 7;
                var startDate = DateTime.UtcNow.AddDays(-days);

                var query = _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .Where(sm => sm.MovementDate >= startDate)
                    .OrderByDescending(sm => sm.MovementDate);

                if (!string.IsNullOrEmpty(movementType))
                {
                    query = query.Where(sm => sm.MovementType == movementType) as IOrderedQueryable<StockMovement>;
                }

                var movements = await query
                    .Take(15)
                    .Select(sm => new
                    {
                        sm.ItemName,
                        sm.MovementType,
                        sm.Quantity,
                        sm.UnitOfMeasure,
                        sm.MovementDate,
                        sm.Reference,
                        sm.Notes,
                        UnitPrice = sm.UnitPriceAtMovement,
                        TotalValue = sm.UnitPriceAtMovement * sm.Quantity,
                        Category = sm.InventoryItem.Category
                    })
                    .ToListAsync();

                if (movements.Any())
                {
                    var movementDesc = movementType switch
                    {
                        "IN" => "Stock IN Movements (Restocks)",
                        "OUT" => "Stock OUT Movements (Sales/Waste)",
                        _ => "Stock Movements"
                    };

                    response.Response = $"📈 **{movementDesc} (Last {days} Days)**\n\n";

                    var inMovements = movements.Where(m => m.MovementType == "IN").ToList();
                    var outMovements = movements.Where(m => m.MovementType == "OUT").ToList();

                    if (inMovements.Any())
                    {
                        response.Response += $"📥 **IN Movements ({inMovements.Count})**\n";
                        foreach (var movement in inMovements.Take(5))
                        {
                            response.Response += $"   • {movement.ItemName}: +{movement.Quantity} {movement.UnitOfMeasure}\n";
                            response.Response += $"     Value: ${movement.TotalValue:F2}, Date: {movement.MovementDate:MMM dd HH:mm}\n";
                            if (!string.IsNullOrEmpty(movement.Reference))
                                response.Response += $"     Ref: {movement.Reference}\n";
                            response.Response += "\n";
                        }
                    }

                    if (outMovements.Any())
                    {
                        response.Response += $"📤 **OUT Movements ({outMovements.Count})**\n";
                        foreach (var movement in outMovements.Take(5))
                        {
                            response.Response += $"   • {movement.ItemName}: -{movement.Quantity} {movement.UnitOfMeasure}\n";
                            response.Response += $"     Value: ${movement.TotalValue:F2}, Date: {movement.MovementDate:MMM dd HH:mm}\n";
                            if (!string.IsNullOrEmpty(movement.Reference))
                                response.Response += $"     Ref: {movement.Reference}\n";
                            response.Response += "\n";
                        }
                    }

                    var totalInValue = inMovements.Sum(m => m.TotalValue);
                    var totalOutValue = outMovements.Sum(m => m.TotalValue);
                    var netChange = totalInValue - totalOutValue;

                    response.Response += $"📊 **Summary**\n";
                    response.Response += $"   • Total IN value: ${totalInValue:F2}\n";
                    response.Response += $"   • Total OUT value: ${totalOutValue:F2}\n";
                    response.Response += $"   • Net change: ${netChange:F2}\n";
                    response.Response += $"   • Total movements: {movements.Count}\n";

                    response.Data = new
                    {
                        Movements = movements,
                        InMovements = inMovements,
                        OutMovements = outMovements,
                        Summary = new
                        {
                            TotalInValue = totalInValue,
                            TotalOutValue = totalOutValue,
                            NetChange = netChange,
                            TotalMovements = movements.Count
                        }
                    };
                }
                else
                {
                    response.Response = $"No stock movements found in the last {days} days{(movementType != null ? $" of type '{movementType}'" : "")}.";
                }

                response.MessageType = "stock_movements";
                response.Suggestions = new List<string>
                {
                    "Show only IN movements",
                    "Show only OUT movements",
                    "Today's movements",
                    "Movement by category"
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling stock movement query");
                response.Response = "I encountered an error while retrieving stock movements. Please try again.";
                return response;
            }
        }

        private async Task<ChatResponse> HandleSalesForecastQuery(string message, ChatResponse response)
        {
            try
            {
                var period = message.Contains("next month") ? "Monthly" :
                            message.Contains("next week") ? "Weekly" :
                            message.Contains("today") || message.Contains("tomorrow") ? "Daily" : "Monthly";

                var forecasts = await _context.SalesForecasts
                    .Where(sf => sf.Period == period)
                    .OrderByDescending(sf => sf.ForecastDate)
                    .Take(10)
                    .Select(sf => new
                    {
                        sf.ItemName,
                        sf.PredictedSales,
                        sf.ConfidenceLevel,
                        sf.ForecastDate,
                        sf.ActualSales,
                        Accuracy = sf.ActualSales > 0 ?
                            Math.Max(0, 100 - (Math.Abs(sf.PredictedSales - sf.ActualSales) / (decimal)sf.PredictedSales * 100)) : 0,
                        Variance = sf.ActualSales > 0 ? sf.PredictedSales - sf.ActualSales : (int?)null
                    })
                    .ToListAsync();

                if (forecasts.Any())
                {
                    response.Response = $"📈 **Sales Forecasts ({period})**\n\n";

                    foreach (var forecast in forecasts)
                    {
                        var confidenceIcon = forecast.ConfidenceLevel >= 80 ? "🟢" :
                                           forecast.ConfidenceLevel >= 60 ? "🟡" : "🔴";

                        response.Response += $"{confidenceIcon} **{forecast.ItemName}**\n";
                        response.Response += $"   • Predicted: {forecast.PredictedSales} units\n";
                        response.Response += $"   • Confidence: {forecast.ConfidenceLevel}%\n";

                        if (forecast.ActualSales > 0)
                        {
                            var varianceIcon = Math.Abs(forecast.Variance.Value) <= 2 ? "✅" :
                                              forecast.Variance > 0 ? "📈 Over" : "📉 Under";
                            response.Response += $"   • Actual: {forecast.ActualSales} units\n";
                            response.Response += $"   • Accuracy: {forecast.Accuracy:F1}% {varianceIcon}\n";
                        }
                        else
                        {
                            response.Response += $"   • Status: Awaiting actual data\n";
                        }
                        response.Response += "\n";
                    }

                    var highConfidence = forecasts.Where(f => f.ConfidenceLevel >= 80).ToList();
                    var withActuals = forecasts.Where(f => f.ActualSales > 0).ToList();

                    if (withActuals.Any())
                    {
                        var avgAccuracy = withActuals.Average(f => f.Accuracy);
                        response.Response += $"📊 **Performance Metrics**\n";
                        response.Response += $"   • Average accuracy: {avgAccuracy:F1}%\n";
                        response.Response += $"   • High confidence forecasts: {highConfidence.Count}\n";
                        response.Response += $"   • Forecasts with actuals: {withActuals.Count}/{forecasts.Count}\n";
                    }

                    response.Data = forecasts;
                }
                else
                {
                    response.Response = $"No sales forecasts available for {period.ToLower()} period.";
                }

                response.MessageType = "sales_forecast";
                response.Suggestions = new List<string>
                {
                    "Generate new forecasts",
                    "High confidence predictions",
                    "Compare with actual sales",
                    "Forecast accuracy report"
                };

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling sales forecast query");
                response.Response = "I encountered an error while retrieving sales forecasts. Please try again.";
                return response;
            }
        }

        private async Task<ChatResponse> HandleGeneralQuery(string message, ChatResponse response)
        {
            response.Response = "I'm your EcoTrack AI Assistant! I can help you with:\n\n" +
                               "📦 **Inventory Management**\n" +
                               "   • Check stock levels\n" +
                               "   • View inventory value\n" +
                               "   • See category breakdown\n\n" +

                               "🚨 **Alerts & Monitoring**\n" +
                               "   • Expiry date tracking\n" +
                               "   • Low stock alerts\n" +
                               "   • Reorder suggestions\n\n" +

                               "🗑️ **Waste Management**\n" +
                               "   • Waste analysis\n" +
                               "   • Waste reduction tips\n" +
                               "   • Disposal tracking\n\n" +

                               "📈 **Sales & Forecasting**\n" +
                               "   • Sales predictions\n" +
                               "   • Forecast accuracy\n" +
                               "   • Trend analysis\n\n" +

                               "📊 **Stock Movements**\n" +
                               "   • Recent IN/OUT transactions\n" +
                               "   • Stock movement history\n" +
                               "   • Value tracking\n\n" +

                               "Try asking me something like:\n" +
                               "• 'Show me items expiring this week'\n" +
                               "• 'What needs reordering?'\n" +
                               "• 'Waste report for this month'\n" +
                               "• 'Recent stock movements'\n" +
                               "• 'Sales forecast for next month'";

            response.MessageType = "general_help";
            response.Suggestions = new List<string>
            {
                "Items expiring soon",
                "Low stock alerts",
                "Monthly waste summary",
                "Today's stock movements",
                "Sales predictions",
                "Inventory overview"
            };

            return await Task.FromResult(response);
        }

        #endregion

        #region Helper Methods

        private bool IsGreeting(string message)
        {
            var greetings = new[] { "hi", "hello", "hey", "greetings", "good morning", "good afternoon", "good evening", "hi there", "hello there" };
            return greetings.Any(g => message.StartsWith(g));
        }

        private string GetGreetingResponse()
        {
            var hour = DateTime.UtcNow.Hour;
            var greeting = hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";

            return $"{greeting}! 👋\n\n" +
                   "I'm **EcoTrack AI Assistant**, your intelligent inventory management companion.\n\n" +
                   "I can help you with:\n" +
                   "• 📦 Inventory tracking and alerts\n" +
                   "• 🚨 Expiry date monitoring\n" +
                   "• 📈 Sales forecasting\n" +
                   "• 🗑️ Waste analysis\n" +
                   "• 📊 Stock movement tracking\n" +
                   "• 🔔 Reorder suggestions\n\n" +
                   "What would you like to know about today?";
        }

        private List<string> GetGreetingSuggestions()
        {
            return new List<string>
            {
                "Show me low stock items",
                "What's expiring this week?",
                "Waste report for this month",
                "Recent stock movements",
                "Sales forecast for next month",
                "Inventory overview"
            };
        }

        private ChatIntent DetectIntent(string message)
        {
            if (message.Contains("expir") || message.Contains("expiry") || message.Contains("expiring") ||
                message.Contains("best before") || message.Contains("use by"))
                return ChatIntent.ExpiryAlert;

            if (message.Contains("reorder") || message.Contains("low stock") || message.Contains("out of stock") ||
                message.Contains("need to order") || message.Contains("running low"))
                return ChatIntent.ReorderSuggestion;

            if (message.Contains("waste") || message.Contains("spoiled") || message.Contains("damaged") ||
                message.Contains("disposal") || message.Contains("thrown away"))
                return ChatIntent.WasteAnalysis;

            if (message.Contains("stock movement") || message.Contains("stock in") || message.Contains("stock out") ||
                message.Contains("restock") || message.Contains("received") || message.Contains("sold"))
                return ChatIntent.StockMovement;

            if (message.Contains("inventory") || message.Contains("stock") || message.Contains("items") ||
                message.Contains("products") || message.Contains("goods"))
                return ChatIntent.StockQuery;

            if (message.Contains("sales") || message.Contains("forecast") || message.Contains("predict") ||
                message.Contains("projection") || message.Contains("estimate"))
                return ChatIntent.SalesForecast;

            return ChatIntent.GeneralHelp;
        }

        private int? ExtractDaysFromMessage(string message)
        {
            if (message.Contains("today")) return 0;
            if (message.Contains("tomorrow")) return 1;
            if (message.Contains("week") || message.Contains("7 days")) return 7;
            if (message.Contains("month") || message.Contains("30 days")) return 30;
            if (message.Contains("3 months") || message.Contains("90 days")) return 90;
            if (message.Contains("6 months") || message.Contains("180 days")) return 180;
            if (message.Contains("year") || message.Contains("365 days")) return 365;

            // Extract number from message
            var words = message.Split(' ', '.', ',', '!', '?');
            foreach (var word in words)
            {
                if (int.TryParse(word, out int days) && days > 0 && days <= 730)
                {
                    return days;
                }
            }

            return null;
        }

        //private string GetExpiryAlertLevel(DateTime expiryDate)
        //{
        //    var daysUntilExpiry = (int)Math.Ceiling((expiryDate - DateTime.UtcNow).TotalDays);

        //    return daysUntilExpiry <= 0 ? "Expired" :
        //           daysUntilExpiry <= 7 ? "Critical" :
        //           daysUntilExpiry <= 30 ? "Warning" : "Info";
        //}

        private string GetExpiryAlertLevel(DateTime? expiryDate)
        {
            if (!expiryDate.HasValue) return "Unknown";

            var daysUntilExpiry = (int)Math.Ceiling((expiryDate.Value - DateTime.UtcNow).TotalDays);

            if (daysUntilExpiry <= 0) return "Critical"; // Already expired
            if (daysUntilExpiry <= 7) return "Critical"; // Expiring within a week
            if (daysUntilExpiry <= 30) return "Warning"; // Expiring within a month
            return "Info"; // Expiring in more than a month
        }

        private async Task LogChatHistory(int userId, string userMessage, string assistantResponse, string messageType)
        {
            try
            {
                var chatHistory = new AIChatHistory
                {
                    UserId = userId > 0 ? userId : null,
                    SessionId = Guid.NewGuid().ToString(),
                    ChatType = "inventory_chat",
                    UserMessage = userMessage,
                    AssistantResponse = assistantResponse,
                    Intent = messageType,
                    Timestamp = DateTime.UtcNow,
                    ConfidenceScore = 0.85m,
                    Metadata = JsonSerializer.Serialize(new
                    {
                        UserAgent = Request.Headers.UserAgent.ToString(),
                        IPAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                        RequestPath = Request.Path
                    })
                };

                _context.AIChatHistories.Add(chatHistory);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error logging chat history");
            }
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int userId))
            {
                return userId;
            }
            return 0;
        }

        #endregion
    }

    /// <summary>
    /// Simplified chat response DTO
    /// </summary>
    public class ChatResponse
    {
        public string Response { get; set; }
        public string MessageType { get; set; }
        public object Data { get; set; }
        public List<string> Suggestions { get; set; }
        public DateTime Timestamp { get; set; }
    }

    /// <summary>
    /// Chat intent enumeration
    /// </summary>
    public enum ChatIntent
    {
        StockQuery,
        WasteAnalysis,
        SalesForecast,
        ExpiryAlert,
        ReorderSuggestion,
        StockMovement,
        GeneralHelp
    }
}