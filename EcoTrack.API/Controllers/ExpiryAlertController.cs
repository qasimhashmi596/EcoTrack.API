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
    public class ExpiryAlertController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ExpiryAlertController> _logger;

        public ExpiryAlertController(AppDbContext context, ILogger<ExpiryAlertController> logger)
        {
            _context = context;
            _logger = logger;
        }

        


        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetExpiryItems(
            [FromQuery] string? category = null,
            [FromQuery] string? search = null,
            [FromQuery] int days = 730,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                if (page < 1 || pageSize < 1 || pageSize > 100)
                {
                    return BadRequest("Invalid pagination parameters.");
                }

                if (days <= 0)
                {
                    return BadRequest("Days parameter must be greater than 0.");
                }

                var cutoffDate = DateTime.UtcNow.AddDays(days);
                var now = DateTime.UtcNow;

                // Step 1: Find inventory items that are expiring soon
                var inventoryQuery = _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= cutoffDate && i.ExpiryDate > DateTime.UtcNow)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(category))
                {
                    inventoryQuery = inventoryQuery.Where(i => i.Category == category);
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    inventoryQuery = inventoryQuery.Where(i =>
                        i.ItemName.ToLower().Contains(search) ||
                        (i.Description != null && i.Description.ToLower().Contains(search)) ||
                        i.BatchNumber.ToLower().Contains(search) ||
                        i.Barcode.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await inventoryQuery.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Get paginated inventory items
                var inventoryItems = await inventoryQuery
                    .OrderBy(i => i.ExpiryDate)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                var alerts = new List<ExpiryAlertDto>();

                foreach (var item in inventoryItems)
                {
                    var daysUntilExpiry = (int)Math.Ceiling((item.ExpiryDate - now).TotalDays);
                    var alertLevel = GetAlertLevel(item.ExpiryDate);

                    // Check if alert already exists
                    var existingAlert = await _context.ExpiryAlerts
                        .FirstOrDefaultAsync(e => e.ItemId == item.ItemId && !e.IsResolved);

                    if (existingAlert == null)
                    {
                        // Create new alert
                        var alertEntity = new ExpiryAlert
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            ExpiryDate = item.ExpiryDate,
                            ManufactureDate = item.ManufactureDate,
                            DaysUntilExpiry = daysUntilExpiry,
                            AlertLevel = alertLevel,
                            AlertGeneratedDate = now,
                            IsRead = false,
                            IsResolved = false,
                            ResolutionNotes = "" // ADD THIS - Required field
                        };
                        _context.ExpiryAlerts.Add(alertEntity);

                        // Save immediately to get the AlertId
                        await _context.SaveChangesAsync();

                        // Add to DTO list with the generated AlertId
                        alerts.Add(new ExpiryAlertDto
                        {
                            AlertId = alertEntity.AlertId,
                            ItemId = alertEntity.ItemId,
                            ItemName = alertEntity.ItemName,
                            BatchNumber = alertEntity.BatchNumber,
                            Barcode = alertEntity.Barcode,
                            Quantity = alertEntity.Quantity,
                            UnitOfMeasure = alertEntity.UnitOfMeasure,
                            ExpiryDate = alertEntity.ExpiryDate,
                            ManufactureDate = alertEntity.  ManufactureDate,    
                            DaysUntilExpiry = alertEntity.DaysUntilExpiry,
                            AlertLevel = alertEntity.AlertLevel,
                            IsRead = alertEntity.IsRead,
                            IsResolved = alertEntity.IsResolved
                        });
                    }
                    else
                    {
                        // Update existing alert
                        existingAlert.DaysUntilExpiry = daysUntilExpiry;
                        existingAlert.AlertLevel = alertLevel;
                        existingAlert.AlertGeneratedDate = now;
                        existingAlert.IsRead = false; // Mark as unread since it's updated

                        // Add to DTO list
                        alerts.Add(new ExpiryAlertDto
                        {
                            AlertId = existingAlert.AlertId,
                            ItemId = existingAlert.ItemId,
                            ItemName = existingAlert.ItemName,
                            BatchNumber = existingAlert.BatchNumber,
                            Barcode = existingAlert.Barcode,
                            Quantity = existingAlert.Quantity,
                            UnitOfMeasure = existingAlert.UnitOfMeasure,
                            ExpiryDate = existingAlert.ExpiryDate,
                            ManufactureDate = existingAlert.ManufactureDate,    
                            DaysUntilExpiry = existingAlert.DaysUntilExpiry,
                            AlertLevel = existingAlert.AlertLevel,
                            IsRead = existingAlert.IsRead,
                            IsResolved = existingAlert.IsResolved
                        });
                    }
                }

                // Save all updates to database (for existing alerts)
                await _context.SaveChangesAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(alerts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving expiry items");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while retrieving expiry items.",
                        error = ex.Message
                    });
            }
        }


        /// <summary>
        /// Get a specific expiry alert by Alert ID
        /// </summary>
        /// <param name="alertId">Expiry Alert ID</param>
        /// <returns>Expiry alert details</returns>
        [HttpGet("alert/{alertId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ExpiryAlertDto>> GetExpiryAlertById(int alertId)
        {
            try
            {
                var alert = await _context.ExpiryAlerts
                    .Include(e => e.InventoryItem)
                    .Include(e => e.ResolvedBy)
                    .Where(e => e.AlertId == alertId)
                    .Select(e => new ExpiryAlertDto
                    {
                        AlertId = e.AlertId,
                        ItemId = e.ItemId,
                        ItemName = e.ItemName,
                        BatchNumber = e.BatchNumber,
                        Barcode = e.Barcode,
                        Quantity = e.Quantity,
                        UnitOfMeasure = e.UnitOfMeasure,
                        ExpiryDate = e.ExpiryDate,
                        ManufactureDate = e.ManufactureDate,
                        DaysUntilExpiry = e.DaysUntilExpiry,
                        AlertLevel = e.AlertLevel,
                        //AlertGeneratedDate = e.AlertGeneratedDate,
                        //AlertSentDate = e.AlertSentDate,
                        IsRead = e.IsRead,
                        IsResolved = e.IsResolved,
                        //ResolvedByUserId = e.ResolvedByUserId,
                        //ResolutionDate = e.ResolutionDate,
                        //ResolutionNotes = e.ResolutionNotes
                    })
                    .FirstOrDefaultAsync();

                if (alert == null)
                {
                    return NotFound(new { message = $"Expiry alert with ID {alertId} not found." });
                }

                // Mark as read if not already
                var alertEntity = await _context.ExpiryAlerts.FindAsync(alertId);
                if (alertEntity != null && !alertEntity.IsRead)
                {
                    alertEntity.IsRead = true;
                    await _context.SaveChangesAsync();
                }

                return Ok(alert);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving expiry alert with ID {alertId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the expiry alert." });
            }
        }

        /// <summary>
        /// Delete an expiry alert (mark as resolved)
        /// </summary>
        /// <param name="alertId">Expiry Alert ID</param>
        /// <param name="resolutionNotes">Optional resolution notes</param>
        /// <returns>Result of deletion/resolution</returns>
        [HttpDelete("alert/{alertId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteExpiryAlert(int alertId)
        {
            try
            {
                var alert = await _context.ExpiryAlerts
                    .FirstOrDefaultAsync(e => e.AlertId == alertId);

                if (alert == null)
                {
                    return NotFound(new { message = $"Expiry alert with ID {alertId} not found." });
                }

                // Get alert info before deletion for logging
                var alertName = alert.ItemName;
                var alertItemId = alert.ItemId;

                // HARD DELETE - Remove from database
                _context.ExpiryAlerts.Remove(alert);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Deleted expiry alert: {alertName} (Alert ID: {alertId})");

                return Ok(new
                {
                    message = $"Expiry alert for '{alertName}' has been permanently deleted.",
                    alertId = alertId,
                    itemId = alertItemId,
                    itemName = alertName,
                    deletedAt = DateTime.UtcNow,
                    operation = "hard_delete"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting expiry alert with ID {alertId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the expiry alert." });
            }
        }













       

        [HttpGet("daily")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetDailyExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(1, "Daily", true);
        }

        [HttpGet("weekly")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetWeeklyExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(7, "Weekly", true);
        }

        [HttpGet("monthly")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetMonthlyExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(30, "Monthly", true);
        }

        [HttpGet("3months")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetThreeMonthsExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(90, "3 Months", true);
        }

        [HttpGet("6months")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetSixMonthsExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(180, "6 Months", true);
        }

        [HttpGet("yearly")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetYearlyExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(365, "Yearly", true);
        }

        [HttpGet("2years")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetTwoYearsExpiryItems()
        {
            return await GetExpiryItemsByTimeframe(730, "2 Years", true);
        }

        /// <summary>
        /// Helper method to get expiry items by timeframe
        /// </summary>
        /// <param name="days">Number of days from now</param>
        /// <param name="timeframeLabel">Label for the timeframe</param>
        /// <param name="includeExpired">Whether to include already expired items</param>
        /// <returns>List of expiry items within the timeframe</returns>
        private async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetExpiryItemsByTimeframe(int days, string timeframeLabel, bool includeExpired = false)
        {
            try
            {
                var cutoffDate = DateTime.UtcNow.AddDays(days);
                var now = DateTime.UtcNow;

                _logger.LogInformation($"Getting {timeframeLabel} expiry items. Cutoff: {cutoffDate}, Now: {now}");

                // Build query
                var query = _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= cutoffDate)
                    .AsQueryable();

                if (!includeExpired)
                {
                    query = query.Where(i => i.ExpiryDate > now);
                }

                // Find inventory items
                var inventoryItems = await query
                    .OrderBy(i => i.ExpiryDate)
                    .ToListAsync();

                _logger.LogInformation($"Found {inventoryItems.Count} active items expiring within {days} days");

                if (inventoryItems.Count == 0)
                {
                    // Return empty array (not object) to match IEnumerable<ExpiryAlertDto>
                    return Ok(new List<ExpiryAlertDto>());
                }

                var alerts = new List<ExpiryAlertDto>();

                foreach (var item in inventoryItems)
                {
                    var daysUntilExpiry = (int)Math.Ceiling((item.ExpiryDate - now).TotalDays);
                    var alertLevel = GetAlertLevel(item.ExpiryDate);

                    // Check if alert already exists
                    var existingAlert = await _context.ExpiryAlerts
                        .FirstOrDefaultAsync(e => e.ItemId == item.ItemId && !e.IsResolved);

                    if (existingAlert == null)
                    {
                        // Create new alert
                        var alertEntity = new ExpiryAlert
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            ExpiryDate = item.ExpiryDate,
                            ManufactureDate = item.ManufactureDate,
                            DaysUntilExpiry = daysUntilExpiry,
                            AlertLevel = alertLevel,
                            AlertGeneratedDate = now,
                            IsRead = false,
                            IsResolved = false,
                            ResolutionNotes = ""
                        };
                        _context.ExpiryAlerts.Add(alertEntity);

                        // Save to get AlertId
                        await _context.SaveChangesAsync();

                        alerts.Add(new ExpiryAlertDto
                        {
                            AlertId = alertEntity.AlertId,
                            ItemId = alertEntity.ItemId,
                            ItemName = alertEntity.ItemName,
                            BatchNumber = alertEntity.BatchNumber,
                            Barcode = alertEntity.Barcode,
                            Quantity = alertEntity.Quantity,
                            UnitOfMeasure = alertEntity.UnitOfMeasure,
                            ExpiryDate = alertEntity.ExpiryDate,
                            ManufactureDate = alertEntity.ManufactureDate,  
                            DaysUntilExpiry = alertEntity.DaysUntilExpiry,
                            AlertLevel = alertEntity.AlertLevel,
                            IsRead = alertEntity.IsRead,
                            IsResolved = alertEntity.IsResolved
                        });
                    }
                    else
                    {
                        // Update existing alert
                        existingAlert.DaysUntilExpiry = daysUntilExpiry;
                        existingAlert.AlertLevel = alertLevel;
                        existingAlert.AlertGeneratedDate = now;
                        existingAlert.IsRead = false;

                        // Save updates
                        await _context.SaveChangesAsync();

                        alerts.Add(new ExpiryAlertDto
                        {
                            AlertId = existingAlert.AlertId,
                            ItemId = existingAlert.ItemId,
                            ItemName = existingAlert.ItemName,
                            BatchNumber = existingAlert.BatchNumber,
                            Barcode = existingAlert.Barcode,
                            Quantity = existingAlert.Quantity,
                            UnitOfMeasure = existingAlert.UnitOfMeasure,
                            ExpiryDate = existingAlert.ExpiryDate,
                            ManufactureDate = existingAlert.ManufactureDate,    
                            DaysUntilExpiry = existingAlert.DaysUntilExpiry,
                            AlertLevel = existingAlert.AlertLevel,
                            IsRead = existingAlert.IsRead,
                            IsResolved = existingAlert.IsResolved
                        });
                    }
                }

                _logger.LogInformation($"Returning {alerts.Count} alerts for {timeframeLabel}");
                return Ok(alerts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving {timeframeLabel} expiry items");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = $"An error occurred while retrieving {timeframeLabel} expiry items." });
            }
        }







        [HttpPost("generate-alerts")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GenerateExpiryAlerts([FromQuery] int days = 30)
        {
            try
            {
                if (days <= 0)
                {
                    return BadRequest("Days parameter must be greater than 0.");
                }

                var cutoffDate = DateTime.UtcNow.AddDays(days);
                var items = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= cutoffDate && i.ExpiryDate > DateTime.UtcNow)
                    .ToListAsync();

                var alertsCreated = 0;
                var alertsUpdated = 0;
                var now = DateTime.UtcNow;

                foreach (var item in items)
                {
                    var daysUntilExpiry = (int)Math.Ceiling((item.ExpiryDate - now).TotalDays);
                    var alertLevel = GetAlertLevel(item.ExpiryDate);

                    // Check for existing alert
                    var existingAlert = await _context.ExpiryAlerts
                        .FirstOrDefaultAsync(e => e.ItemId == item.ItemId && !e.IsResolved);

                    if (existingAlert != null)
                    {
                        // Update existing alert if expiry date changed or alert level changed
                        if (existingAlert.ExpiryDate != item.ExpiryDate ||
                            existingAlert.DaysUntilExpiry != daysUntilExpiry ||
                            existingAlert.AlertLevel != alertLevel)
                        {
                            existingAlert.ExpiryDate = item.ExpiryDate;
                            existingAlert.DaysUntilExpiry = daysUntilExpiry;
                            existingAlert.AlertLevel = alertLevel;
                            existingAlert.AlertGeneratedDate = now;
                            alertsUpdated++;
                        }
                    }
                    else
                    {
                        // Create new alert
                        var alert = new ExpiryAlert
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            ExpiryDate = item.ExpiryDate,
                            ManufactureDate = item.ManufactureDate, 
                            DaysUntilExpiry = daysUntilExpiry,
                            AlertLevel = alertLevel,
                            AlertGeneratedDate = now,
                            IsRead = false,
                            IsResolved = false
                        };
                        _context.ExpiryAlerts.Add(alert);
                        alertsCreated++;
                    }
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Expiry alerts generated successfully.",
                    totalItemsChecked = items.Count,
                    alertsCreated = alertsCreated,
                    alertsUpdated = alertsUpdated,
                    totalActiveAlerts = await _context.ExpiryAlerts.CountAsync(e => !e.IsResolved),
                    generatedDate = now
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating expiry alerts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while generating expiry alerts." });
            }
        }

        /// <summary>
        /// Get active expiry alerts
        /// </summary>
        /// <returns>List of active expiry alerts</returns>
        [HttpGet("active-alerts")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ExpiryAlertDto>>> GetActiveExpiryAlerts()
        {
            try
            {
                var alerts = await _context.ExpiryAlerts
                    .Where(e => !e.IsResolved)
                    .OrderByDescending(e => e.AlertLevel)
                    .ThenBy(e => e.DaysUntilExpiry)
                    .Select(e => new ExpiryAlertDto
                    {
                        AlertId = e.AlertId,
                        ItemId = e.ItemId,
                        ItemName = e.ItemName,
                        BatchNumber = e.BatchNumber,
                        Barcode = e.Barcode,
                        Quantity = e.Quantity,
                        UnitOfMeasure = e.UnitOfMeasure,
                        ExpiryDate = e.ExpiryDate,
                        ManufactureDate = e.ManufactureDate,    
                        DaysUntilExpiry = e.DaysUntilExpiry,
                        AlertLevel = e.AlertLevel,
                        IsRead = e.IsRead,
                        IsResolved = e.IsResolved,
                        //AlertGeneratedDate = e.AlertGeneratedDate,
                        //AlertSentDate = e.AlertSentDate
                    })
                    .ToListAsync();

                return Ok(alerts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving active expiry alerts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving active expiry alerts." });
            }
        }

        

        private static string GetAlertLevel(DateTime expiryDate)
        {
            var daysUntilExpiry = (int)Math.Ceiling((expiryDate - DateTime.UtcNow).TotalDays);

            if (daysUntilExpiry <= 0)
                return "Critical"; // Already expired
            else if (daysUntilExpiry <= 7)
                return "Critical"; // Expiring within a week
            else if (daysUntilExpiry <= 30)
                return "Warning"; // Expiring within a month
            else
                return "Info"; // Expiring in more than a month
        }

        /// <summary>
        /// Helper method to get current user ID from JWT token
        /// </summary>
        /// <returns>User ID or 0 if not found</returns>
        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int userId))
            {
                return userId;
            }
            return 0;
        }
    }

    



    public class ExpiryItemDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public string Description { get; set; }
        public string Category { get; set; }
        public int Quantity { get; set; }
        public string UnitOfMeasure { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalValue { get; set; }
        public DateTime ExpiryDate { get; set; }
        public DateTime ManufactureDate { get; set; }   
        public int DaysUntilExpiry { get; set; }
        public string AlertLevel { get; set; }
        public string Supplier { get; set; }
        public string Location { get; set; }
        public string BatchNumber { get; set; }
        public string Barcode { get; set; }
        public bool? HasActiveAlert { get; set; } // Make it nullable
    }
}