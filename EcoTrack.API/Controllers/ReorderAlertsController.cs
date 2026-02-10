using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EcoTrack.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ReorderAlertsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ReorderAlertsController> _logger;
        private const int REORDER_THRESHOLD = 100; // Threshold for low stock alerts

        public ReorderAlertsController(AppDbContext context, ILogger<ReorderAlertsController> logger)
        {
            _context = context;
            _logger = logger;
        }


        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<object>> GetReorderAlerts(
      [FromQuery] string? category = null,
      [FromQuery] string? priority = null,
      [FromQuery] string? search = null,
      [FromQuery] int page = 1,
      [FromQuery] int pageSize = 20)
        {
            try
            {
                if (page < 1 || pageSize < 1 || pageSize > 100)
                {
                    return BadRequest(new { message = "Invalid pagination parameters." });
                }

                // Get all active inventory items with quantity less than threshold
                var lowStockItemsQuery = _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < REORDER_THRESHOLD)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(category))
                {
                    lowStockItemsQuery = lowStockItemsQuery.Where(i => i.Category == category);
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    lowStockItemsQuery = lowStockItemsQuery.Where(i =>
                        i.ItemName.ToLower().Contains(search) ||
                        i.Barcode.ToLower().Contains(search) ||
                        (i.Description != null && i.Description.ToLower().Contains(search)));
                }

                // Get total count for pagination
                var totalCount = await lowStockItemsQuery.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Get paginated low stock items
                var lowStockItems = await lowStockItemsQuery
                    .OrderBy(i => i.Quantity) // Sort by lowest quantity first
                    .ThenBy(i => i.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(i => new
                    {
                        i.ItemId,
                        i.ItemName,
                        i.Description,
                        i.Category,
                        i.UnitPrice,
                        i.Quantity,
                        i.UnitOfMeasure,
                        i.BatchNumber,
                        i.Barcode,
                        i.Supplier,
                        i.Location
                    })
                    .ToListAsync();

                // Get existing reorder alerts for these items in one query
                var itemIds = lowStockItems.Select(i => i.ItemId).ToList();
                var existingAlerts = await _context.Reorders
                    .Where(r => itemIds.Contains(r.ItemId) && !r.IsOrdered)
                    .ToDictionaryAsync(r => r.ItemId, r => r);

                var reorderAlerts = new List<ReorderAlertDto>();
                var newReorders = new List<Reorder>();
                var alertsToUpdate = new List<Reorder>();
                var alertsCreated = 0;
                var alertsUpdated = 0;

                foreach (var item in lowStockItems)
                {
                    // Calculate priority based on stock level
                    var priorityLevel = CalculatePriority(item.Quantity);
                    var suggestedQuantity = CalculateSuggestedReorderQuantity(item.Quantity, item.UnitPrice);

                    // Check if reorder alert already exists
                    if (existingAlerts.TryGetValue(item.ItemId, out var existingAlert))
                    {
                        // Update existing alert if needed
                        var needsUpdate = false;

                        if (existingAlert.Quantity != item.Quantity)
                        {
                            existingAlert.Quantity = item.Quantity;
                            needsUpdate = true;
                        }

                        if (existingAlert.Priority != priorityLevel)
                        {
                            existingAlert.Priority = priorityLevel;
                            needsUpdate = true;
                        }

                        var newSuggestedQuantity = CalculateSuggestedReorderQuantity(item.Quantity, item.UnitPrice);
                        if (existingAlert.SuggestedQuantity != newSuggestedQuantity)
                        {
                            existingAlert.SuggestedQuantity = newSuggestedQuantity;
                            existingAlert.EstimatedCost = newSuggestedQuantity * item.UnitPrice;
                            needsUpdate = true;
                        }

                        if (needsUpdate)
                        {
                            existingAlert.SuggestedDate = DateTime.UtcNow;
                            if (!alertsToUpdate.Contains(existingAlert))
                            {
                                alertsToUpdate.Add(existingAlert);
                            }
                            alertsUpdated++;
                        }

                        // Add to DTO list
                        reorderAlerts.Add(new ReorderAlertDto
                        {
                            ReorderId = existingAlert.ReorderId,
                            ItemId = existingAlert.ItemId,
                            ItemName = existingAlert.ItemName,
                            BatchNumber = existingAlert.BatchNumber,
                            Barcode = existingAlert.Barcode,
                            Quantity = existingAlert.Quantity,
                            UnitOfMeasure = existingAlert.UnitOfMeasure,
                            SuggestedQuantity = existingAlert.SuggestedQuantity,
                            EstimatedCost = existingAlert.EstimatedCost,
                            Priority = existingAlert.Priority,
                            IsApproved = existingAlert.IsApproved,
                            IsOrdered = existingAlert.IsOrdered,
                            SuggestedDate = existingAlert.SuggestedDate
                        });
                    }
                    else
                    {
                        // Create new reorder alert - FIXED: Add empty string for OrderNotes
                        var reorder = new Reorder
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            SuggestedQuantity = suggestedQuantity,
                            EstimatedCost = suggestedQuantity * item.UnitPrice,
                            SuggestedDate = DateTime.UtcNow,
                            Priority = priorityLevel,
                            IsApproved = false,
                            IsOrdered = false,
                            OrderNotes = string.Empty // FIX: Add empty string instead of null
                        };

                        newReorders.Add(reorder);
                        alertsCreated++;

                        // Add to DTO list (with placeholder ReorderId)
                        reorderAlerts.Add(new ReorderAlertDto
                        {
                            ReorderId = 0, // Will be updated after save
                            ItemId = reorder.ItemId,
                            ItemName = reorder.ItemName,
                            BatchNumber = reorder.BatchNumber,
                            Barcode = reorder.Barcode,
                            Quantity = reorder.Quantity,
                            UnitOfMeasure = reorder.UnitOfMeasure,
                            SuggestedQuantity = reorder.SuggestedQuantity,
                            EstimatedCost = reorder.EstimatedCost,
                            Priority = reorder.Priority,
                            IsApproved = reorder.IsApproved,
                            IsOrdered = reorder.IsOrdered,
                            SuggestedDate = reorder.SuggestedDate
                        });
                    }
                }

                // Save all database changes at once
                if (newReorders.Any() || alertsToUpdate.Any())
                {
                    try
                    {
                        // Log what we're trying to save
                        _logger.LogInformation($"Attempting to save {newReorders.Count} new reorders and update {alertsToUpdate.Count} existing alerts");

                        // Add new reorders
                        if (newReorders.Any())
                        {
                            _context.Reorders.AddRange(newReorders);
                        }

                        // Save changes
                        var saveResult = await _context.SaveChangesAsync();
                        _logger.LogInformation($"SaveChangesAsync completed. Result: {saveResult} rows affected");

                        // Update ReorderId in DTOs for newly created alerts
                        if (newReorders.Any())
                        {
                            for (int i = 0; i < newReorders.Count; i++)
                            {
                                var index = reorderAlerts.FindIndex(r =>
                                    r.ItemId == newReorders[i].ItemId && r.ReorderId == 0);
                                if (index != -1)
                                {
                                    reorderAlerts[index].ReorderId = newReorders[i].ReorderId;
                                }
                            }
                        }
                    }
                    catch (DbUpdateException dbEx)
                    {
                        _logger.LogError(dbEx, "Database error while saving reorder alerts");
                        // Return error details in response for debugging
                        return StatusCode(StatusCodes.Status500InternalServerError,
                            new
                            {
                                message = "Database error while saving reorder alerts.",
                                error = dbEx.Message,
                                innerError = dbEx.InnerException?.Message,
                                suggestion = "Check database schema and field lengths."
                            });
                    }
                }
                else
                {
                    _logger.LogInformation("No new reorders to create or update");
                }

                // Apply priority filter
                if (!string.IsNullOrEmpty(priority))
                {
                    reorderAlerts = reorderAlerts.Where(r => r.Priority == priority).ToList();
                }

                // Calculate statistics
                var statistics = new
                {
                    TotalLowStockItems = totalCount,
                    HighPriorityCount = reorderAlerts.Count(r => r.Priority == "High"),
                    MediumPriorityCount = reorderAlerts.Count(r => r.Priority == "Medium"),
                    LowPriorityCount = reorderAlerts.Count(r => r.Priority == "Low"),
                    TotalEstimatedCost = reorderAlerts.Sum(r => r.EstimatedCost),
                    AlertsCreated = alertsCreated,
                    AlertsUpdated = alertsUpdated,
                    Threshold = REORDER_THRESHOLD
                };

                // Group by priority for dashboard view
                var priorityGroups = reorderAlerts
                    .GroupBy(r => r.Priority)
                    .Select(g => new
                    {
                        Priority = g.Key,
                        Count = g.Count(),
                        TotalCost = g.Sum(r => r.EstimatedCost),
                        Items = g.Select(r => new
                        {
                            r.ItemName,
                            r.Quantity,
                            r.SuggestedQuantity,
                            r.EstimatedCost
                        })
                    })
                    .ToList();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(new
                {
                    Message = $"Found {reorderAlerts.Count} reorder alerts for items below {REORDER_THRESHOLD} units",
                    Statistics = statistics,
                    PriorityGroups = priorityGroups,
                    ReorderAlerts = reorderAlerts,
                    Pagination = new
                    {
                        CurrentPage = page,
                        PageSize = pageSize,
                        TotalItems = totalCount,
                        TotalPages = totalPages
                    },
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving reorder alerts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while retrieving reorder alerts.",
                        error = ex.Message,
                        innerError = ex.InnerException?.Message
                    });
            }
        }

        // Fixed helper method
        private int CalculateSuggestedReorderQuantity(int currentQuantity, decimal unitPrice)
        {
            // Basic logic: reorder enough to reach 150% of threshold
            var targetQuantity = (int)(REORDER_THRESHOLD * 1.5);
            var suggested = targetQuantity - currentQuantity;

            // Ensure minimum order quantity
            return Math.Max(suggested, 10); // At least 10 units
        }










        /// <summary>
        /// GET: api/reorder-alerts/{reorderId}
        /// Get a specific reorder alert by ID
        /// </summary>
        /// <param name="reorderId">Reorder alert ID</param>
        /// <returns>Reorder alert details</returns>
        [HttpGet("{reorderId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ReorderAlertDto>> GetReorderAlert(int reorderId)
        {
            try
            {
                var reorder = await _context.Reorders
                    .Include(r => r.InventoryItem)
                    .Include(r => r.ApprovedBy)
                    .Where(r => r.ReorderId == reorderId)
                    .Select(r => new ReorderAlertDto
                    {
                        ReorderId = r.ReorderId,
                        ItemId = r.ItemId,
                        ItemName = r.ItemName,
                        BatchNumber = r.BatchNumber,
                        Barcode = r.Barcode,
                        Quantity = r.Quantity,
                        UnitOfMeasure = r.UnitOfMeasure,
                        SuggestedQuantity = r.SuggestedQuantity,
                        EstimatedCost = r.EstimatedCost,
                        Priority = r.Priority,
                        IsApproved = r.IsApproved,
                        IsOrdered = r.IsOrdered,
                        SuggestedDate = r.SuggestedDate,
                        ApprovalDate = r.ApprovalDate,
                        OrderDate = r.OrderDate,
                        OrderNotes = r.OrderNotes,
                        PurchaseOrderNumber = r.PurchaseOrderNumber,
                        ExpectedDeliveryDate = r.ExpectedDeliveryDate,
                        ApprovedByUser = r.ApprovedBy != null ? new
                        {
                            r.ApprovedBy.UserId,
                            r.ApprovedBy.Username,
                            r.ApprovedBy.Email
                        } : null,
                        ItemDetails = r.InventoryItem != null ? new
                        {
                            r.InventoryItem.Category,
                            r.InventoryItem.Description,
                            r.InventoryItem.UnitPrice,
                            r.InventoryItem.Supplier,
                            r.InventoryItem.Location,
                            CurrentStock = r.InventoryItem.Quantity
                        } : null
                    })
                    .FirstOrDefaultAsync();

                if (reorder == null)
                {
                    return NotFound(new { message = $"Reorder alert with ID {reorderId} not found." });
                }

                return Ok(reorder);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving reorder alert with ID {reorderId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the reorder alert." });
            }
        }

        /// <summary>
        /// DELETE: api/reorder-alerts/{reorderId}
        /// Delete a reorder alert
        /// </summary>
        /// <param name="reorderId">Reorder alert ID</param>
        /// <returns>Result of deletion</returns>






        [HttpDelete("{reorderId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteReorderAlert(int reorderId)
        {
            try
            {
                var reorder = await _context.Reorders
                    .FirstOrDefaultAsync(r => r.ReorderId == reorderId);

                if (reorder == null)
                {
                    return NotFound(new { message = $"Reorder alert with ID {reorderId} not found." });
                }

                // Check if reorder is already approved or ordered
                if (reorder.IsApproved || reorder.IsOrdered)
                {
                    return BadRequest(new
                    {
                        message = $"Cannot delete reorder alert with ID {reorderId} because it is already {(reorder.IsOrdered ? "ordered" : "approved")}.",
                        reorderId = reorder.ReorderId,
                        status = reorder.IsOrdered ? "ordered" : "approved"
                    });
                }

                // Find the corresponding inventory item
                var inventoryItem = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == reorder.ItemId && i.IsActive);

                if (inventoryItem == null)
                {
                    // Inventory item might already be deleted, just remove the reorder alert
                    _context.Reorders.Remove(reorder);
                    await _context.SaveChangesAsync();

                    return Ok(new
                    {
                        message = $"Reorder alert for item ID {reorder.ItemId} has been deleted (inventory item not found or already deleted).",
                        reorderId = reorderId,
                        itemId = reorder.ItemId,
                        deletedAt = DateTime.UtcNow
                    });
                }

                // Store info for response before deletion
                var itemName = reorder.ItemName;
                var itemId = reorder.ItemId;
                var inventoryItemName = inventoryItem.ItemName;

                // Delete the inventory item (or soft delete)
                // Option A: Hard delete
                _context.InventoryItems.Remove(inventoryItem);

                // Option B: Soft delete (mark as inactive)
                // inventoryItem.IsActive = false;
                // inventoryItem.LastUpdated = DateTime.UtcNow;

                // Delete the reorder alert
                _context.Reorders.Remove(reorder);

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Deleted reorder alert and inventory item: {itemName} (Reorder ID: {reorderId}, Item ID: {itemId})");

                return Ok(new
                {
                    message = $"Reorder alert and inventory item '{itemName}' have been deleted.",
                    reorderId = reorderId,
                    itemId = itemId,
                    itemName = itemName,
                    inventoryItemDeleted = true,
                    deletedAt = DateTime.UtcNow,
                    operation = "hard_delete_both"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting reorder alert with ID {reorderId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the reorder alert." });
            }
        }



        /// <summary>
        /// GET: api/reorder-alerts/auto
        /// Automatically generate reorder alerts for all items with quantity less than 100
        /// </summary>
        /// <param name="forceUpdate">Force update of existing alerts</param>
        /// <returns>Automatically generated reorder alerts</returns>
        [HttpGet("auto")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<object>> AutoGenerateReorderAlerts([FromQuery] bool forceUpdate = false)
        {
            try
            {
                // Get all active inventory items with quantity less than threshold
                var lowStockItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < REORDER_THRESHOLD)
                    .OrderBy(i => i.Quantity)
                    .ThenBy(i => i.ItemName)
                    .ToListAsync();

                var results = new
                {
                    TotalLowStockItems = lowStockItems.Count,
                    AlertsCreated = 0,
                    AlertsUpdated = 0,
                    AlertsSkipped = 0,
                    Alerts = new List<ReorderAlertDto>(),
                    Details = new List<object>()
                };

                var alertsCreated = 0;
                var alertsUpdated = 0;
                var alertsSkipped = 0;
                var generatedAlerts = new List<ReorderAlertDto>();

                foreach (var item in lowStockItems)
                {
                    var priorityLevel = CalculatePriority(item.Quantity);
                    var suggestedQuantity = CalculateSuggestedReorderQuantity(item);

                    // Check if reorder alert already exists
                    var existingAlert = await _context.Reorders
                        .FirstOrDefaultAsync(r => r.ItemId == item.ItemId && !r.IsOrdered);

                    if (existingAlert == null)
                    {
                        // Create new reorder alert
                        var reorder = new Reorder
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            SuggestedQuantity = suggestedQuantity,
                            EstimatedCost = suggestedQuantity * item.UnitPrice,
                            SuggestedDate = DateTime.UtcNow,
                            Priority = priorityLevel,
                            IsApproved = false,
                            IsOrdered = false
                        };

                        _context.Reorders.Add(reorder);
                        alertsCreated++;

                        // Add to list for response
                        generatedAlerts.Add(new ReorderAlertDto
                        {
                            ReorderId = reorder.ReorderId,
                            ItemId = reorder.ItemId,
                            ItemName = reorder.ItemName,
                            BatchNumber = reorder.BatchNumber,
                            Barcode = reorder.Barcode,
                            Quantity = reorder.Quantity,
                            UnitOfMeasure = reorder.UnitOfMeasure,
                            SuggestedQuantity = reorder.SuggestedQuantity,
                            EstimatedCost = reorder.EstimatedCost,
                            Priority = reorder.Priority,
                            IsApproved = reorder.IsApproved,
                            IsOrdered = reorder.IsOrdered,
                            SuggestedDate = reorder.SuggestedDate
                        });

                        results.Details.Add(new
                        {
                            Action = "Created",
                            ItemName = item.ItemName,
                            CurrentQuantity = item.Quantity,
                            SuggestedQuantity = suggestedQuantity,
                            Priority = priorityLevel,
                            EstimatedCost = reorder.EstimatedCost
                        });
                    }
                    else if (forceUpdate)
                    {
                        // Update existing alert
                        var oldQuantity = existingAlert.Quantity;
                        var oldPriority = existingAlert.Priority;
                        var oldSuggestedQuantity = existingAlert.SuggestedQuantity;

                        existingAlert.Quantity = item.Quantity;
                        existingAlert.Priority = priorityLevel;
                        existingAlert.SuggestedQuantity = suggestedQuantity;
                        existingAlert.EstimatedCost = suggestedQuantity * item.UnitPrice;
                        existingAlert.SuggestedDate = DateTime.UtcNow;

                        alertsUpdated++;

                        // Add to list for response
                        generatedAlerts.Add(new ReorderAlertDto
                        {
                            ReorderId = existingAlert.ReorderId,
                            ItemId = existingAlert.ItemId,
                            ItemName = existingAlert.ItemName,
                            BatchNumber = existingAlert.BatchNumber,
                            Barcode = existingAlert.Barcode,
                            Quantity = existingAlert.Quantity,
                            UnitOfMeasure = existingAlert.UnitOfMeasure,
                            SuggestedQuantity = existingAlert.SuggestedQuantity,
                            EstimatedCost = existingAlert.EstimatedCost,
                            Priority = existingAlert.Priority,
                            IsApproved = existingAlert.IsApproved,
                            IsOrdered = existingAlert.IsOrdered,
                            SuggestedDate = existingAlert.SuggestedDate
                        });

                        results.Details.Add(new
                        {
                            Action = "Updated",
                            ItemName = item.ItemName,
                            PreviousQuantity = oldQuantity,
                            NewQuantity = item.Quantity,
                            PreviousPriority = oldPriority,
                            NewPriority = priorityLevel,
                            PreviousSuggestedQuantity = oldSuggestedQuantity,
                            NewSuggestedQuantity = suggestedQuantity
                        });
                    }
                    else
                    {
                        alertsSkipped++;
                        results.Details.Add(new
                        {
                            Action = "Skipped",
                            ItemName = item.ItemName,
                            Reason = "Alert already exists and forceUpdate is false",
                            ExistingAlertId = existingAlert.ReorderId
                        });
                    }
                }

                // Save all changes
                if (alertsCreated > 0 || (forceUpdate && alertsUpdated > 0))
                {
                    await _context.SaveChangesAsync();
                }

                // Update results with actual counts
                var finalResults = new
                {
                    TotalLowStockItems = lowStockItems.Count,
                    AlertsCreated = alertsCreated,
                    AlertsUpdated = alertsUpdated,
                    AlertsSkipped = alertsSkipped,
                    TotalAlerts = generatedAlerts.Count,
                    Alerts = generatedAlerts,
                    Details = results.Details,
                    Statistics = new
                    {
                        TotalEstimatedCost = generatedAlerts.Sum(r => r.EstimatedCost),
                        HighPriorityCount = generatedAlerts.Count(r => r.Priority == "High"),
                        MediumPriorityCount = generatedAlerts.Count(r => r.Priority == "Medium"),
                        LowPriorityCount = generatedAlerts.Count(r => r.Priority == "Low"),
                        AverageSuggestedQuantity = generatedAlerts.Count > 0 ?
                            generatedAlerts.Average(r => r.SuggestedQuantity) : 0,
                        AverageCurrentQuantity = generatedAlerts.Count > 0 ?
                            generatedAlerts.Average(r => r.Quantity) : 0
                    },
                    GeneratedAt = DateTime.UtcNow,
                    Threshold = REORDER_THRESHOLD
                };

                _logger.LogInformation($"Auto-generated {alertsCreated} new reorder alerts and updated {alertsUpdated} existing alerts");

                return Ok(finalResults);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error auto-generating reorder alerts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while auto-generating reorder alerts." });
            }
        }

        /// <summary>
        /// Helper method to calculate priority based on stock level
        /// </summary>
        private string CalculatePriority(int quantity)
        {
            if (quantity == 0) return "Critical";
            if (quantity < REORDER_THRESHOLD * 0.2) return "High"; // Less than 20% of threshold
            if (quantity < REORDER_THRESHOLD * 0.5) return "Medium"; // Less than 50% of threshold
            return "Low"; // 50-99% of threshold
        }

        /// <summary>
        /// Helper method to calculate suggested reorder quantity
        /// </summary>
        private int CalculateSuggestedReorderQuantity(InventoryItem item)
        {
            // Basic logic: reorder enough to reach 150% of threshold
            var targetQuantity = (int)(REORDER_THRESHOLD * 1.5);
            var suggested = targetQuantity - item.Quantity;

            // Ensure minimum order quantity
            return Math.Max(suggested, 10); // At least 10 units
        }
    }

    /// <summary>
    /// DTO for reorder alerts
    /// </summary>
    public class ReorderAlertDto
    {
        public int ReorderId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public string BatchNumber { get; set; }
        public string Barcode { get; set; }
        public int Quantity { get; set; }
        public string UnitOfMeasure { get; set; } = "Unit";
        public int SuggestedQuantity { get; set; }
        public decimal EstimatedCost { get; set; }
        public string Priority { get; set; }
        public bool IsApproved { get; set; }
        public bool IsOrdered { get; set; }
        public DateTime SuggestedDate { get; set; }
        public DateTime? ApprovalDate { get; set; }
        public DateTime? OrderDate { get; set; }
        public string OrderNotes { get; set; }
        public int? PurchaseOrderNumber { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }
        public object ApprovedByUser { get; set; }
        public object ItemDetails { get; set; }
    }
}