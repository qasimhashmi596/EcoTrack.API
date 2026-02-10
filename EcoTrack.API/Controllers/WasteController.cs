using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace EcoTrack.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class WasteController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<WasteController> _logger;

        public WasteController(AppDbContext context, ILogger<WasteController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Get all waste records with optional filtering
        /// </summary>
        /// <param name="category">Filter by item category</param>
        /// <param name="wasteReason">Filter by waste reason</param>
        /// <param name="startDate">Filter by start date (inclusive)</param>
        /// <param name="endDate">Filter by end date (inclusive)</param>
        /// <param name="search">Search by item name, description, or batch number</param>
        /// <param name="page">Page number (default: 1)</param>
        /// <param name="pageSize">Items per page (default: 20)</param>
        /// <returns>List of waste records</returns>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<WasteRecordDto>>> GetWasteRecords(
            [FromQuery] string? category = null,
            [FromQuery] string? wasteReason = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                if (page < 1 || pageSize < 1 || pageSize > 100)
                {
                    return BadRequest("Invalid pagination parameters.");
                }

                // Base query with includes
                var query = _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .Include(w => w.RecordedBy)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(category))
                {
                    query = query.Where(w => w.InventoryItem.Category == category);
                }

                if (!string.IsNullOrEmpty(wasteReason))
                {
                    query = query.Where(w => w.WasteReason == wasteReason);
                }

                if (startDate.HasValue)
                {
                    query = query.Where(w => w.WasteDate >= startDate.Value.Date);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(w => w.WasteDate <= endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    query = query.Where(w =>
                        w.ItemName.ToLower().Contains(search) ||
                        w.InventoryItem.Description != null &&
                        w.InventoryItem.Description.ToLower().Contains(search) ||
                        w.BatchNumber.ToLower().Contains(search) ||
                        w.Barcode.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Apply pagination and projection
                var wasteRecords = await query
                    .OrderByDescending(w => w.WasteDate)
                    .ThenBy(w => w.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(w => new WasteRecordDto
                    {
                        WasteId = w.WasteId,
                        ItemId = w.ItemId,
                        ItemName = w.ItemName,
                        BatchNumber = w.BatchNumber,
                        Barcode = w.Barcode,
                        QuantityWasted = w.QuantityWasted,
                        UnitOfMeasure = w.UnitOfMeasure,
                        TotalValue = w.TotalValue,
                        WasteReason = w.WasteReason,
                        ReasonDetails = w.ReasonDetails,
                        //WasteDate = w.WasteDate,
                        DisposalMethod = w.DisposalMethod,
                        //RecordedByUser = w.RecordedBy != null ? w.RecordedBy.Username : "Unknown"
                    })
                    .ToListAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                // Calculate summary statistics
                var summary = await query
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        TotalWasteCount = g.Count(),
                        TotalQuantityWasted = g.Sum(w => w.QuantityWasted),
                        TotalWasteValue = g.Sum(w => w.TotalValue),
                        AverageWasteValue = g.Average(w => w.TotalValue)
                    })
                    .FirstOrDefaultAsync();

                return Ok(new
                {
                    WasteRecords = wasteRecords,
                    Summary = summary ?? new
                    {
                        TotalWasteCount = 0,
                        TotalQuantityWasted = 0,
                        TotalWasteValue = 0m,
                        AverageWasteValue = 0m
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving waste records");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving waste records." });
            }
        }

        /// <summary>
        /// Get a specific waste record by ID
        /// </summary>
        /// <param name="wasteId">Waste record ID</param>
        /// <returns>Waste record details</returns>
        [HttpGet("{wasteId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WasteRecordDto>> GetWasteRecord(int wasteId)
        {
            try
            {
                var wasteRecord = await _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .Include(w => w.RecordedBy)
                    .Where(w => w.WasteId == wasteId)
                    .Select(w => new WasteRecordDto
                    {
                        WasteId = w.WasteId,
                        ItemId = w.ItemId,
                        ItemName = w.ItemName,
                        BatchNumber = w.BatchNumber,
                        Barcode = w.Barcode,
                        QuantityWasted = w.QuantityWasted,
                        UnitOfMeasure = w.UnitOfMeasure,
                        TotalValue = w.TotalValue,
                        WasteReason = w.WasteReason,
                        ReasonDetails = w.ReasonDetails,
                        //WasteDate = w.WasteDate,
                        DisposalMethod = w.DisposalMethod,
                        //RecordedByUser = w.RecordedBy != null ? w.RecordedBy.Username : "Unknown",
                        //ItemDetails = new
                        //{
                        //    w.InventoryItem.Category,
                        //    w.InventoryItem.Description,
                        //    w.InventoryItem.UnitPrice,
                        //    w.InventoryItem.Supplier,
                        //    w.InventoryItem.Location,
                        //    w.InventoryItem.ExpiryDate
                        //}
                    })
                    .FirstOrDefaultAsync();

                if (wasteRecord == null)
                {
                    return NotFound(new { message = $"Waste record with ID {wasteId} not found." });
                }

                return Ok(wasteRecord);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving waste record with ID {wasteId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the waste record." });
            }
        }

        /// <summary>
        /// Create a new waste record
        /// </summary>
        /// <param name="wasteRecordDto">Waste record data</param>
        /// <returns>Created waste record</returns>








        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<WasteRecordDto>> CreateWasteRecord([FromBody] WasteRecordDto wasteRecordDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Validate item exists and is active
                var inventoryItem = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == wasteRecordDto.ItemId && i.IsActive);

                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {wasteRecordDto.ItemId} not found or not active." });
                }

                // Validate quantity is available
                if (inventoryItem.Quantity < wasteRecordDto.QuantityWasted)
                {
                    return BadRequest(new
                    {
                        message = $"Insufficient stock. Available: {inventoryItem.Quantity}, Requested: {wasteRecordDto.QuantityWasted}",
                        availableQuantity = inventoryItem.Quantity
                    });
                }

                // Calculate total value
                var totalValue = inventoryItem.UnitPrice * wasteRecordDto.QuantityWasted;

                // Get current user ID
                var currentUserId = GetCurrentUserId();

                // Log before changes
                var oldQuantity = inventoryItem.Quantity;
                _logger.LogInformation($"Creating waste record for item {inventoryItem.ItemName} (ID: {inventoryItem.ItemId}). Old quantity: {oldQuantity}, Waste quantity: {wasteRecordDto.QuantityWasted}");

                // Create waste record WITH WasteDate
                var wasteRecord = new WasteRecord
                {
                    ItemId = wasteRecordDto.ItemId,
                    ItemName = inventoryItem.ItemName,
                    BatchNumber = inventoryItem.BatchNumber,
                    Barcode = inventoryItem.Barcode,
                    QuantityWasted = wasteRecordDto.QuantityWasted,
                    UnitOfMeasure = wasteRecordDto.UnitOfMeasure ?? inventoryItem.UnitOfMeasure,
                    TotalValue = totalValue,
                    WasteReason = wasteRecordDto.WasteReason,
                    ReasonDetails = wasteRecordDto.ReasonDetails,
                    WasteDate = DateTime.UtcNow, // IMPORTANT: Set WasteDate
                    RecordedByUserId = currentUserId,
                    DisposalMethod = wasteRecordDto.DisposalMethod
                };

                // Update inventory quantity
                inventoryItem.Quantity -= wasteRecordDto.QuantityWasted;
                inventoryItem.LastUpdated = DateTime.UtcNow;

                // Explicitly mark as modified
                _context.Entry(inventoryItem).State = EntityState.Modified;

                // Create stock movement record
                var stockMovement = new StockMovement
                {
                    ItemId = inventoryItem.ItemId,
                    ItemName = inventoryItem.ItemName,
                    BatchNumber = inventoryItem.BatchNumber,
                    Barcode = inventoryItem.Barcode,
                    MovementType = "OUT",
                    Quantity = wasteRecordDto.QuantityWasted,
                    UnitOfMeasure = wasteRecord.UnitOfMeasure,
                    MovementDate = DateTime.UtcNow,
                    Reference = "WASTE_RECORD",
                    Notes = $"Waste recorded: {wasteRecordDto.WasteReason}. {wasteRecordDto.ReasonDetails}",
                    PerformedByUserId = currentUserId,
                    UnitPriceAtMovement = inventoryItem.UnitPrice,
                    TotalValue = totalValue
                };

                // Add all entities to context
                _context.WasteRecords.Add(wasteRecord);
                _context.StockMovements.Add(stockMovement);

                // Check if there are any active expiry alerts for this item
                var activeAlerts = await _context.ExpiryAlerts
                    .Where(e => e.ItemId == inventoryItem.ItemId && !e.IsResolved)
                    .ToListAsync();

                // If the item quantity is now zero, mark expiry alerts as resolved
                if (inventoryItem.Quantity == 0 && activeAlerts.Any())
                {
                    foreach (var alert in activeAlerts)
                    {
                        alert.IsResolved = true;
                        alert.ResolutionDate = DateTime.UtcNow;
                        alert.ResolvedByUserId = currentUserId;
                        alert.ResolutionNotes = $"Item depleted due to waste recording (Waste ID: {wasteRecord.WasteId})";
                        _context.Entry(alert).State = EntityState.Modified;
                    }
                }

                // Save all changes with transaction
                await _context.SaveChangesAsync();

                // Log after changes
                _logger.LogInformation($"Waste record created successfully. Waste ID: {wasteRecord.WasteId}, New quantity: {inventoryItem.Quantity}");

                // Update waste analytics
                await UpdateWasteAnalytics(wasteRecord.WasteDate);

                // Return created waste record with full details
                var createdDto = new WasteRecordDto
                {
                    WasteId = wasteRecord.WasteId,
                    ItemId = wasteRecord.ItemId,
                    ItemName = wasteRecord.ItemName,
                    BatchNumber = wasteRecord.BatchNumber,
                    Barcode = wasteRecord.Barcode,
                    QuantityWasted = wasteRecord.QuantityWasted,
                    UnitOfMeasure = wasteRecord.UnitOfMeasure,
                    TotalValue = wasteRecord.TotalValue,
                    WasteReason = wasteRecord.WasteReason,
                    ReasonDetails = wasteRecord.ReasonDetails,
                    DisposalMethod = wasteRecord.DisposalMethod
                };

                return CreatedAtAction(nameof(GetWasteRecord), new { wasteId = wasteRecord.WasteId }, new
                {
                    message = $"Waste record created successfully for '{inventoryItem.ItemName}'.",
                    wasteRecord = createdDto,
                    inventoryUpdate = new
                    {
                        itemId = inventoryItem.ItemId,
                        itemName = inventoryItem.ItemName,
                        newQuantity = inventoryItem.Quantity,
                        previousQuantity = oldQuantity,
                        reduction = wasteRecordDto.QuantityWasted
                    },
                    alertsResolved = activeAlerts.Count
                });
            }
            catch (DbUpdateException dbEx)
            {
                _logger.LogError(dbEx, "Database error creating waste record. Inner exception: {InnerException}", dbEx.InnerException?.Message);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "Database error while creating waste record.",
                        error = dbEx.InnerException?.Message
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating waste record");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while creating the waste record." });
            }
        }




















        /// <summary>
        /// Update an existing waste record
        /// </summary>
        /// <param name="wasteId">Waste record ID</param>
        /// <param name="wasteRecordDto">Updated waste record data</param>
        /// <returns>Updated waste record</returns>
        [HttpPut("{wasteId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<WasteRecordDto>> UpdateWasteRecord(int wasteId, [FromBody] WasteRecordDto wasteRecordDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Find existing waste record
                var wasteRecord = await _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .FirstOrDefaultAsync(w => w.WasteId == wasteId);

                if (wasteRecord == null)
                {
                    return NotFound(new { message = $"Waste record with ID {wasteId} not found." });
                }

                // Check if waste record can be updated (not too old, etc.)
                var daysSinceCreation = (DateTime.UtcNow - wasteRecord.WasteDate).TotalDays;
                if (daysSinceCreation > 30) // Prevent updating records older than 30 days
                {
                    return Conflict(new { message = "Cannot update waste records older than 30 days." });
                }

                // Validate item exists and is active if item ID changed
                if (wasteRecord.ItemId != wasteRecordDto.ItemId)
                {
                    var inventoryItem = await _context.InventoryItems
                        .FirstOrDefaultAsync(i => i.ItemId == wasteRecordDto.ItemId && i.IsActive);

                    if (inventoryItem == null)
                    {
                        return NotFound(new { message = $"Inventory item with ID {wasteRecordDto.ItemId} not found or not active." });
                    }

                    // Update item references
                    wasteRecord.ItemId = wasteRecordDto.ItemId;
                    wasteRecord.ItemName = inventoryItem.ItemName;
                    wasteRecord.BatchNumber = inventoryItem.BatchNumber;
                    wasteRecord.Barcode = inventoryItem.Barcode;
                }

                // Calculate quantity difference for inventory adjustment
                var quantityDifference = wasteRecordDto.QuantityWasted - wasteRecord.QuantityWasted;
                var totalValueDifference = 0m;

                if (quantityDifference != 0)
                {
                    // Get current inventory item
                    var inventoryItem = wasteRecord.InventoryItem;

                    if (quantityDifference > 0)
                    {
                        // Increasing waste quantity - check if enough stock
                        if (inventoryItem.Quantity < quantityDifference)
                        {
                            return BadRequest(new
                            {
                                message = $"Insufficient stock to increase waste quantity. Available: {inventoryItem.Quantity}, Additional needed: {quantityDifference}",
                                availableQuantity = inventoryItem.Quantity
                            });
                        }

                        // Reduce inventory
                        inventoryItem.Quantity -= quantityDifference;
                    }
                    else
                    {
                        // Decreasing waste quantity - add back to inventory
                        inventoryItem.Quantity += Math.Abs(quantityDifference);
                    }

                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    // Calculate value difference
                    totalValueDifference = inventoryItem.UnitPrice * Math.Abs(quantityDifference);
                    wasteRecord.TotalValue = inventoryItem.UnitPrice * wasteRecordDto.QuantityWasted;

                    // Create stock movement for the adjustment
                    var movementType = quantityDifference > 0 ? "OUT" : "IN";
                    var movementNotes = quantityDifference > 0
                        ? $"Waste quantity increased by {quantityDifference}"
                        : $"Waste quantity decreased by {Math.Abs(quantityDifference)}";

                    var stockMovement = new StockMovement
                    {
                        ItemId = inventoryItem.ItemId,
                        ItemName = inventoryItem.ItemName,
                        BatchNumber = inventoryItem.BatchNumber,
                        Barcode = inventoryItem.Barcode,
                        MovementType = movementType,
                        Quantity = Math.Abs(quantityDifference),
                        UnitOfMeasure = wasteRecord.UnitOfMeasure,
                        MovementDate = DateTime.UtcNow,
                        Reference = "WASTE_ADJUSTMENT",
                        Notes = $"{movementNotes} (Waste ID: {wasteId})",
                        PerformedByUserId = GetCurrentUserId(),
                        UnitPriceAtMovement = inventoryItem.UnitPrice,
                        TotalValue = totalValueDifference
                    };

                    _context.StockMovements.Add(stockMovement);
                }

                // Update other waste record properties
                wasteRecord.QuantityWasted = wasteRecordDto.QuantityWasted;
                wasteRecord.UnitOfMeasure = wasteRecordDto.UnitOfMeasure ?? wasteRecord.UnitOfMeasure;
                wasteRecord.WasteReason = wasteRecordDto.WasteReason;
                wasteRecord.ReasonDetails = wasteRecordDto.ReasonDetails;
               // wasteRecord.WasteDate = wasteRecordDto.WasteDate;
                wasteRecord.DisposalMethod = wasteRecordDto.DisposalMethod;

                await _context.SaveChangesAsync();

                // Update waste analytics
                await UpdateWasteAnalytics(wasteRecord.WasteDate);

                _logger.LogInformation($"Updated waste record ID: {wasteId}");

                var updatedDto = new WasteRecordDto
                {
                    WasteId = wasteRecord.WasteId,
                    ItemId = wasteRecord.ItemId,
                    ItemName = wasteRecord.ItemName,
                    BatchNumber = wasteRecord.BatchNumber,
                    Barcode = wasteRecord.Barcode,
                    QuantityWasted = wasteRecord.QuantityWasted,
                    UnitOfMeasure = wasteRecord.UnitOfMeasure,
                    TotalValue = wasteRecord.TotalValue,
                    WasteReason = wasteRecord.WasteReason,
                    ReasonDetails = wasteRecord.ReasonDetails,
                    //WasteDate = wasteRecord.WasteDate,
                    DisposalMethod = wasteRecord.DisposalMethod
                };

                return Ok(new
                {
                    message = $"Waste record updated successfully.",
                    wasteRecord = updatedDto,
                    adjustments = quantityDifference != 0 ? new
                    {
                        quantityDifference,
                        valueDifference = totalValueDifference,
                        movementType = quantityDifference > 0 ? "OUT" : "IN"
                    } : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating waste record with ID {wasteId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while updating the waste record." });
            }
        }

        /// <summary>
        /// Delete a waste record
        /// </summary>
        /// <param name="wasteId">Waste record ID</param>
        /// <returns>Result of deletion</returns>
        [HttpDelete("{wasteId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeleteWasteRecord(int wasteId)
        {
            try
            {
                // Find waste record with inventory item
                var wasteRecord = await _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .FirstOrDefaultAsync(w => w.WasteId == wasteId);

                if (wasteRecord == null)
                {
                    return NotFound(new { message = $"Waste record with ID {wasteId} not found." });
                }

                // Check if record can be deleted (not too old)
                var daysSinceCreation = (DateTime.UtcNow - wasteRecord.WasteDate).TotalDays;
                if (daysSinceCreation > 90) // Prevent deleting records older than 90 days
                {
                    return Conflict(new { message = "Cannot delete waste records older than 90 days for audit purposes." });
                }

                // Restore inventory quantity
                var inventoryItem = wasteRecord.InventoryItem;
                if (inventoryItem != null)
                {
                    inventoryItem.Quantity += wasteRecord.QuantityWasted;
                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    // Create stock movement for restoration
                    var stockMovement = new StockMovement
                    {
                        ItemId = inventoryItem.ItemId,
                        ItemName = inventoryItem.ItemName,
                        BatchNumber = inventoryItem.BatchNumber,
                        Barcode = inventoryItem.Barcode,
                        MovementType = "IN",
                        Quantity = wasteRecord.QuantityWasted,
                        UnitOfMeasure = wasteRecord.UnitOfMeasure,
                        MovementDate = DateTime.UtcNow,
                        Reference = "WASTE_REVERSAL",
                        Notes = $"Waste record deleted (Waste ID: {wasteId}) - Quantity restored",
                        PerformedByUserId = GetCurrentUserId(),
                        UnitPriceAtMovement = inventoryItem.UnitPrice,
                        TotalValue = wasteRecord.TotalValue
                    };

                    _context.StockMovements.Add(stockMovement);
                }

                // Delete the waste record
                _context.WasteRecords.Remove(wasteRecord);
                await _context.SaveChangesAsync();

                // Update waste analytics
                await UpdateWasteAnalytics(wasteRecord.WasteDate);

                _logger.LogInformation($"Deleted waste record ID: {wasteId} for item: {wasteRecord.ItemName}");

                return Ok(new
                {
                    message = $"Waste record for '{wasteRecord.ItemName}' has been deleted and inventory restored.",
                    wasteId = wasteId,
                    itemId = wasteRecord.ItemId,
                    itemName = wasteRecord.ItemName,
                    quantityRestored = wasteRecord.QuantityWasted,
                    valueRestored = wasteRecord.TotalValue,
                    deletedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting waste record with ID {wasteId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the waste record." });
            }
        }

        /// <summary>
        /// Generate CSV report of waste records
        /// </summary>
        /// <param name="startDate">Start date for report</param>
        /// <param name="endDate">End date for report</param>
        /// <param name="category">Filter by category</param>
        /// <param name="wasteReason">Filter by waste reason</param>
        /// <returns>CSV file download</returns>
        [HttpGet("csv-report")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GenerateCsvReport(
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] string? category = null,
            [FromQuery] string? wasteReason = null)
        {
            try
            {
                // Validate date range
                if (startDate.HasValue && endDate.HasValue && startDate > endDate)
                {
                    return BadRequest("Start date cannot be after end date.");
                }

                // Build query
                var query = _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .Include(w => w.RecordedBy)
                    .AsQueryable();

                // Apply filters
                if (startDate.HasValue)
                {
                    query = query.Where(w => w.WasteDate >= startDate.Value.Date);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(w => w.WasteDate <= endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (!string.IsNullOrEmpty(category))
                {
                    query = query.Where(w => w.InventoryItem.Category == category);
                }

                if (!string.IsNullOrEmpty(wasteReason))
                {
                    query = query.Where(w => w.WasteReason == wasteReason);
                }

                // Get data
                var wasteRecords = await query
                    .OrderByDescending(w => w.WasteDate)
                    .ThenBy(w => w.ItemName)
                    .Select(w => new
                    {
                        WasteId = w.WasteId,
                        ItemName = w.ItemName,
                        Category = w.InventoryItem.Category,
                        BatchNumber = w.BatchNumber,
                        Barcode = w.Barcode,
                        QuantityWasted = w.QuantityWasted,
                        UnitOfMeasure = w.UnitOfMeasure,
                        UnitPrice = w.InventoryItem.UnitPrice,
                        TotalValue = w.TotalValue,
                        WasteReason = w.WasteReason,
                        ReasonDetails = w.ReasonDetails,
                        DisposalMethod = w.DisposalMethod,
                        WasteDate = w.WasteDate,
                        RecordedBy = w.RecordedBy != null ? w.RecordedBy.Username : "Unknown",
                        Supplier = w.InventoryItem.Supplier
                    })
                    .ToListAsync();

                // Generate CSV content
                var csvContent = new System.Text.StringBuilder();

                // Add headers
                csvContent.AppendLine("Waste ID,Item Name,Category,Batch Number,Barcode,Quantity Wasted,Unit of Measure,Unit Price,Total Value,Waste Reason,Reason Details,Disposal Method,Waste Date,Recorded By,Supplier");

                // Add data rows
                foreach (var record in wasteRecords)
                {
                    csvContent.AppendLine(
                        $"{record.WasteId}," +
                        $"\"{EscapeCsvField(record.ItemName)}\"," +
                        $"\"{EscapeCsvField(record.Category)}\"," +
                        $"\"{EscapeCsvField(record.BatchNumber)}\"," +
                        $"\"{EscapeCsvField(record.Barcode)}\"," +
                        $"{record.QuantityWasted}," +
                        $"\"{EscapeCsvField(record.UnitOfMeasure)}\"," +
                        $"{record.UnitPrice.ToString("F2", CultureInfo.InvariantCulture)}," +
                        $"{record.TotalValue.ToString("F2", CultureInfo.InvariantCulture)}," +
                        $"\"{EscapeCsvField(record.WasteReason)}\"," +
                        $"\"{EscapeCsvField(record.ReasonDetails)}\"," +
                        $"\"{EscapeCsvField(record.DisposalMethod)}\"," +
                        $"{record.WasteDate:yyyy-MM-dd HH:mm:ss}," +
                        $"\"{EscapeCsvField(record.RecordedBy)}\"," +
                        $"\"{EscapeCsvField(record.Supplier)}\""
                    );
                }

                // Add summary section
                if (wasteRecords.Any())
                {
                    var totalQuantity = wasteRecords.Sum(r => r.QuantityWasted);
                    var totalValue = wasteRecords.Sum(r => r.TotalValue);
                    var averageValue = wasteRecords.Average(r => r.TotalValue);
                    var recordCount = wasteRecords.Count;

                    csvContent.AppendLine();
                    csvContent.AppendLine("SUMMARY");
                    csvContent.AppendLine($"Total Records,{recordCount}");
                    csvContent.AppendLine($"Total Quantity Wasted,{totalQuantity}");
                    csvContent.AppendLine($"Total Waste Value,{totalValue.ToString("F2", CultureInfo.InvariantCulture)}");
                    csvContent.AppendLine($"Average Waste Value,{averageValue.ToString("F2", CultureInfo.InvariantCulture)}");
                    csvContent.AppendLine($"Date Range,{(startDate?.ToString("yyyy-MM-dd") ?? "Start")} to {(endDate?.ToString("yyyy-MM-dd") ?? "End")}");
                    csvContent.AppendLine($"Report Generated,{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
                }

                // Return CSV file
                var fileName = $"waste-report-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
                var bytes = System.Text.Encoding.UTF8.GetBytes(csvContent.ToString());

                _logger.LogInformation($"Generated CSV report with {wasteRecords.Count} records");

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating CSV report");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while generating the CSV report." });
            }
        }

        /// <summary>
        /// Helper method to escape CSV fields
        /// </summary>
        private string EscapeCsvField(string field)
        {
            if (string.IsNullOrEmpty(field))
                return "";

            // Escape double quotes by doubling them
            field = field.Replace("\"", "\"\"");

            // If field contains comma, newline, or double quote, enclose in quotes
            if (field.Contains(",") || field.Contains("\n") || field.Contains("\r") || field.Contains("\""))
            {
                field = $"\"{field}\"";
            }

            return field;
        }

        /// <summary>
        /// Update waste analytics for a specific date
        /// </summary>
        private async Task UpdateWasteAnalytics(DateTime wasteDate)
        {
            try
            {
                // Calculate start and end of month for the waste date
                var startOfMonth = new DateTime(wasteDate.Year, wasteDate.Month, 1);
                var endOfMonth = startOfMonth.AddMonths(1).AddTicks(-1);

                // Get waste records for the month
                var monthlyWaste = await _context.WasteRecords
                    .Include(w => w.InventoryItem)
                    .Where(w => w.WasteDate >= startOfMonth && w.WasteDate <= endOfMonth)
                    .ToListAsync();

                if (!monthlyWaste.Any())
                    return;

                // Calculate analytics
                var totalWasteCount = monthlyWaste.Count;
                var totalWasteValue = monthlyWaste.Sum(w => w.TotalValue);
                var expiredItemsCount = monthlyWaste.Count(w => w.WasteReason == "Expired");
                var damagedItemsCount = monthlyWaste.Count(w => w.WasteReason == "Damaged");

                // Find top waste category
                var topCategory = monthlyWaste
                    .GroupBy(w => w.InventoryItem.Category)
                    .Select(g => new { Category = g.Key, Count = g.Count() })
                    .OrderByDescending(g => g.Count)
                    .FirstOrDefault();

                // Check if analytics already exist for this month
                var existingAnalytics = await _context.WasteAnalytics
                    .FirstOrDefaultAsync(w => w.AnalyticsDate == startOfMonth && w.Period == "Monthly");

                if (existingAnalytics != null)
                {
                    // Update existing analytics
                    existingAnalytics.TotalWasteCount = totalWasteCount;
                    existingAnalytics.TotalWasteValue = totalWasteValue;
                    existingAnalytics.ExpiredItemsCount = expiredItemsCount;
                    existingAnalytics.DamagedItemsCount = damagedItemsCount;
                    existingAnalytics.TopWasteCategory = topCategory?.Category;
                    existingAnalytics.GeneratedDate = DateTime.UtcNow;
                }
                else
                {
                    // Create new analytics
                    var analytics = new WasteAnalytics
                    {
                        AnalyticsDate = startOfMonth,
                        Period = "Monthly",
                        TotalWasteCount = totalWasteCount,
                        TotalWasteValue = totalWasteValue,
                        ExpiredItemsCount = expiredItemsCount,
                        DamagedItemsCount = damagedItemsCount,
                        TopWasteCategory = topCategory?.Category,
                        GeneratedDate = DateTime.UtcNow
                    };

                    _context.WasteAnalytics.Add(analytics);
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating waste analytics");
                // Don't throw - analytics update shouldn't fail the main operation
            }
        }


        
        /// <summary>
        /// DTO for recording waste for an inventory item
        /// </summary>
        public class RecordWasteRequestDto
        {
            [Required]
            [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
            public int Quantity { get; set; }

            [Required]
            [MaxLength(50)]
            public string WasteReason { get; set; } // Expired, Damaged, Spoiled, Quality Issue, Overproduction, etc.

            [MaxLength(500)]
            public string ReasonDetails { get; set; }

            [MaxLength(100)]
            public string DisposalMethod { get; set; } // Recycle, Compost, Landfill, Donation, Return to Supplier

            public string UnitOfMeasure { get; set; }

            public DateTime? WasteDate { get; set; } = DateTime.UtcNow;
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
}