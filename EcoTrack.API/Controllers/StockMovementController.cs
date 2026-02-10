using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EcoTrack.API.Controllers
{
    [Route("api/item-stock-movement")]
    [ApiController]
    [Authorize]
    public class StockMovementController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<StockMovementController> _logger;

        public StockMovementController(AppDbContext context, ILogger<StockMovementController> logger)
        {
            _context = context;
            _logger = logger;
        }

        #region IN Movement Operations

        /// <summary>
        /// Get all IN stock movements with optional filtering
        /// </summary>
        /// <param name="itemId">Filter by inventory item ID</param>
        /// <param name="itemName">Filter by item name</param>
        /// <param name="batchNumber">Filter by batch number</param>
        /// <param name="startDate">Filter by start date (inclusive)</param>
        /// <param name="endDate">Filter by end date (inclusive)</param>
        /// <param name="search">Search by reference or notes</param>
        /// <param name="page">Page number (default: 1)</param>
        /// <param name="pageSize">Items per page (default: 20)</param>
        /// <returns>List of IN stock movements</returns>
        [HttpGet("in")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<StockMovementDto>>> GetInStockMovements(
            [FromQuery] int? itemId = null,
            [FromQuery] string? itemName = null,
            [FromQuery] string? batchNumber = null,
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

                if (startDate.HasValue && endDate.HasValue && startDate > endDate)
                {
                    return BadRequest("Start date cannot be after end date.");
                }

                var query = _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .Include(sm => sm.PerformedBy)
                    .Where(sm => sm.MovementType == "IN")
                    .AsQueryable();

                // Apply filters
                if (itemId.HasValue)
                {
                    query = query.Where(sm => sm.ItemId == itemId.Value);
                }

                if (!string.IsNullOrEmpty(itemName))
                {
                    query = query.Where(sm => sm.ItemName.ToLower().Contains(itemName.ToLower()));
                }

                if (!string.IsNullOrEmpty(batchNumber))
                {
                    query = query.Where(sm => sm.BatchNumber.ToLower().Contains(batchNumber.ToLower()));
                }

                if (startDate.HasValue)
                {
                    query = query.Where(sm => sm.MovementDate >= startDate.Value.Date);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(sm => sm.MovementDate <= endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    query = query.Where(sm =>
                        sm.Reference != null && sm.Reference.ToLower().Contains(search) ||
                        sm.Notes != null && sm.Notes.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Apply pagination
                var movements = await query
                    .OrderByDescending(sm => sm.MovementDate)
                    .ThenBy(sm => sm.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(sm => new StockMovementDto
                    {
                        MovementId = sm.MovementId,
                        ItemId = sm.ItemId,
                        ItemName = sm.ItemName,
                        BatchNumber = sm.BatchNumber,
                        Barcode = sm.Barcode,
                        MovementType = sm.MovementType,
                        Quantity = sm.Quantity,
                        UnitOfMeasure = sm.UnitOfMeasure,
                        MovementDate = sm.MovementDate,
                        Reference = sm.Reference,
                        Notes = sm.Notes,
                        //PerformedByUser = sm.PerformedBy != null ? sm.PerformedBy.Username : "Unknown",
                        UnitPriceAtMovement = sm.UnitPriceAtMovement,
                        //TotalValue = sm.TotalValue
                    })
                    .ToListAsync();

                // Calculate summary statistics
                var summary = await query
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        TotalMovements = g.Count(),
                        TotalQuantity = g.Sum(sm => sm.Quantity),
                        TotalValue = g.Sum(sm => sm.TotalValue),
                        AverageQuantity = g.Average(sm => sm.Quantity),
                        AverageValue = g.Average(sm => sm.TotalValue)
                    })
                    .FirstOrDefaultAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(new
                {
                    StockMovements = movements,
                    //Summary = summary ?? new
                    //{
                    //    TotalMovements = 0,
                    //    TotalQuantity = 0,
                    //    TotalValue = 0m,
                    //    AverageQuantity = 0m,
                    //    AverageValue = 0m
                    //},

                    
        MovementType = "IN",
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving IN stock movements");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving IN stock movements." });
            }
        }

        /// <summary>
        /// Get a specific IN stock movement by ID
        /// </summary>
        /// <param name="movementId">Stock movement ID</param>
        /// <returns>IN stock movement details</returns>
        [HttpGet("in/{movementId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<StockMovementDto>> GetInStockMovement(int movementId)
        {
            try
            {
                var movement = await _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .Include(sm => sm.PerformedBy)
                    .Where(sm => sm.MovementId == movementId && sm.MovementType == "IN")
                    .Select(sm => new StockMovementDto
                    {
                        MovementId = sm.MovementId,
                        ItemId = sm.ItemId,
                        ItemName = sm.ItemName,
                        BatchNumber = sm.BatchNumber,
                        Barcode = sm.Barcode,
                        MovementType = sm.MovementType,
                        Quantity = sm.Quantity,
                        UnitOfMeasure = sm.UnitOfMeasure,
                        MovementDate = sm.MovementDate,
                        Reference = sm.Reference,
                        Notes = sm.Notes,
                        //PerformedByUser = sm.PerformedBy != null ? sm.PerformedBy.Username : "Unknown",
                        UnitPriceAtMovement = sm.UnitPriceAtMovement,
                        //TotalValue = sm.TotalValue,
                        ////ItemDetails = new
                        //{
                        //    sm.InventoryItem.Category,
                        //    sm.InventoryItem.Description,
                        //    sm.InventoryItem.Supplier,
                        //    sm.InventoryItem.Location,
                        //    sm.InventoryItem.ExpiryDate,
                        //    sm.InventoryItem.UnitPrice,
                        //    CurrentQuantity = sm.InventoryItem.Quantity
                        //}
                    })
                    .FirstOrDefaultAsync();

                if (movement == null)
                {
                    return NotFound(new { message = $"IN stock movement with ID {movementId} not found." });
                }

                return Ok(movement);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving IN stock movement with ID {movementId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the IN stock movement." });
            }
        }

        /// <summary>
        /// Create a new IN stock movement (restock)
        /// </summary>
        /// <param name="itemId">Inventory item ID</param>
        /// <param name="movementDto">Stock movement data</param>
        /// <returns>Created stock movement</returns>
        [HttpPost("{itemId}/stock-movement/in")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<StockMovementDto>> CreateInStockMovement(int itemId, [FromBody] CreateStockMovementDto movementDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Validate movement data
                if (movementDto.Quantity <= 0)
                {
                    return BadRequest(new { message = "Quantity must be greater than 0." });
                }

                if (movementDto.UnitPriceAtMovement <= 0)
                {
                    return BadRequest(new { message = "Unit price must be greater than 0." });
                }

                // ✅ ADDED: Check for integer overflow
                if (movementDto.Quantity == int.MaxValue)
                {
                    return BadRequest(new
                    {
                        message = $"Quantity cannot be the maximum integer value ({int.MaxValue}) as it may cause overflow.",
                        maximumAllowed = int.MaxValue - 1
                    });
                }

                // Find inventory item
                var inventoryItem = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == itemId && i.IsActive);

                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {itemId} not found or not active." });
                }

                // ✅ ADDED: Verify item details match
                if (!string.Equals(inventoryItem.ItemName, movementDto.ItemName, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Item name does not match.",
                        expected = inventoryItem.ItemName,
                        received = movementDto.ItemName
                    });
                }

                if (!string.Equals(inventoryItem.BatchNumber, movementDto.BatchNumber, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Batch number does not match.",
                        expected = inventoryItem.BatchNumber,
                        received = movementDto.BatchNumber
                    });
                }

                if (!string.Equals(inventoryItem.Barcode, movementDto.Barcode, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Barcode does not match.",
                        expected = inventoryItem.Barcode,
                        received = movementDto.Barcode
                    });
                }

                // ✅ ADDED: Check for quantity overflow
                if (inventoryItem.Quantity > int.MaxValue - movementDto.Quantity)
                {
                    return BadRequest(new
                    {
                        message = $"Quantity would exceed maximum inventory limit.",
                        currentQuantity = inventoryItem.Quantity,
                        addingQuantity = movementDto.Quantity,
                        maximumAllowed = int.MaxValue,
                        safeMaximum = int.MaxValue - inventoryItem.Quantity
                    });
                }

                // Calculate total value
                var totalValue = movementDto.Quantity * movementDto.UnitPriceAtMovement;

                // Create stock movement
                var stockMovement = new StockMovement
                {
                    ItemId = itemId,
                    ItemName = inventoryItem.ItemName,        // From database
                    BatchNumber = inventoryItem.BatchNumber,  // From database
                    Barcode = inventoryItem.Barcode,          // From database
                    MovementType = "IN",
                    Quantity = movementDto.Quantity,
                    UnitOfMeasure = movementDto.UnitOfMeasure ?? inventoryItem.UnitOfMeasure,
                    MovementDate = movementDto.MovementDate ?? DateTime.UtcNow,
                    Reference = movementDto.Reference,
                    Notes = movementDto.Notes,
                    PerformedByUserId = GetCurrentUserId(),
                    UnitPriceAtMovement = movementDto.UnitPriceAtMovement,
                    TotalValue = totalValue
                };

                // Update inventory quantity
                var oldQuantity = inventoryItem.Quantity;
                inventoryItem.Quantity += movementDto.Quantity;
                inventoryItem.LastUpdated = DateTime.UtcNow;

                // Update unit price if new price is different
                if (movementDto.UpdateItemPrice && movementDto.UnitPriceAtMovement != inventoryItem.UnitPrice)
                {
                    inventoryItem.UnitPrice = movementDto.UnitPriceAtMovement;
                }

                // Add to context
                _context.StockMovements.Add(stockMovement);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Created IN stock movement for item: {inventoryItem.ItemName} (ID: {itemId}, Quantity: {movementDto.Quantity})");

                // Return created movement
                var createdDto = new StockMovementDto
                {
                    MovementId = stockMovement.MovementId,
                    ItemId = stockMovement.ItemId,
                    ItemName = stockMovement.ItemName,
                    BatchNumber = stockMovement.BatchNumber,
                    Barcode = stockMovement.Barcode,
                    MovementType = stockMovement.MovementType,
                    Quantity = stockMovement.Quantity,
                    UnitOfMeasure = stockMovement.UnitOfMeasure,
                    Reference = stockMovement.Reference,
                    Notes = stockMovement.Notes,
                    UnitPriceAtMovement = stockMovement.UnitPriceAtMovement
                };

                return CreatedAtAction(nameof(GetInStockMovement), new { movementId = stockMovement.MovementId }, new
                {
                    message = $"IN stock movement created successfully for '{inventoryItem.ItemName}'.",
                    stockMovement = createdDto,
                    inventoryUpdate = new
                    {
                        itemId = inventoryItem.ItemId,
                        itemName = inventoryItem.ItemName,
                        batchNumber = inventoryItem.BatchNumber,
                        barcode = inventoryItem.Barcode,
                        previousQuantity = oldQuantity,
                        newQuantity = inventoryItem.Quantity,
                        quantityAdded = movementDto.Quantity,
                        unitPriceUpdated = movementDto.UpdateItemPrice && movementDto.UnitPriceAtMovement != inventoryItem.UnitPrice,
                        newUnitPrice = inventoryItem.UnitPrice
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error creating IN stock movement for item ID {itemId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while creating the IN stock movement." });
            }
        }
        [HttpPut("in/{movementId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<StockMovementDto>> UpdateInStockMovement(int movementId, [FromBody] UpdateStockMovementDto movementDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // ✅ ADDED: Validate quantity is not int.MaxValue
                if (movementDto.Quantity == int.MaxValue)
                {
                    return BadRequest(new
                    {
                        message = $"Quantity cannot be the maximum integer value ({int.MaxValue}) as it may cause overflow.",
                        maximumAllowed = int.MaxValue - 1
                    });
                }

                // Find existing movement
                var stockMovement = await _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .FirstOrDefaultAsync(sm => sm.MovementId == movementId && sm.MovementType == "IN");

                if (stockMovement == null)
                {
                    return NotFound(new { message = $"IN stock movement with ID {movementId} not found." });
                }

                // ✅ ADDED: Verify item details match
                if (!string.Equals(stockMovement.ItemName, movementDto.ItemName, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Item name does not match.",
                        expected = stockMovement.ItemName,
                        received = movementDto.ItemName
                    });
                }

                if (!string.Equals(stockMovement.BatchNumber, movementDto.BatchNumber, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Batch number does not match.",
                        expected = stockMovement.BatchNumber,
                        received = movementDto.BatchNumber
                    });
                }

                if (!string.Equals(stockMovement.Barcode, movementDto.Barcode, StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        message = "Barcode does not match.",
                        expected = stockMovement.Barcode,
                        received = movementDto.Barcode
                    });
                }

                // Check if movement can be updated (not too old)
                var daysSinceCreation = (DateTime.UtcNow - stockMovement.MovementDate).TotalDays;
                if (daysSinceCreation > 7) // Prevent updating movements older than 7 days
                {
                    return Conflict(new { message = "Cannot update stock movements older than 7 days." });
                }

                // Calculate quantity difference
                var quantityDifference = movementDto.Quantity - stockMovement.Quantity;
                var totalValueDifference = 0m;

                // Get inventory item
                var inventoryItem = stockMovement.InventoryItem;
                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Associated inventory item not found." });
                }

                if (quantityDifference != 0)
                {
                    // ✅ ADDED: Check for integer overflow
                    if (quantityDifference > 0 && inventoryItem.Quantity > int.MaxValue - quantityDifference)
                    {
                        return BadRequest(new
                        {
                            message = $"Increasing quantity would exceed maximum inventory limit.",
                            currentInventoryQuantity = inventoryItem.Quantity,
                            quantityDifference = quantityDifference,
                            maximumAllowed = int.MaxValue,
                            safeMaximum = int.MaxValue - inventoryItem.Quantity
                        });
                    }

                    // Validate inventory quantity for negative adjustment
                    if (quantityDifference < 0 && inventoryItem.Quantity < Math.Abs(quantityDifference))
                    {
                        return BadRequest(new
                        {
                            message = $"Cannot reduce quantity by {Math.Abs(quantityDifference)}. Available: {inventoryItem.Quantity}",
                            availableQuantity = inventoryItem.Quantity,
                            requestedReduction = Math.Abs(quantityDifference),
                            maximumReductionAllowed = inventoryItem.Quantity
                        });
                    }

                    // Update inventory quantity
                    inventoryItem.Quantity += quantityDifference;
                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    // Calculate value difference
                    totalValueDifference = stockMovement.UnitPriceAtMovement * Math.Abs(quantityDifference);
                    stockMovement.TotalValue = movementDto.Quantity * stockMovement.UnitPriceAtMovement;
                }

                // Update movement properties
                stockMovement.Quantity = movementDto.Quantity;
                stockMovement.UnitOfMeasure = movementDto.UnitOfMeasure ?? stockMovement.UnitOfMeasure;
                stockMovement.MovementDate = movementDto.MovementDate ?? stockMovement.MovementDate;
                stockMovement.Reference = movementDto.Reference;
                stockMovement.Notes = movementDto.Notes;

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Updated IN stock movement ID: {movementId}");

                var updatedDto = new StockMovementDto
                {
                    MovementId = stockMovement.MovementId,
                    ItemId = stockMovement.ItemId,
                    ItemName = stockMovement.ItemName,
                    BatchNumber = stockMovement.BatchNumber,
                    Barcode = stockMovement.Barcode,
                    MovementType = stockMovement.MovementType,
                    Quantity = stockMovement.Quantity,
                    UnitOfMeasure = stockMovement.UnitOfMeasure,
                    Reference = stockMovement.Reference,
                    Notes = stockMovement.Notes,
                    UnitPriceAtMovement = stockMovement.UnitPriceAtMovement
                };

                return Ok(new
                {
                    message = $"IN stock movement updated successfully.",
                    stockMovement = updatedDto,
                    adjustments = quantityDifference != 0 ? new
                    {
                        quantityDifference,
                        valueDifference = totalValueDifference,
                        newInventoryQuantity = inventoryItem.Quantity,
                        inventoryChangePercentage = Math.Round((quantityDifference / (double)inventoryItem.Quantity) * 100, 2)
                    } : null,
                    verification = new
                    {
                        itemNameVerified = true,
                        batchNumberVerified = true,
                        barcodeVerified = true
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating IN stock movement with ID {movementId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while updating the IN stock movement." });
            }
        }



        [HttpDelete("{movementId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> DeleteStockMovement(int movementId)
        {
            try
            {
                // Find movement regardless of type
                var stockMovement = await _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .FirstOrDefaultAsync(sm => sm.MovementId == movementId);

                if (stockMovement == null)
                {
                    return NotFound(new { message = $"Stock movement with ID {movementId} not found." });
                }

                // Check if movement can be deleted
                var daysSinceCreation = (DateTime.UtcNow - stockMovement.MovementDate).TotalDays;
                if (daysSinceCreation > 30)
                {
                    return Conflict(new { message = "Cannot delete stock movements older than 30 days for audit purposes." });
                }

                // Reverse inventory quantity based on movement type
                var inventoryItem = stockMovement.InventoryItem;
                if (inventoryItem != null)
                {
                    if (stockMovement.MovementType == "IN")
                    {
                        // For IN movements: subtract from inventory
                        if (inventoryItem.Quantity < stockMovement.Quantity)
                        {
                            return Conflict(new
                            {
                                message = $"Cannot delete IN movement. Current inventory quantity ({inventoryItem.Quantity}) is less than movement quantity ({stockMovement.Quantity}).",
                                currentQuantity = inventoryItem.Quantity,
                                movementQuantity = stockMovement.Quantity
                            });
                        }
                        inventoryItem.Quantity -= stockMovement.Quantity;
                    }
                    else if (stockMovement.MovementType == "OUT")
                    {
                        // For OUT movements: add back to inventory
                        inventoryItem.Quantity += stockMovement.Quantity;
                    }

                    inventoryItem.LastUpdated = DateTime.UtcNow;
                }

                // Delete the movement
                _context.StockMovements.Remove(stockMovement);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Deleted {stockMovement.MovementType} stock movement ID: {movementId} for item: {stockMovement.ItemName}");

                return Ok(new
                {
                    message = $"{stockMovement.MovementType} stock movement for '{stockMovement.ItemName}' has been deleted and inventory adjusted.",
                    movementId = movementId,
                    movementType = stockMovement.MovementType,
                    itemId = stockMovement.ItemId,
                    itemName = stockMovement.ItemName,
                    quantityAdjusted = stockMovement.MovementType == "IN" ? -stockMovement.Quantity : stockMovement.Quantity,
                    valueRemoved = stockMovement.TotalValue,
                    deletedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting stock movement with ID {movementId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the stock movement." });
            }
        }

        #endregion

        #region OUT Movement Operations

        /// <summary>
        /// Get all OUT stock movements with optional filtering
        /// </summary>
        /// <param name="itemId">Filter by inventory item ID</param>
        /// <param name="itemName">Filter by item name</param>
        /// <param name="batchNumber">Filter by batch number</param>
        /// <param name="startDate">Filter by start date (inclusive)</param>
        /// <param name="endDate">Filter by end date (inclusive)</param>
        /// <param name="search">Search by reference or notes</param>
        /// <param name="page">Page number (default: 1)</param>
        /// <param name="pageSize">Items per page (default: 20)</param>
        /// <returns>List of OUT stock movements</returns>
        [HttpGet("out")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<StockMovementDto>>> GetOutStockMovements(
     [FromQuery] int? itemId = null,
     [FromQuery] string? itemName = null,
     [FromQuery] string? batchNumber = null,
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

                if (startDate.HasValue && endDate.HasValue && startDate > endDate)
                {
                    return BadRequest("Start date cannot be after end date.");
                }

                var query = _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .Include(sm => sm.PerformedBy)
                    .Where(sm => sm.MovementType == "OUT")
                    .AsQueryable();

                // Apply filters
                if (itemId.HasValue)
                {
                    query = query.Where(sm => sm.ItemId == itemId.Value);
                }

                if (!string.IsNullOrEmpty(itemName))
                {
                    query = query.Where(sm => sm.ItemName.ToLower().Contains(itemName.ToLower()));
                }

                if (!string.IsNullOrEmpty(batchNumber))
                {
                    query = query.Where(sm => sm.BatchNumber.ToLower().Contains(batchNumber.ToLower()));
                }

                if (startDate.HasValue)
                {
                    query = query.Where(sm => sm.MovementDate >= startDate.Value.Date);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(sm => sm.MovementDate <= endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    query = query.Where(sm =>
                        sm.Reference != null && sm.Reference.ToLower().Contains(search) ||
                        sm.Notes != null && sm.Notes.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Apply pagination
                var movements = await query
                    .OrderByDescending(sm => sm.MovementDate)
                    .ThenBy(sm => sm.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(sm => new StockMovementDto
                    {
                        MovementId = sm.MovementId,
                        ItemId = sm.ItemId,
                        ItemName = sm.ItemName,
                        BatchNumber = sm.BatchNumber,
                        Barcode = sm.Barcode,
                        MovementType = sm.MovementType,
                        Quantity = sm.Quantity,
                        UnitOfMeasure = sm.UnitOfMeasure,
                        MovementDate = sm.MovementDate,
                        Reference = sm.Reference,
                        Notes = sm.Notes,
                        //PerformedByUser = sm.PerformedBy != null ? sm.PerformedBy.Username : "Unknown",
                        UnitPriceAtMovement = sm.UnitPriceAtMovement,
                        //TotalValue = sm.TotalValue
                    })
                    .ToListAsync();

                // Calculate summary statistics
                var summary = await query
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        TotalMovements = g.Count(),
                        TotalQuantity = g.Sum(sm => sm.Quantity),
                        TotalValue = g.Sum(sm => sm.TotalValue),
                        AverageQuantity = g.Average(sm => (decimal)sm.Quantity),
                        AverageValue = g.Average(sm => sm.TotalValue)
                    })
                    .FirstOrDefaultAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(new
                {
                    StockMovements = movements,
                    Summary = summary ?? new
                    {
                        TotalMovements = 0,
                        TotalQuantity = 0,
                        TotalValue = 0m,
                        AverageQuantity = 0m,
                        AverageValue = 0m
                    },
                    MovementType = "OUT",
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving OUT stock movements");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving OUT stock movements." });
            }
        }
        /// <summary>
        /// Get a specific OUT stock movement by ID
        /// </summary>
        /// <param name="movementId">Stock movement ID</param>
        /// <returns>OUT stock movement details</returns>
        [HttpGet("out/{movementId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<StockMovementDto>> GetOutStockMovement(int movementId)
        {
            try
            {
                var movement = await _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .Include(sm => sm.PerformedBy)
                    .Where(sm => sm.MovementId == movementId && sm.MovementType == "OUT")
                    .Select(sm => new StockMovementDto
                    {
                        MovementId = sm.MovementId,
                        ItemId = sm.ItemId,
                        ItemName = sm.ItemName,
                        BatchNumber = sm.BatchNumber,
                        Barcode = sm.Barcode,
                        MovementType = sm.MovementType,
                        Quantity = sm.Quantity,
                        UnitOfMeasure = sm.UnitOfMeasure,
                        MovementDate = sm.MovementDate,
                        Reference = sm.Reference,
                        Notes = sm.Notes,
                        //PerformedByUser = sm.PerformedBy != null ? sm.PerformedBy.Username : "Unknown",
                        UnitPriceAtMovement = sm.UnitPriceAtMovement,
                        //TotalValue = sm.TotalValue,
                        //ItemDetails = new
                        //{
                        //    sm.InventoryItem.Category,
                        //    sm.InventoryItem.Description,
                        //    sm.InventoryItem.Supplier,
                        //    sm.InventoryItem.Location,
                        //    sm.InventoryItem.ExpiryDate,
                        //    sm.InventoryItem.UnitPrice,
                        //    CurrentQuantity = sm.InventoryItem.Quantity
                        //}
                    })
                    .FirstOrDefaultAsync();

                if (movement == null)
                {
                    return NotFound(new { message = $"OUT stock movement with ID {movementId} not found." });
                }

                return Ok(movement);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving OUT stock movement with ID {movementId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the OUT stock movement." });
            }
        }

        /// <summary>
        /// Create a new OUT stock movement (sale, waste, etc.)
        /// </summary>
        /// <param name="itemId">Inventory item ID</param>
        /// <param name="movementDto">Stock movement data</param>
        /// <returns>Created stock movement</returns>
        [HttpPost("{itemId}/stock-movement/out")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<StockMovementDto>> CreateOutStockMovement(int itemId, [FromBody] CreateStockMovementDto movementDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Validate movement data
                if (movementDto.Quantity <= 0)
                {
                    return BadRequest(new { message = "Quantity must be greater than 0." });
                }

                if (movementDto.UnitPriceAtMovement <= 0)
                {
                    return BadRequest(new { message = "Unit price must be greater than 0." });
                }

                // Find inventory item
                var inventoryItem = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == itemId && i.IsActive);

                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {itemId} not found or not active." });
                }

                // Validate sufficient quantity
                if (inventoryItem.Quantity < movementDto.Quantity)
                {
                    return BadRequest(new
                    {
                        message = $"Insufficient stock. Available: {inventoryItem.Quantity}, Requested: {movementDto.Quantity}",
                        availableQuantity = inventoryItem.Quantity
                    });
                }

                // Calculate total value
                var totalValue = movementDto.Quantity * movementDto.UnitPriceAtMovement;

                // Create stock movement
                var stockMovement = new StockMovement
                {
                    ItemId = itemId,
                    ItemName = inventoryItem.ItemName,
                    BatchNumber = inventoryItem.BatchNumber,
                    Barcode = inventoryItem.Barcode,
                    MovementType = "OUT",
                    Quantity = movementDto.Quantity,
                    UnitOfMeasure = movementDto.UnitOfMeasure ?? inventoryItem.UnitOfMeasure,
                    MovementDate = movementDto.MovementDate ?? DateTime.UtcNow,
                    Reference = movementDto.Reference,
                    Notes = movementDto.Notes,
                    PerformedByUserId = GetCurrentUserId(),
                    UnitPriceAtMovement = movementDto.UnitPriceAtMovement,
                    TotalValue = totalValue
                };

                // Update inventory quantity
                var oldQuantity = inventoryItem.Quantity;
                inventoryItem.Quantity -= movementDto.Quantity;
                inventoryItem.LastUpdated = DateTime.UtcNow;

                // Check if there are any active expiry alerts for this item
                var activeAlerts = await _context.ExpiryAlerts
                    .Where(e => e.ItemId == itemId && !e.IsResolved)
                    .ToListAsync();

                // If the item quantity is now zero, mark expiry alerts as resolved
                if (inventoryItem.Quantity == 0 && activeAlerts.Any())
                {
                    foreach (var alert in activeAlerts)
                    {
                        alert.IsResolved = true;
                        alert.ResolutionDate = DateTime.UtcNow;
                        alert.ResolvedByUserId = GetCurrentUserId();
                        alert.ResolutionNotes = $"Item depleted due to OUT stock movement";
                    }
                }

                // Add to context
                _context.StockMovements.Add(stockMovement);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Created OUT stock movement for item: {inventoryItem.ItemName} (ID: {itemId}, Quantity: {movementDto.Quantity})");

                // Return created movement
                var createdDto = new StockMovementDto
                {
                    MovementId = stockMovement.MovementId,
                    ItemId = stockMovement.ItemId,
                    ItemName = stockMovement.ItemName,
                    BatchNumber = stockMovement.BatchNumber,
                    Barcode = stockMovement.Barcode,
                    MovementType = stockMovement.MovementType,
                    Quantity = stockMovement.Quantity,
                    UnitOfMeasure = stockMovement.UnitOfMeasure,
                    //MovementDate = stockMovement.MovementDate,
                    Reference = stockMovement.Reference,
                    Notes = stockMovement.Notes,
                    //PerformedByUser = User.Identity?.Name ?? "System",
                    UnitPriceAtMovement = stockMovement.UnitPriceAtMovement,
                    //TotalValue = stockMovement.TotalValue
                };

                return CreatedAtAction(nameof(GetOutStockMovement), new { movementId = stockMovement.MovementId }, new
                {
                    message = $"OUT stock movement created successfully for '{inventoryItem.ItemName}'.",
                    stockMovement = createdDto,
                    inventoryUpdate = new
                    {
                        itemId = inventoryItem.ItemId,
                        itemName = inventoryItem.ItemName,
                        previousQuantity = oldQuantity,
                        newQuantity = inventoryItem.Quantity,
                        quantityRemoved = movementDto.Quantity,
                        reductionPercentage = Math.Round((movementDto.Quantity / (decimal)oldQuantity) * 100, 2)
                    },
                    alerts = new
                    {
                        activeAlertsResolved = activeAlerts.Count,
                        hasActiveAlerts = activeAlerts.Any()
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error creating OUT stock movement for item ID {itemId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while creating the OUT stock movement." });
            }
        }

        /// <summary>
        /// Update an existing OUT stock movement
        /// </summary>
        /// <param name="movementId">Stock movement ID</param>
        /// <param name="movementDto">Updated stock movement data</param>
        /// <returns>Updated stock movement</returns>
        [HttpPut("out/{movementId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<StockMovementDto>> UpdateOutStockMovement(int movementId, [FromBody] UpdateStockMovementDto movementDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Find existing movement
                var stockMovement = await _context.StockMovements
                    .Include(sm => sm.InventoryItem)
                    .FirstOrDefaultAsync(sm => sm.MovementId == movementId && sm.MovementType == "OUT");

                if (stockMovement == null)
                {
                    return NotFound(new { message = $"OUT stock movement with ID {movementId} not found." });
                }

                // Check if movement can be updated (not too old)
                var daysSinceCreation = (DateTime.UtcNow - stockMovement.MovementDate).TotalDays;
                if (daysSinceCreation > 7) // Prevent updating movements older than 7 days
                {
                    return Conflict(new { message = "Cannot update stock movements older than 7 days." });
                }

                // Calculate quantity difference
                var quantityDifference = movementDto.Quantity - stockMovement.Quantity;
                var totalValueDifference = 0m;

                // Get inventory item
                var inventoryItem = stockMovement.InventoryItem;
                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Associated inventory item not found." });
                }

                if (quantityDifference != 0)
                {
                    // Validate inventory quantity for positive adjustment (reducing OUT quantity)
                    if (quantityDifference > 0) // Increasing OUT quantity
                    {
                        if (inventoryItem.Quantity < quantityDifference)
                        {
                            return BadRequest(new
                            {
                                message = $"Cannot increase OUT quantity by {quantityDifference}. Available: {inventoryItem.Quantity}",
                                availableQuantity = inventoryItem.Quantity
                            });
                        }
                        inventoryItem.Quantity -= quantityDifference;
                    }
                    else // Decreasing OUT quantity (quantityDifference is negative)
                    {
                        inventoryItem.Quantity += Math.Abs(quantityDifference);
                    }

                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    // Calculate value difference
                    totalValueDifference = stockMovement.UnitPriceAtMovement * Math.Abs(quantityDifference);
                    stockMovement.TotalValue = movementDto.Quantity * stockMovement.UnitPriceAtMovement;
                }

                // Update movement properties
                stockMovement.Quantity = movementDto.Quantity;
                stockMovement.UnitOfMeasure = movementDto.UnitOfMeasure ?? stockMovement.UnitOfMeasure;
                stockMovement.MovementDate = movementDto.MovementDate ?? stockMovement.MovementDate;
                stockMovement.Reference = movementDto.Reference;
                stockMovement.Notes = movementDto.Notes;

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Updated OUT stock movement ID: {movementId}");

                var updatedDto = new StockMovementDto
                {
                    MovementId = stockMovement.MovementId,
                    ItemId = stockMovement.ItemId,
                    ItemName = stockMovement.ItemName,
                    BatchNumber = stockMovement.BatchNumber,
                    Barcode = stockMovement.Barcode,
                    MovementType = stockMovement.MovementType,
                    Quantity = stockMovement.Quantity,
                    UnitOfMeasure = stockMovement.UnitOfMeasure,
                   // MovementDate = stockMovement.MovementDate,
                    Reference = stockMovement.Reference,
                    Notes = stockMovement.Notes,
                    //PerformedByUser = User.Identity?.Name ?? "System",
                    UnitPriceAtMovement = stockMovement.UnitPriceAtMovement,
                    //TotalValue = stockMovement.TotalValue
                };

                return Ok(new
                {
                    message = $"OUT stock movement updated successfully.",
                    stockMovement = updatedDto,
                    adjustments = quantityDifference != 0 ? new
                    {
                        quantityDifference,
                        valueDifference = totalValueDifference,
                        newInventoryQuantity = inventoryItem.Quantity
                    } : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating OUT stock movement with ID {movementId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while updating the OUT stock movement." });
            }
        }

        /// <summary>
        /// Delete an OUT stock movement
        /// </summary>
        /// <param name="movementId">Stock movement ID</param>
        /// <returns>Result of deletion</returns>


        #endregion

        #region DTOs

        /// <summary>
        /// DTO for creating stock movements
        /// </summary>
        public class CreateStockMovementDto
        {
            [Required]
            [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
            public int Quantity { get; set; }

            [Required]
            [Range(0.01, double.MaxValue, ErrorMessage = "Unit price must be greater than 0")]
            public decimal UnitPriceAtMovement { get; set; }

            [MaxLength(100)]
            public string? Reference { get; set; } // PO Number, Sale ID, etc.

            [MaxLength(500)]
            public string? Notes { get; set; }

            public string? UnitOfMeasure { get; set; }

            public DateTime? MovementDate { get; set; } = DateTime.UtcNow;

            public bool UpdateItemPrice { get; set; } = false;


            // ✅ ADDED: Item details for verification
            [Required]
            [MaxLength(200)]
            public string ItemName { get; set; }

            [Required]
            [MaxLength(100)]
            public string BatchNumber { get; set; }

            [Required]
            [MaxLength(100)]
            public string Barcode { get; set; }

        }

        /// <summary>
        /// DTO for updating stock movements
        /// </summary>
        public class UpdateStockMovementDto
        {
            [Required]
            [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
            public int Quantity { get; set; }

            [MaxLength(100)]
            public string? Reference { get; set; }

            [MaxLength(500)]
            public string? Notes { get; set; }

            public string? UnitOfMeasure { get; set; }

            public DateTime? MovementDate { get; set; }


            // ✅ ADDED: Item details for verification
            [Required]
            [MaxLength(200)]
            public string ItemName { get; set; }

            [Required]
            [MaxLength(100)]
            public string BatchNumber { get; set; }

            [Required]
            [MaxLength(100)]
            public string Barcode { get; set; }


        }

        #endregion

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




        public record SummaryDto(
    int TotalMovements,
    int TotalQuantity,
    decimal TotalValue,
    double AverageQuantity,
    decimal AverageValue
);






    }

}