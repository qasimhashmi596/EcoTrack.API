using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcoTrack.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(AppDbContext context, ILogger<DashboardController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Helper class for typed results
        private class InventorySummary
        {
            public int TotalItems { get; set; }
            public int LowStockItems { get; set; }
            public decimal TotalInventoryValue { get; set; }
            public int ExpiringSoonItems { get; set; }
        }

        private class ExpiredSummary
        {
            public int ExpiredItems { get; set; }
            public int ExpiringSoonItems { get; set; }
            public int ActiveAlerts { get; set; }
            public int UrgentExpiryItems { get; set; }
        }

        private class WasteSummary
        {
            public int TotalWasteRecords { get; set; }
            public decimal TotalWasteValue { get; set; }
            public decimal WasteThisMonth { get; set; }
        }

        private class ReorderSummary
        {
            public int TotalPendingReorders { get; set; }
            public decimal TotalPendingCost { get; set; }
            public int ApprovedReorders { get; set; }
            public int UrgentReordersCount { get; set; }
        }

        /// <summary>
        /// GET: api/dashboard/items-count
        /// Get total count of all inventory items
        /// </summary>
        /// <returns>Total count of active inventory items</returns>
        [HttpGet("items-count")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> GetAllItemsCount()
        {
            try
            {
                var totalItems = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .CountAsync();

                // Get counts by category
                var itemsByCategory = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .GroupBy(i => i.Category)
                    .Select(g => new
                    {
                        Category = g.Key,
                        Count = g.Count(),
                        TotalQuantity = g.Sum(i => i.Quantity),
                        TotalValue = g.Sum(i => i.Quantity * i.UnitPrice)
                    })
                    .OrderByDescending(g => g.Count)
                    .ToListAsync();

                // Get recent items added (last 30 days)
                var recentItemsCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.AddedDate >= DateTime.UtcNow.AddDays(-30))
                    .CountAsync();

                // Get low stock items (quantity < 100)
                var lowStockItemsCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < 100)
                    .CountAsync();

                // Get items expiring soon (within 30 days)
                var expiringSoonCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= DateTime.UtcNow.AddDays(30) && i.ExpiryDate > DateTime.UtcNow)
                    .CountAsync();

                // Calculate total inventory value
                var totalInventoryValue = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .SumAsync(i => i.Quantity * i.UnitPrice);

                // Calculate average quantity per item
                var averageQuantity = itemsByCategory.Any()
                    ? itemsByCategory.Average(g => (double)g.TotalQuantity / g.Count)
                    : 0;

                return Ok(new
                {
                    Message = "Inventory dashboard statistics",
                    TotalItems = totalItems,
                    RecentItems = recentItemsCount,
                    LowStockItems = lowStockItemsCount,
                    ExpiringSoonItems = expiringSoonCount,
                    TotalInventoryValue = Math.Round(totalInventoryValue, 2),
                    AverageQuantityPerItem = Math.Round(averageQuantity, 2),
                    ItemsByCategory = itemsByCategory,
                    Timestamp = DateTime.UtcNow,
                    Summary = new
                    {
                        TotalCategories = itemsByCategory.Count,
                        MostStockedCategory = itemsByCategory.FirstOrDefault()?.Category,
                        LeastStockedCategory = itemsByCategory.LastOrDefault()?.Category
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving inventory items count");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving inventory statistics." });
            }
        }

        /// <summary>
        /// GET: api/dashboard/expired-items-count
        /// Get count of all expired items
        /// </summary>
        /// <returns>Count and details of expired items</returns>
        [HttpGet("expired-items-count")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> GetExpiredItemsCount()
        {
            try
            {
                _logger.LogInformation("Getting expired items count...");
                var now = DateTime.UtcNow;

                // Get total active items count first
                var totalActiveItems = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .CountAsync();
                _logger.LogInformation($"Total active items: {totalActiveItems}");

                // Get items that have expired (past expiry date)
                var expiredItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= now)
                    .ToListAsync();

                var totalExpiredItems = expiredItems.Count;
                _logger.LogInformation($"Total expired items: {totalExpiredItems}");

                // Calculate value of expired items
                var totalExpiredValue = expiredItems.Sum(i => i.Quantity * i.UnitPrice);

                // Get items expiring soon (within 7 days)
                var expiringSoonCount = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate > now && i.ExpiryDate <= now.AddDays(7))
                    .CountAsync();

                // Get active expiry alerts count
                var activeExpiryAlertsCount = await _context.ExpiryAlerts
                    .Where(e => !e.IsResolved)
                    .CountAsync();

                // Get urgent expiry items (within 2 days)
                var urgentExpiryItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate > now && i.ExpiryDate <= now.AddDays(2))
                    .CountAsync();

                // Calculate percentage of inventory that's expired
                var expiredPercentage = totalActiveItems > 0
                    ? Math.Round((double)totalExpiredItems / totalActiveItems * 100, 2)
                    : 0;

                return Ok(new
                {
                    Message = "Expired items dashboard statistics",
                    TotalExpiredItems = totalExpiredItems,
                    TotalExpiredValue = Math.Round(totalExpiredValue, 2),
                    ActiveExpiryAlerts = activeExpiryAlertsCount,
                    ExpiringSoonItems = expiringSoonCount,
                    UrgentExpiryItems = urgentExpiryItems,
                    ExpiredPercentage = expiredPercentage,
                    Statistics = new
                    {
                        AverageExpiredValuePerItem = totalExpiredItems > 0
                            ? Math.Round(totalExpiredValue / totalExpiredItems, 2)
                            : 0
                    },
                    Timestamp = DateTime.UtcNow,
                    TotalActiveInventoryItems = totalActiveItems
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving expired items count: {Message}", ex.Message);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while retrieving expired items statistics.",
                        error = ex.Message,
                        details = ex.InnerException?.Message
                    });
            }
        }

        /// <summary>
        /// GET: api/dashboard/waste-items-count
        /// Get count of all waste items
        /// </summary>
        [HttpGet("waste-items-count")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> GetWasteItemsCount()
        {
            try
            {
                _logger.LogInformation("Getting waste items count...");

                // Get total waste records
                var totalWasteRecords = await _context.WasteRecords.CountAsync();
                _logger.LogInformation($"Total waste records: {totalWasteRecords}");

                var totalWasteValue = await _context.WasteRecords.SumAsync(w => (decimal?)w.TotalValue) ?? 0;

                // Get waste from the last month
                var startOfMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
                var wasteThisMonthValue = await _context.WasteRecords
                    .Where(w => w.WasteDate >= startOfMonth)
                    .SumAsync(w => (decimal?)w.TotalValue) ?? 0;

                // Get total inventory value for comparison
                var totalInventoryValue = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .SumAsync(i => (decimal?)i.Quantity * i.UnitPrice) ?? 0;

                var wastePercentageOfInventory = totalInventoryValue > 0
                    ? Math.Round(totalWasteValue / totalInventoryValue * 100, 4)
                    : 0;

                return Ok(new
                {
                    Message = "Waste management dashboard statistics",
                    TotalWasteRecords = totalWasteRecords,
                    TotalWasteValue = Math.Round(totalWasteValue, 2),
                    WasteThisMonth = Math.Round(wasteThisMonthValue, 2),
                    Statistics = new
                    {
                        WastePercentageOfInventory = wastePercentageOfInventory,
                        AverageWasteValue = totalWasteRecords > 0
                            ? Math.Round(totalWasteValue / totalWasteRecords, 2)
                            : 0,
                        TotalInventoryValue = Math.Round(totalInventoryValue, 2)
                    },
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving waste items count: {Message}", ex.Message);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while retrieving waste statistics.",
                        error = ex.Message,
                        details = ex.InnerException?.Message
                    });
            }
        }

        /// <summary>
        /// GET: api/dashboard/reorder-items-count
        /// Get count of all reorder items
        /// </summary>
        [HttpGet("reorder-items-count")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> GetReorderItemsCount()
        {
            try
            {
                _logger.LogInformation("Getting reorder items count...");

                // Get all pending reorder alerts
                var pendingReorders = await _context.Reorders
                    .Where(r => !r.IsOrdered)
                    .ToListAsync();

                var totalPendingReorders = pendingReorders.Count;
                _logger.LogInformation($"Total pending reorders: {totalPendingReorders}");

                var totalPendingCost = pendingReorders.Sum(r => r.EstimatedCost);

                // Get approved reorders (not yet ordered)
                var approvedReordersCount = pendingReorders.Count(r => r.IsApproved);

                // Get urgent reorders
                var urgentReordersCount = pendingReorders.Count(r =>
                    r.Priority == "Critical" || r.Priority == "High");

                // Get historical reorder statistics
                var totalReorderHistory = await _context.Reorders.CountAsync();
                var completedReorders = await _context.Reorders
                    .Where(r => r.IsOrdered)
                    .CountAsync();

                var completionRate = totalReorderHistory > 0
                    ? Math.Round((double)completedReorders / totalReorderHistory * 100, 2)
                    : 0;

                // Calculate reorder efficiency metrics
                var totalInventoryValue = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .SumAsync(i => (decimal?)i.Quantity * i.UnitPrice) ?? 0;

                var reorderCostPercentage = totalInventoryValue > 0
                    ? Math.Round(totalPendingCost / totalInventoryValue * 100, 2)
                    : 0;

                return Ok(new
                {
                    Message = "Reorder alerts dashboard statistics",
                    TotalPendingReorders = totalPendingReorders,
                    TotalPendingCost = Math.Round(totalPendingCost, 2),
                    ApprovedReorders = approvedReordersCount,
                    UrgentReordersCount = urgentReordersCount,
                    CompletionRate = completionRate,
                    Statistics = new
                    {
                        AverageReorderCost = totalPendingReorders > 0
                            ? Math.Round(totalPendingCost / totalPendingReorders, 2)
                            : 0,
                        ReorderCostPercentage = reorderCostPercentage,
                        TotalInventoryValue = Math.Round(totalInventoryValue, 2)
                    },
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving reorder items count: {Message}", ex.Message);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while retrieving reorder statistics.",
                        error = ex.Message,
                        details = ex.InnerException?.Message
                    });
            }
        }

        /// <summary>
        /// GET: api/dashboard/summary
        /// Get comprehensive dashboard summary with all key metrics
        /// </summary>
        /// <returns>Complete dashboard summary</returns>
        [HttpGet("summary")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> GetDashboardSummary()
        {
            try
            {
                // Execute all counts sequentially (simpler and still fast enough)
                var inventorySummary = await GetAllItemsCountInternal();
                var expiredSummary = await GetExpiredItemsCountInternal();
                var wasteSummary = await GetWasteItemsCountInternal();
                var reorderSummary = await GetReorderItemsCountInternal();

                // Calculate overall system health score (0-100)
                var healthScore = CalculateSystemHealthScore(
                    inventorySummary,
                    expiredSummary,
                    wasteSummary,
                    reorderSummary
                );

                // Get recent activities
                var recentActivities = await GetRecentActivities();

                return Ok(new
                {
                    Message = "EcoTrack Dashboard Summary",
                    Timestamp = DateTime.UtcNow,
                    HealthScore = healthScore,
                    Summary = new
                    {
                        Inventory = inventorySummary,
                        ExpiredItems = expiredSummary,
                        WasteManagement = wasteSummary,
                        ReorderAlerts = reorderSummary
                    },
                    KeyMetrics = new
                    {
                        TotalInventoryValue = inventorySummary.TotalInventoryValue,
                        TotalWasteValue = wasteSummary.TotalWasteValue,
                        TotalReorderCost = reorderSummary.TotalPendingCost,
                        CriticalAlerts = expiredSummary.UrgentExpiryItems + reorderSummary.UrgentReordersCount
                    },
                    RecentActivities = recentActivities,
                    SystemStatus = healthScore >= 80 ? "Healthy" :
                                  healthScore >= 60 ? "Needs Attention" :
                                  "Requires Immediate Action"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving dashboard summary");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving dashboard summary." });
            }
        }

        #region Private Helper Methods

        private async Task<InventorySummary> GetAllItemsCountInternal()
        {
            var totalItems = await _context.InventoryItems
                .Where(i => i.IsActive)
                .CountAsync();

            var lowStockItems = await _context.InventoryItems
                .Where(i => i.IsActive && i.Quantity < 100)
                .CountAsync();

            var totalInventoryValue = await _context.InventoryItems
                .Where(i => i.IsActive)
                .SumAsync(i => i.Quantity * i.UnitPrice);

            var expiringSoon = await _context.InventoryItems
                .Where(i => i.IsActive && i.ExpiryDate <= DateTime.UtcNow.AddDays(30) && i.ExpiryDate > DateTime.UtcNow)
                .CountAsync();

            return new InventorySummary
            {
                TotalItems = totalItems,
                LowStockItems = lowStockItems,
                TotalInventoryValue = totalInventoryValue,
                ExpiringSoonItems = expiringSoon
            };
        }

        private async Task<ExpiredSummary> GetExpiredItemsCountInternal()
        {
            var now = DateTime.UtcNow;
            var expiredItems = await _context.InventoryItems
                .Where(i => i.IsActive && i.ExpiryDate <= now)
                .CountAsync();

            var expiringSoon = await _context.InventoryItems
                .Where(i => i.IsActive && i.ExpiryDate > now && i.ExpiryDate <= now.AddDays(7))
                .CountAsync();

            var activeAlerts = await _context.ExpiryAlerts
                .Where(e => !e.IsResolved)
                .CountAsync();

            var urgentExpiryItems = await _context.InventoryItems
                .Where(i => i.IsActive && i.ExpiryDate > now && i.ExpiryDate <= now.AddDays(2))
                .CountAsync();

            return new ExpiredSummary
            {
                ExpiredItems = expiredItems,
                ExpiringSoonItems = expiringSoon,
                ActiveAlerts = activeAlerts,
                UrgentExpiryItems = urgentExpiryItems
            };
        }

        private async Task<WasteSummary> GetWasteItemsCountInternal()
        {
            var totalWasteRecords = await _context.WasteRecords.CountAsync();
            var totalWasteValue = await _context.WasteRecords.SumAsync(w => w.TotalValue);

            var startOfMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
            var wasteThisMonth = await _context.WasteRecords
                .Where(w => w.WasteDate >= startOfMonth)
                .SumAsync(w => w.TotalValue);

            return new WasteSummary
            {
                TotalWasteRecords = totalWasteRecords,
                TotalWasteValue = totalWasteValue,
                WasteThisMonth = wasteThisMonth
            };
        }

        private async Task<ReorderSummary> GetReorderItemsCountInternal()
        {
            var pendingReorders = await _context.Reorders
                .Where(r => !r.IsOrdered)
                .ToListAsync();

            var totalPendingReorders = pendingReorders.Count;
            var totalPendingCost = pendingReorders.Sum(r => r.EstimatedCost);
            var approvedReorders = pendingReorders.Count(r => r.IsApproved);
            var urgentReorders = pendingReorders.Count(r => r.Priority == "Critical" || r.Priority == "High");

            return new ReorderSummary
            {
                TotalPendingReorders = totalPendingReorders,
                TotalPendingCost = totalPendingCost,
                ApprovedReorders = approvedReorders,
                UrgentReordersCount = urgentReorders
            };
        }

        private async Task<List<object>> GetRecentActivities()
        {
            var activities = new List<object>();

            // Recent waste records
            var recentWaste = await _context.WasteRecords
                .OrderByDescending(w => w.WasteDate)
                .Take(5)
                .Select(w => new
                {
                    Type = "Waste Recorded",
                    Description = $"{w.QuantityWasted} {w.UnitOfMeasure} of {w.ItemName} wasted",
                    Reason = w.WasteReason,
                    Value = w.TotalValue,
                    Timestamp = w.WasteDate
                })
                .ToListAsync();
            activities.AddRange(recentWaste);

            // Recent reorders
            var recentReorders = await _context.Reorders
                .OrderByDescending(r => r.SuggestedDate)
                .Take(5)
                .Select(r => new
                {
                    Type = "Reorder Alert",
                    Description = $"{r.Quantity} {r.UnitOfMeasure} of {r.ItemName} suggested for reorder",
                    Priority = r.Priority,
                    Value = r.EstimatedCost,
                    Timestamp = r.SuggestedDate
                })
                .ToListAsync();
            activities.AddRange(recentReorders);

            // Recent expiry alerts
            var recentAlerts = await _context.ExpiryAlerts
                .OrderByDescending(e => e.AlertGeneratedDate)
                .Take(5)
                .Select(e => new
                {
                    Type = "Expiry Alert",
                    Description = $"{e.Quantity} {e.UnitOfMeasure} of {e.ItemName} expiring in {e.DaysUntilExpiry} days",
                    AlertLevel = e.AlertLevel,
                    Timestamp = e.AlertGeneratedDate
                })
                .ToListAsync();
            activities.AddRange(recentAlerts);

            return activities.OrderByDescending(a =>
            {
                // Extract timestamp from dynamic object
                var type = a.GetType();
                var timestampProp = type.GetProperty("Timestamp");
                return timestampProp?.GetValue(a) as DateTime? ?? DateTime.MinValue;
            }).Take(10).ToList();
        }

        private int CalculateSystemHealthScore(
            InventorySummary inventorySummary,
            ExpiredSummary expiredSummary,
            WasteSummary wasteSummary,
            ReorderSummary reorderSummary)
        {
            int score = 100;

            // Deduct points for low stock (more than 20% of items)
            if (inventorySummary.TotalItems > 0)
            {
                var lowStockPercentage = (double)inventorySummary.LowStockItems / (double)inventorySummary.TotalItems * 100;
                if (lowStockPercentage > 20) score -= 20;
                else if (lowStockPercentage > 10) score -= 10;
            }

            // Deduct points for expired items
            if (expiredSummary.ExpiredItems > 0) score -= 15;
            if (expiredSummary.UrgentExpiryItems > 5) score -= 10;

            // Deduct points for waste (if waste > 5% of inventory value)
            if (inventorySummary.TotalInventoryValue > 0)
            {
                var wastePercentage = wasteSummary.TotalWasteValue / inventorySummary.TotalInventoryValue * 100;
                if (wastePercentage > 5) score -= 15;
                else if (wastePercentage > 2) score -= 5;
            }

            // Deduct points for urgent reorders
            if (reorderSummary.UrgentReordersCount > 10) score -= 20;
            else if (reorderSummary.UrgentReordersCount > 5) score -= 10;

            return Math.Max(0, Math.Min(100, score));
        }

        #endregion
    }
}