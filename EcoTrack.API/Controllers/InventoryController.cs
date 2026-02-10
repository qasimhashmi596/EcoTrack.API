using CsvHelper;
using CsvHelper.Configuration;
using CsvHelper.Configuration.Attributes;
using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;


namespace EcoTrack.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class InventoryController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<InventoryController> _logger;

        public InventoryController(AppDbContext context, ILogger<InventoryController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Get all inventory items with optional filtering
        /// </summary>
        /// <param name="category">Filter by category</param>
        /// <param name="search">Search by item name or description</param>
        /// <param name="page">Page number (default: 1)</param>
        /// <param name="pageSize">Items per page (default: 20)</param>
        /// <returns>List of inventory items</returns>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<InventoryDto>>> GetInventory(
            [FromQuery] string? category = null,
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

                var query = _context.InventoryItems
                    .Where(i => i.IsActive)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(category))
                {
                    query = query.Where(i => i.Category == category);
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    query = query.Where(i =>
                        i.ItemName.ToLower().Contains(search) ||
                        (i.Description != null && i.Description.ToLower().Contains(search)) ||
                        i.BatchNumber.ToLower().Contains(search) ||
                        i.Barcode.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Apply pagination
                var items = await query
                    .OrderBy(i => i.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(i => new InventoryDto
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        Description = i.Description,
                        Category = i.Category,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        UnitOfMeasure = i.UnitOfMeasure,
                        //ReorderLevel = i.ReorderLevel,
                        ExpiryDate = i.ExpiryDate,
                        ManufactureDate = i.ManufactureDate,
                        Supplier = i.Supplier,
                        Location = i.Location,
                        BatchNumber = i.BatchNumber,
                        Barcode = i.Barcode
                    })
                    .ToListAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(items);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving inventory items");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving inventory items." });
            }
        }

        /// <summary>
        /// Get a specific inventory item by ID
        /// </summary>
        /// <param name="id">Inventory item ID</param>
        /// <returns>Inventory item details</returns>
        [HttpGet("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<InventoryDto>> GetInventoryItem(int id)
        {
            try
            {
                var item = await _context.InventoryItems
                    .Where(i => i.ItemId == id && i.IsActive)
                    .Select(i => new InventoryDto
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        Description = i.Description,
                        Category = i.Category,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        UnitOfMeasure = i.UnitOfMeasure,
                        //ReorderLevel = i.ReorderLevel,
                        ExpiryDate = i.ExpiryDate,
                        ManufactureDate = i.ManufactureDate,
                        Supplier = i.Supplier,
                        Location = i.Location,
                        BatchNumber = i.BatchNumber,
                        Barcode = i.Barcode
                    })
                    .FirstOrDefaultAsync();

                if (item == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {id} not found." });
                }

                return Ok(item);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving inventory item with ID {id}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the inventory item." });
            }
        }

        /// <summary>
        /// Create a new inventory item
        /// </summary>
        /// <param name="inventoryDto">Inventory item data</param>
        /// <returns>Created inventory item</returns>
        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<InventoryDto>> CreateInventoryItem([FromBody] InventoryDto inventoryDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Check for duplicate barcode
                var existingBarcode = await _context.InventoryItems
                    .AnyAsync(i => i.Barcode == inventoryDto.Barcode && i.IsActive);

                if (existingBarcode)
                {
                    return BadRequest(new { message = "Barcode already exists in the system." });
                }

                // Check for duplicate batch number for same item
                if (!string.IsNullOrEmpty(inventoryDto.BatchNumber))
                {
                    var existingBatch = await _context.InventoryItems
                        .AnyAsync(i => i.ItemName == inventoryDto.ItemName &&
                                      i.BatchNumber == inventoryDto.BatchNumber &&
                                      i.IsActive);

                    if (existingBatch)
                    {
                        return BadRequest(new { message = "Batch number already exists for this item." });
                    }
                }

                var item = new InventoryItem
                {
                    ItemName = inventoryDto.ItemName,
                    Description = inventoryDto.Description,
                    Category = inventoryDto.Category,
                    UnitPrice = inventoryDto.UnitPrice,
                    Quantity = inventoryDto.Quantity,
                    UnitOfMeasure = inventoryDto.UnitOfMeasure ?? "Unit",
                    //ReorderLevel = inventoryDto.ReorderLevel,
                    ExpiryDate = inventoryDto.ExpiryDate,
                    ManufactureDate = inventoryDto.ManufactureDate,
                    Supplier = inventoryDto.Supplier,
                    Location = inventoryDto.Location,
                    BatchNumber = inventoryDto.BatchNumber,
                    Barcode = inventoryDto.Barcode,
                    AddedDate = DateTime.UtcNow,
                    IsActive = true
                };

                _context.InventoryItems.Add(item);
                await _context.SaveChangesAsync();

                // Create initial stock movement record
                var movement = new StockMovement
                {
                    ItemId = item.ItemId,
                    ItemName = item.ItemName,
                    BatchNumber = item.BatchNumber,
                    Barcode = item.Barcode,
                    MovementType = "IN",
                    Quantity = item.Quantity,
                    UnitOfMeasure = item.UnitOfMeasure,
                    MovementDate = DateTime.UtcNow,
                    Reference = "INITIAL_STOCK",
                    Notes = "Initial stock addition",
                    PerformedByUserId = GetCurrentUserId(),
                    UnitPriceAtMovement = item.UnitPrice,
                    TotalValue = item.UnitPrice * item.Quantity
                };

                _context.StockMovements.Add(movement);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Created new inventory item: {item.ItemName} (ID: {item.ItemId})");

                var createdDto = new InventoryDto
                {
                    ItemId = item.ItemId,
                    ItemName = item.ItemName,
                    Description = item.Description,
                    Category = item.Category,
                    UnitPrice = item.UnitPrice,
                    Quantity = item.Quantity,
                    UnitOfMeasure = item.UnitOfMeasure,
                    //ReorderLevel = item.ReorderLevel,
                    ExpiryDate = item.ExpiryDate,
                    ManufactureDate = item.ManufactureDate,
                    Supplier = item.Supplier,
                    Location = item.Location,
                    BatchNumber = item.BatchNumber,
                    Barcode = item.Barcode
                };

                return CreatedAtAction(nameof(GetInventoryItem), new { id = item.ItemId }, createdDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating inventory item");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while creating the inventory item." });
            }
        }

        /// <summary>
        /// Update an existing inventory item
        /// </summary>
        /// <param name="id">Inventory item ID</param>
        /// <param name="inventoryDto">Updated inventory item data</param>
        /// <returns>Updated inventory item</returns>
        /// 

        //[HttpPut("{id}")]
        //[ProducesResponseType(StatusCodes.Status200OK)]
        //[ProducesResponseType(StatusCodes.Status400BadRequest)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //public async Task<ActionResult<InventoryDto>> UpdateInventoryItem(int id, [FromBody] InventoryDto inventoryDto)
        //{
        //    try
        //    {
        //        if (!ModelState.IsValid)
        //        {
        //            return BadRequest(ModelState);
        //        }

        //        var item = await _context.InventoryItems
        //            .FirstOrDefaultAsync(i => i.ItemId == id && i.IsActive);

        //        if (item == null)
        //        {
        //            return NotFound(new { message = $"Inventory item with ID {id} not found." });
        //        }

        //        // Check for duplicate barcode (if changed)
        //        if (item.Barcode != inventoryDto.Barcode)
        //        {
        //            var existingBarcode = await _context.InventoryItems
        //                .AnyAsync(i => i.Barcode == inventoryDto.Barcode && i.ItemId != id && i.IsActive);

        //            if (existingBarcode)
        //            {
        //                return BadRequest(new { message = "Barcode already exists in the system." });
        //            }
        //        }

        //        // Record the old quantity for stock movement if quantity changed
        //        var oldQuantity = item.Quantity;
        //        var quantityDifference = inventoryDto.Quantity - oldQuantity;

        //        // Update item properties
        //        item.ItemName = inventoryDto.ItemName;
        //        item.Description = inventoryDto.Description;
        //        item.Category = inventoryDto.Category;
        //        item.UnitPrice = inventoryDto.UnitPrice;
        //        item.Quantity = inventoryDto.Quantity;
        //        item.UnitOfMeasure = inventoryDto.UnitOfMeasure ?? "Unit";
        //        // item.ReorderLevel = inventoryDto.ReorderLevel;
        //        item.ExpiryDate = inventoryDto.ExpiryDate;
        //        item.ManufactureDate = inventoryDto.ManufactureDate;
        //        item.Supplier = inventoryDto.Supplier;
        //        item.Location = inventoryDto.Location;
        //        item.BatchNumber = inventoryDto.BatchNumber;
        //        item.Barcode = inventoryDto.Barcode;
        //        item.LastUpdated = DateTime.UtcNow;

        //        // If quantity changed, create stock movement record
        //        if (quantityDifference != 0)
        //        {
        //            var movementType = quantityDifference > 0 ? "IN" : "OUT";
        //            var movement = new StockMovement
        //            {
        //                ItemId = item.ItemId,
        //                ItemName = item.ItemName,
        //                BatchNumber = item.BatchNumber,
        //                Barcode = item.Barcode,
        //                MovementType = movementType,
        //                Quantity = Math.Abs(quantityDifference),
        //                UnitOfMeasure = item.UnitOfMeasure,
        //                MovementDate = DateTime.UtcNow,
        //                Reference = "QUANTITY_ADJUSTMENT",
        //                Notes = $"Quantity updated from {oldQuantity} to {inventoryDto.Quantity}",
        //                PerformedByUserId = GetCurrentUserId(),
        //                UnitPriceAtMovement = item.UnitPrice,
        //                TotalValue = item.UnitPrice * Math.Abs(quantityDifference)
        //            };

        //            _context.StockMovements.Add(movement);
        //        }

        //        await _context.SaveChangesAsync();

        //        _logger.LogInformation($"Updated inventory item: {item.ItemName} (ID: {item.ItemId})");

        //        var updatedDto = new InventoryDto
        //        {
        //            ItemId = item.ItemId,
        //            ItemName = item.ItemName,
        //            Description = item.Description,
        //            Category = item.Category,
        //            UnitPrice = item.UnitPrice,
        //            Quantity = item.Quantity,
        //            UnitOfMeasure = item.UnitOfMeasure,
        //            //ReorderLevel = item.ReorderLevel,
        //            ExpiryDate = item.ExpiryDate,
        //            ManufactureDate = item.ManufactureDate,
        //            Supplier = item.Supplier,
        //            Location = item.Location,
        //            BatchNumber = item.BatchNumber,
        //            Barcode = item.Barcode
        //        };

        //        return Ok(updatedDto);
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Error updating inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new { message = "An error occurred while updating the inventory item." });
        //    }
        //}





        [HttpPut("{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<InventoryDto>> UpdateInventoryItem(int id, [FromBody] InventoryDto inventoryDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                var item = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == id && i.IsActive);

                if (item == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {id} not found." });
                }

                // Check for duplicate barcode (if changed)
                if (!string.Equals(item.Barcode, inventoryDto.Barcode, StringComparison.OrdinalIgnoreCase))
                {
                    var existingBarcode = await _context.InventoryItems
                        .AnyAsync(i => i.Barcode == inventoryDto.Barcode && i.ItemId != id && i.IsActive);

                    if (existingBarcode)
                    {
                        return BadRequest(new { message = "Barcode already exists in the system." });
                    }
                }

                // Record the old quantity for stock movement if quantity changed
                var oldQuantity = item.Quantity;
                var quantityDifference = inventoryDto.Quantity - oldQuantity;

                // ✅ Update item properties explicitly
                item.ItemName = inventoryDto.ItemName;
                item.Description = inventoryDto.Description;
                item.Category = inventoryDto.Category;
                item.UnitPrice = inventoryDto.UnitPrice;
                item.Quantity = inventoryDto.Quantity;
                item.UnitOfMeasure = inventoryDto.UnitOfMeasure ?? "Unit";
                item.ExpiryDate = inventoryDto.ExpiryDate;
                item.ManufactureDate = inventoryDto.ManufactureDate;
                item.Supplier = inventoryDto.Supplier;
                item.Location = inventoryDto.Location;
                item.BatchNumber = inventoryDto.BatchNumber;
                item.Barcode = inventoryDto.Barcode;
                item.LastUpdated = DateTime.UtcNow;

                // ✅ Explicitly mark entity as modified
                _context.Entry(item).State = EntityState.Modified;

                // If quantity changed, create stock movement record
                if (quantityDifference != 0)
                {
                    var movementType = quantityDifference > 0 ? "IN" : "OUT";
                    var movement = new StockMovement
                    {
                        ItemId = item.ItemId,
                        ItemName = item.ItemName,
                        BatchNumber = item.BatchNumber,
                        Barcode = item.Barcode,
                        MovementType = movementType,
                        Quantity = Math.Abs(quantityDifference),
                        UnitOfMeasure = item.UnitOfMeasure,
                        MovementDate = DateTime.UtcNow,
                        Reference = "QUANTITY_ADJUSTMENT",
                        Notes = $"Quantity updated from {oldQuantity} to {inventoryDto.Quantity}",
                        PerformedByUserId = GetCurrentUserId(),
                        UnitPriceAtMovement = item.UnitPrice,
                        TotalValue = item.UnitPrice * Math.Abs(quantityDifference)
                    };

                    _context.StockMovements.Add(movement);
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Updated inventory item: {item.ItemName} (ID: {item.ItemId})");

                // Return updated DTO
                var updatedDto = new InventoryDto
                {
                    ItemId = item.ItemId,
                    ItemName = item.ItemName,
                    Description = item.Description,
                    Category = item.Category,
                    UnitPrice = item.UnitPrice,
                    Quantity = item.Quantity,
                    UnitOfMeasure = item.UnitOfMeasure,
                    ExpiryDate = item.ExpiryDate,
                    ManufactureDate = item.ManufactureDate,
                    Supplier = item.Supplier,
                    Location = item.Location,
                    BatchNumber = item.BatchNumber,
                    Barcode = item.Barcode
                };

                return Ok(updatedDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating inventory item with ID {id}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while updating the inventory item." });
            }
        }





        /// <summary>
        /// Soft delete an inventory item
        /// </summary>
        /// <param name="id">Inventory item ID</param>
        /// <returns>No content</returns>
        //[HttpDelete("{id}")]
        //[ProducesResponseType(StatusCodes.Status204NoContent)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //public async Task<IActionResult> DeleteInventoryItem(int id)
        //{
        //    try
        //    {
        //        var item = await _context.InventoryItems
        //            .FirstOrDefaultAsync(i => i.ItemId == id && i.IsActive);

        //        if (item == null)
        //        {
        //            return NotFound(new { message = $"Inventory item with ID {id} not found." });
        //        }

        //        // Check if item has any active stock movements or dependencies
        //        var hasStockMovements = await _context.StockMovements
        //            .AnyAsync(sm => sm.ItemId == id);

        //        var hasActiveAlerts = await _context.ExpiryAlerts
        //            .AnyAsync(ea => ea.ItemId == id && !ea.IsResolved);

        //        if (hasStockMovements || hasActiveAlerts)
        //        {
        //            // Soft delete - mark as inactive
        //            item.IsActive = false;
        //            item.LastUpdated = DateTime.UtcNow;

        //            // Create a stock movement for the removal
        //            var movement = new StockMovement
        //            {
        //                ItemId = item.ItemId,
        //                ItemName = item.ItemName,
        //                BatchNumber = item.BatchNumber,
        //                Barcode = item.Barcode,
        //                MovementType = "OUT",
        //                Quantity = item.Quantity,
        //                UnitOfMeasure = item.UnitOfMeasure,
        //                MovementDate = DateTime.UtcNow,
        //                Reference = "ITEM_REMOVAL",
        //                Notes = "Item deactivated/removed from inventory",
        //                PerformedByUserId = GetCurrentUserId(),
        //                UnitPriceAtMovement = item.UnitPrice,
        //                TotalValue = item.UnitPrice * item.Quantity
        //            };

        //            _context.StockMovements.Add(movement);
        //        }
        //        else
        //        {
        //            // Hard delete if no dependencies
        //            _context.InventoryItems.Remove(item);
        //        }

        //        await _context.SaveChangesAsync();

        //        _logger.LogInformation($"Deleted inventory item: {item.ItemName} (ID: {item.ItemId})");

        //        return NoContent();
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Error deleting inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new { message = "An error occurred while deleting the inventory item." });
        //    }
        //}







        //[HttpDelete("{id}")]
        //[ProducesResponseType(StatusCodes.Status200OK)]
        //[ProducesResponseType(StatusCodes.Status204NoContent)]
        //[ProducesResponseType(StatusCodes.Status400BadRequest)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //[ProducesResponseType(StatusCodes.Status409Conflict)]
        //[ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //public async Task<IActionResult> DeleteInventoryItem(int id)
        //{
        //    try
        //    {
        //        // Validate input
        //        if (id <= 0)
        //        {
        //            return BadRequest(new { message = "Invalid inventory item ID." });
        //        }

        //        // Find item regardless of active status
        //        var item = await _context.InventoryItems
        //            .FirstOrDefaultAsync(i => i.ItemId == id);

        //        if (item == null)
        //        {
        //            _logger.LogWarning($"Attempted to delete non-existent inventory item ID: {id}");
        //            return NotFound(new { message = $"Inventory item with ID {id} not found." });
        //        }

        //        // Check if item has any dependencies
        //        var hasStockMovements = await _context.StockMovements
        //            .AnyAsync(sm => sm.ItemId == id);

        //        var hasActiveAlerts = await _context.ExpiryAlerts
        //            .AnyAsync(ea => ea.ItemId == id && !ea.IsResolved);

        //        bool hasDependencies = hasStockMovements || hasActiveAlerts;
        //        bool isActive = item.IsActive;

        //        _logger.LogInformation($"Delete requested for item ID: {id}, Active: {isActive}, HasDependencies: {hasDependencies}");

        //        // Decision logic based on what you want:
        //        if (isActive && hasDependencies)
        //        {
        //            // ACTIVE item WITH dependencies -> Soft delete
        //            _logger.LogInformation($"Soft deleting ACTIVE inventory item ID: {id} (has dependencies)");

        //            item.IsActive = false;
        //            item.LastUpdated = DateTime.UtcNow;

        //            // Create stock movement for removal
        //            var movement = new StockMovement
        //            {
        //                ItemId = item.ItemId,
        //                ItemName = item.ItemName,
        //                BatchNumber = item.BatchNumber,
        //                Barcode = item.Barcode,
        //                MovementType = "OUT",
        //                Quantity = item.Quantity,
        //                UnitOfMeasure = item.UnitOfMeasure,
        //                MovementDate = DateTime.UtcNow,
        //                Reference = "ITEM_REMOVAL",
        //                Notes = "Item deactivated/removed from inventory",
        //                PerformedByUserId = GetCurrentUserId(),
        //                UnitPriceAtMovement = item.UnitPrice,
        //                TotalValue = item.UnitPrice * item.Quantity
        //            };

        //            _context.StockMovements.Add(movement);
        //            await _context.SaveChangesAsync();

        //            return Ok(new
        //            {
        //                message = $"Inventory item '{item.ItemName}' has been deactivated.",
        //                itemId = item.ItemId,
        //                operation = "deactivated",
        //                status = "inactive",
        //                timestamp = DateTime.UtcNow
        //            });
        //        }
        //        else if (!isActive && hasDependencies)
        //        {
        //            // INACTIVE item WITH dependencies -> What to do?

        //            // OPTION 1: Allow hard delete anyway (remove the item completely)
        //            _logger.LogInformation($"Hard deleting INACTIVE inventory item ID: {id} with dependencies");

        //            // First, you might want to handle dependencies:
        //            // Option A: Cascade delete (if configured in DB)
        //            // Option B: Set foreign keys to null (if nullable)
        //            // Option C: Archive dependencies first

        //            _context.InventoryItems.Remove(item);
        //            await _context.SaveChangesAsync();

        //            return NoContent();

        //            /*
        //            // OPTION 2: Return conflict (as you currently have)
        //            _logger.LogWarning($"Cannot delete inactive item ID: {id} with dependencies");
        //            return Conflict(new
        //            {
        //                message = $"Inventory item with ID {id} is already inactive and has dependencies.",
        //                suggestion = "If you want to permanently delete, please remove dependencies first or use force delete endpoint.",
        //                itemId = item.ItemId,
        //                status = "inactive",
        //                hasDependencies = true
        //            });
        //            */
        //        }
        //        else
        //        {
        //            // Item WITHOUT dependencies (regardless of active status) -> Hard delete
        //            _logger.LogInformation($"Hard deleting inventory item ID: {id} (no dependencies)");

        //            _context.InventoryItems.Remove(item);
        //            await _context.SaveChangesAsync();

        //            return NoContent();
        //        }
        //    }
        //    catch (DbUpdateException dbEx)
        //    {
        //        _logger.LogError(dbEx, $"Database error while deleting inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new
        //            {
        //                message = "A database error occurred while deleting the inventory item.",
        //                error = dbEx.InnerException?.Message
        //            });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Unexpected error deleting inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new
        //            {
        //                message = "An unexpected error occurred while deleting the inventory item.",
        //                error = ex.Message
        //            });
        //    }
        //}

        //[HttpDelete("{id}")]
        //[ProducesResponseType(StatusCodes.Status200OK)]
        //[ProducesResponseType(StatusCodes.Status204NoContent)]
        //[ProducesResponseType(StatusCodes.Status400BadRequest)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //[ProducesResponseType(StatusCodes.Status409Conflict)]
        //[ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //public async Task<IActionResult> DeleteInventoryItem(int id)
        //{
        //    try
        //    {
        //        // Validate input
        //        if (id <= 0)
        //        {
        //            return BadRequest(new { message = "Invalid inventory item ID." });
        //        }

        //        // Find item regardless of active status
        //        var item = await _context.InventoryItems
        //            .FirstOrDefaultAsync(i => i.ItemId == id);

        //        if (item == null)
        //        {
        //            _logger.LogWarning($"Attempted to delete non-existent inventory item ID: {id}");
        //            return NotFound(new { message = $"Inventory item with ID {id} not found." });
        //        }

        //        // Check if item has any dependencies
        //        var hasStockMovements = await _context.StockMovements
        //            .AnyAsync(sm => sm.ItemId == id);

        //        var hasActiveAlerts = await _context.ExpiryAlerts
        //            .AnyAsync(ea => ea.ItemId == id && !ea.IsResolved);

        //        bool hasDependencies = hasStockMovements || hasActiveAlerts;
        //        bool isActive = item.IsActive;

        //        _logger.LogInformation($"Delete requested for item ID: {id}, Active: {isActive}, HasDependencies: {hasDependencies}");

        //        // Decision logic
        //        if (isActive && hasDependencies)
        //        {
        //            // ACTIVE item WITH dependencies -> Soft delete
        //            _logger.LogInformation($"Soft deleting ACTIVE inventory item ID: {id} (has dependencies)");

        //            item.IsActive = false;
        //            item.LastUpdated = DateTime.UtcNow;

        //            // Create stock movement for removal
        //            var movement = new StockMovement
        //            {
        //                ItemId = item.ItemId,
        //                ItemName = item.ItemName,
        //                BatchNumber = item.BatchNumber,
        //                Barcode = item.Barcode,
        //                MovementType = "OUT",
        //                Quantity = item.Quantity,
        //                UnitOfMeasure = item.UnitOfMeasure,
        //                MovementDate = DateTime.UtcNow,
        //                Reference = "ITEM_REMOVAL",
        //                Notes = "Item deactivated/removed from inventory",
        //                PerformedByUserId = GetCurrentUserId(),
        //                UnitPriceAtMovement = item.UnitPrice,
        //                TotalValue = item.UnitPrice * item.Quantity
        //            };

        //            _context.StockMovements.Add(movement);
        //            await _context.SaveChangesAsync();

        //            return Ok(new
        //            {
        //                message = $"Inventory item '{item.ItemName}' has been deactivated.",
        //                itemId = item.ItemId,
        //                operation = "deactivated",
        //                status = "inactive",
        //                timestamp = DateTime.UtcNow
        //            });
        //        }
        //        else if (!isActive && hasDependencies)
        //        {
        //            // INACTIVE item WITH dependencies -> Hard delete with confirmation
        //            _logger.LogInformation($"Hard deleting INACTIVE inventory item ID: {id} with dependencies");

        //            string itemName = item.ItemName;

        //            _context.InventoryItems.Remove(item);
        //            await _context.SaveChangesAsync();

        //            return Ok(new
        //            {
        //                message = $"Inactive inventory item '{itemName}' has been permanently deleted.",
        //                itemId = id,
        //                operation = "permanently_deleted",
        //                status = "deleted",
        //                timestamp = DateTime.UtcNow
        //            });
        //        }
        //        else
        //        {
        //            // Item WITHOUT dependencies (regardless of active status) -> Hard delete
        //            _logger.LogInformation($"Hard deleting inventory item ID: {id} (no dependencies)");

        //            string itemName = item.ItemName;

        //            _context.InventoryItems.Remove(item);
        //            await _context.SaveChangesAsync();

        //            // You have two options here:

        //            // OPTION 1: Return 204 No Content (standard for DELETE)
        //            // return NoContent();

        //            // OPTION 2: Return 200 with confirmation message
        //            return Ok(new
        //            {
        //                message = $"Inventory item '{itemName}' has been permanently deleted.",
        //                itemId = id,
        //                operation = "permanently_deleted",
        //                status = "deleted",
        //                timestamp = DateTime.UtcNow
        //            });
        //        }
        //    }
        //    catch (DbUpdateException dbEx)
        //    {
        //        _logger.LogError(dbEx, $"Database error while deleting inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new
        //            {
        //                message = "A database error occurred while deleting the inventory item.",
        //                error = dbEx.InnerException?.Message
        //            });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Unexpected error deleting inventory item with ID {id}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new
        //            {
        //                message = "An unexpected error occurred while deleting the inventory item.",
        //                error = ex.Message
        //            });
        //    }
        //}


        // Add this endpoint to delete item with cascade
        [HttpDelete("{id}/cascade")]
        public async Task<IActionResult> DeleteInventoryItemCascade(int id)
        {
            try
            {
                var item = await _context.InventoryItems
                    .Include(i => i.StockMovements)
                    .FirstOrDefaultAsync(i => i.ItemId == id);

                if (item == null) return NotFound();

                // Remove stock movements first
                _context.StockMovements.RemoveRange(item.StockMovements);

                // Remove any expiry alerts
                var alerts = await _context.ExpiryAlerts
                    .Where(e => e.ItemId == id)
                    .ToListAsync();
                _context.ExpiryAlerts.RemoveRange(alerts);

                // Now remove the item
                _context.InventoryItems.Remove(item);

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Item '{item.ItemName}' and all dependencies deleted",
                    itemId = id,
                    stockMovementsDeleted = item.StockMovements.Count,
                    alertsDeleted = alerts.Count
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }






        /// <summary>
        /// Get all unique categories from inventory
        /// </summary>
        /// <returns>List of categories</returns>
        [HttpGet("categories")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<string>>> GetCategories()
        {
            try
            {
                var categories = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .Select(i => i.Category)
                    .Distinct()
                    .OrderBy(c => c)
                    .ToListAsync();

                return Ok(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving categories");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving categories." });
            }
        }

        /// <summary>
        /// Get low stock inventory items (quantity less than 500)
        /// </summary>
        /// <param name="threshold">Custom threshold value (default: 500)</param>
        /// <returns>List of low stock items</returns>
        [HttpGet("low-stock")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<object>> GetLowStockInventory(
            [FromQuery] int? threshold = null)
        {
            try
            {
                // Use custom threshold if provided, otherwise use 500 as default
                int lowStockThreshold = threshold ?? 100;

                if (lowStockThreshold < 0)
                {
                    return BadRequest(new { message = "Threshold cannot be negative." });
                }

                // Get all active items with quantity less than threshold
                var lowStockItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < lowStockThreshold)
                    .OrderBy(i => i.Quantity) // Sort by lowest quantity first
                    .ThenBy(i => i.ItemName)
                    .Select(i => new
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        Description = i.Description,
                        Category = i.Category,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        UnitOfMeasure = i.UnitOfMeasure,
                        // ReorderLevel = i.ReorderLevel,
                        ExpiryDate = i.ExpiryDate,
                        ManufactureDate = i.ManufactureDate,
                        Supplier = i.Supplier,
                        Location = i.Location,
                        BatchNumber = i.BatchNumber,
                        Barcode = i.Barcode,
                        // Additional calculated fields
                        //IsBelowReorderLevel = i.Quantity <= i.ReorderLevel,
                        DaysUntilExpiry = (int)Math.Ceiling((i.ExpiryDate - DateTime.UtcNow).TotalDays),
                        StockValue = i.UnitPrice * i.Quantity
                    })
                    .ToListAsync();

                // Calculate statistics
                var totalActiveItems = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .CountAsync();

                var totalQuantity = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < lowStockThreshold)
                    .SumAsync(i => i.Quantity);

                var totalValue = await _context.InventoryItems
                    .Where(i => i.IsActive && i.Quantity < lowStockThreshold)
                    .SumAsync(i => i.UnitPrice * i.Quantity);

                var stats = new
                {
                    Threshold = lowStockThreshold,
                    LowStockItemsCount = lowStockItems.Count,
                    TotalActiveItems = totalActiveItems,
                    PercentageLowStock = totalActiveItems > 0 ?
                        Math.Round((double)lowStockItems.Count / totalActiveItems * 100, 2) : 0,
                    TotalQuantityBelowThreshold = totalQuantity,
                    TotalValueBelowThreshold = totalValue,
                    AverageQuantity = lowStockItems.Count > 0 ?
                        Math.Round(lowStockItems.Average(i => i.Quantity), 2) : 0,
                    CriticalItems = lowStockItems.Count(i => i.Quantity == 0),
                    WarningItems = lowStockItems.Count(i => i.Quantity > 0 && i.Quantity < lowStockThreshold * 0.3),
                    ModerateItems = lowStockItems.Count(i => i.Quantity >= lowStockThreshold * 0.3 && i.Quantity < lowStockThreshold * 0.7),
                    GoodItems = lowStockItems.Count(i => i.Quantity >= lowStockThreshold * 0.7 && i.Quantity < lowStockThreshold)
                };

                // Group by urgency level
                var groupedByUrgency = lowStockItems
                    .GroupBy(i =>
                    {
                        if (i.Quantity == 0) return "Critical (Out of Stock)";
                        if (i.Quantity < lowStockThreshold * 0.3) return "High Urgency (<30% of threshold)";
                        if (i.Quantity < lowStockThreshold * 0.7) return "Medium Urgency (30-70% of threshold)";
                        return "Low Urgency (70-100% of threshold)";
                    })
                    .Select(g => new
                    {
                        UrgencyLevel = g.Key,
                        Count = g.Count(),
                        Items = g.Select(i => new
                        {
                            i.ItemId,
                            i.ItemName,
                            i.Quantity,
                            i.UnitPrice,
                            StockValue = i.StockValue
                        })
                    })
                    .ToList();

                // Group by category
                var groupedByCategory = lowStockItems
                    .GroupBy(i => i.Category)
                    .Select(g => new
                    {
                        Category = g.Key,
                        ItemCount = g.Count(),
                        TotalQuantity = g.Sum(i => i.Quantity),
                        TotalValue = g.Sum(i => i.UnitPrice * i.Quantity),
                        AverageQuantity = Math.Round(g.Average(i => i.Quantity), 2)
                    })
                    .OrderByDescending(g => g.ItemCount)
                    .ToList();

                return Ok(new
                {
                    Message = $"Found {lowStockItems.Count} items with quantity less than {lowStockThreshold}",
                    Statistics = stats,
                    GroupedByUrgency = groupedByUrgency,
                    GroupedByCategory = groupedByCategory,
                    LowStockItems = lowStockItems,
                    Timestamp = DateTime.UtcNow,
                    ThresholdUsed = lowStockThreshold
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving low stock inventory");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving low stock items." });
            }
        }

        [HttpDelete("low-stock/{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<object>> DeleteLowStockItem(int id, [FromQuery] int? threshold = null)
        {
            try
            {
                int lowStockThreshold = threshold ?? 100;

                if (lowStockThreshold < 0)
                {
                    return BadRequest(new { message = "Threshold cannot be negative." });
                }

                // Find the item by ID
                var item = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == id && i.IsActive);

                if (item == null)
                {
                    return NotFound(new { message = $"Item with ID {id} not found or inactive." });
                }

                // Check if item is below threshold
                if (item.Quantity >= lowStockThreshold)
                {
                    return BadRequest(new
                    {
                        message = $"Item '{item.ItemName}' (ID {id}) has quantity {item.Quantity}, which is not below threshold {lowStockThreshold}."
                    });
                }

                // Delete the item
                _context.InventoryItems.Remove(item);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Deleted item '{item.ItemName}' (ID {id}) with quantity {item.Quantity} below threshold {lowStockThreshold}.",
                    deletedItem = new
                    {
                        item.ItemId,
                        item.ItemName,
                        item.Quantity,
                        item.Category,
                        item.UnitPrice,
                        StockValue = item.UnitPrice * item.Quantity
                    },
                    timestamp = DateTime.UtcNow,
                    thresholdUsed = lowStockThreshold
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting low stock item");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the low stock item." });
            }
        }




        /// <summary>
        /// Get inventory items expiring soon (within specified days)
        /// </summary>
        /// <param name="days">Number of days from now to check for expiry (default: 30)</param>
        /// <returns>List of items expiring soon</returns>
        [HttpGet("expiring-soon")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<InventoryDto>>> GetExpiringSoonInventory([FromQuery] int days = 30)
        {
            try
            {
                if (days <= 0)
                {
                    return BadRequest("Days parameter must be greater than 0.");
                }

                var cutoffDate = DateTime.UtcNow.AddDays(days);

                var expiringItems = await _context.InventoryItems
                    .Where(i => i.IsActive && i.ExpiryDate <= cutoffDate && i.ExpiryDate > DateTime.UtcNow)
                    .OrderBy(i => i.ExpiryDate)
                    .ThenBy(i => i.ItemName)
                    .Select(i => new InventoryDto
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        Description = i.Description,
                        Category = i.Category,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Quantity,
                        UnitOfMeasure = i.UnitOfMeasure,
                        // ReorderLevel = i.ReorderLevel,
                        ExpiryDate = i.ExpiryDate,
                        ManufactureDate = i.ManufactureDate,
                        Supplier = i.Supplier,
                        Location = i.Location,
                        BatchNumber = i.BatchNumber,
                        Barcode = i.Barcode
                    })
                    .ToListAsync();

                // Calculate days until expiry for each item
                var result = expiringItems.Select(item => new
                {
                    Item = item,
                    DaysUntilExpiry = (int)Math.Ceiling((item.ExpiryDate - DateTime.UtcNow).TotalDays)
                }).ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving expiring soon inventory");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving expiring items." });
            }
        }







        [HttpDelete("expiring-soon/{id}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteExpiringSoonItem(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid item id.");
                }

                var item = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == id && i.IsActive);

                if (item == null)
                {
                    return NotFound($"No active inventory item found with id {id}.");
                }

                // Optional: check if item is actually expiring soon
                var now = DateTime.UtcNow;
                var cutoffDate = now.AddDays(30); // or configurable
                if (!(item.ExpiryDate <= cutoffDate && item.ExpiryDate > now))
                {
                    return BadRequest("Item is not expiring soon, cannot delete via this endpoint.");
                }

                _context.InventoryItems.Remove(item);
                await _context.SaveChangesAsync();

                return Ok(new { message = $"Item {id} deleted successfully." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting expiring soon inventory item");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the item." });
            }
        }









        //    [HttpPost("csv")]
        //    [ProducesResponseType(StatusCodes.Status200OK)]
        //    [ProducesResponseType(StatusCodes.Status400BadRequest)]
        //    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        //    [RequestSizeLimit(10_485_760)] // 10MB limit
        //    public async Task<ActionResult<object>> ImportInventoryFromCsv(
        //IFormFile file,
        //[FromQuery] bool overwriteExisting = false)
        //    {
        //        try
        //        {
        //            // Validate file
        //            if (file == null || file.Length == 0)
        //            {
        //                return BadRequest(new { message = "Please upload a CSV file." });
        //            }

        //            if (file.Length > 5_242_880) // 5MB max
        //            {
        //                return BadRequest(new { message = "File size exceeds 5MB limit." });
        //            }

        //            if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        //            {
        //                return BadRequest(new { message = "Only CSV files are supported." });
        //            }

        //            //var importResults = new
        //            //{
        //            //    TotalRecords = 0,
        //            //    Created = 0,
        //            //    Updated = 0,
        //            //    Skipped = 0,
        //            //    Failed = 0,
        //            //    Errors = new List<string>(),
        //            //    Details = new List<object>()
        //            //};
        //            var importResults = new ImportResults();

        //            importResults.Failed++; // ✅ works


        //            using var stream = new StreamReader(file.OpenReadStream());
        //            var csvConfig = new CsvConfiguration(CultureInfo.InvariantCulture)
        //            {
        //                HasHeaderRecord = true,
        //                TrimOptions = TrimOptions.Trim,
        //                MissingFieldFound = null,
        //                HeaderValidated = null,
        //                BadDataFound = context =>
        //                {
        //                    importResults.Errors.Add($"Bad data found at row {context.Row}: {context.RawRecord}");
        //                    importResults.Failed++;
        //                }
        //            };

        //            using var csv = new CsvReader(stream, csvConfig);

        //            // Register class map for CSV parsing
        //            //object value = csv.Context.RegisterClassMap<InventoryCsvMap>();
        //            csv.Context.ReaderConfiguration.RegisterClassMap<InventoryCsvMap>();


        //            var records = csv.GetRecords<InventoryCsvDto>().ToList();
        //            importResults.TotalRecords = records.Count;

        //            // Process each record
        //            foreach (var record in records)
        //            {
        //                try
        //                {
        //                    // Validate required fields
        //                    if (string.IsNullOrWhiteSpace(record.ItemName) ||
        //                        string.IsNullOrWhiteSpace(record.Category) ||
        //                        string.IsNullOrWhiteSpace(record.Barcode))
        //                    {
        //                        importResults.Errors.Add($"Row {records.IndexOf(record) + 2}: Missing required fields (ItemName, Category, or Barcode)");
        //                        importResults.Skipped++;
        //                        continue;
        //                    }

        //                    // Validate numeric fields
        //                    if (record.Quantity < 0 || record.UnitPrice < 0)
        //                    {
        //                        importResults.Errors.Add($"Row {records.IndexOf(record) + 2}: Quantity or UnitPrice cannot be negative");
        //                        importResults.Skipped++;
        //                        continue;
        //                    }

        //                    // Check if item already exists
        //                    var existingItem = await _context.InventoryItems
        //                        .FirstOrDefaultAsync(i => i.Barcode == record.Barcode && i.IsActive);

        //                    if (existingItem != null)
        //                    {
        //                        if (overwriteExisting)
        //                        {
        //                            // Update existing item
        //                            var oldQuantity = existingItem.Quantity;
        //                            var quantityDifference = record.Quantity - oldQuantity;

        //                            existingItem.ItemName = record.ItemName;
        //                            existingItem.Description = record.Description ?? existingItem.Description;
        //                            existingItem.Category = record.Category;
        //                            existingItem.UnitPrice = record.UnitPrice;
        //                            existingItem.Quantity = record.Quantity;
        //                            existingItem.UnitOfMeasure = record.UnitOfMeasure ?? "Unit";
        //                            existingItem.ExpiryDate = record.ExpiryDate;
        //                            existingItem.ManufactureDate = record.ManufactureDate;
        //                            existingItem.Supplier = record.Supplier ?? existingItem.Supplier;
        //                            existingItem.Location = record.Location ?? existingItem.Location;
        //                            existingItem.BatchNumber = record.BatchNumber ?? existingItem.BatchNumber;
        //                            existingItem.LastUpdated = DateTime.UtcNow;

        //                            // Create stock movement if quantity changed
        //                            if (quantityDifference != 0)
        //                            {
        //                                var movementType = quantityDifference > 0 ? "IN" : "OUT";
        //                                var movement = new StockMovement
        //                                {
        //                                    ItemId = existingItem.ItemId,
        //                                    ItemName = existingItem.ItemName,
        //                                    BatchNumber = existingItem.BatchNumber,
        //                                    Barcode = existingItem.Barcode,
        //                                    MovementType = movementType,
        //                                    Quantity = Math.Abs(quantityDifference),
        //                                    UnitOfMeasure = existingItem.UnitOfMeasure,
        //                                    MovementDate = DateTime.UtcNow,
        //                                    Reference = "CSV_IMPORT_UPDATE",
        //                                    Notes = $"Updated via CSV import. Changed from {oldQuantity} to {record.Quantity}",
        //                                    PerformedByUserId = GetCurrentUserId(),
        //                                    UnitPriceAtMovement = existingItem.UnitPrice,
        //                                    TotalValue = existingItem.UnitPrice * Math.Abs(quantityDifference)
        //                                };
        //                                _context.StockMovements.Add(movement);
        //                            }

        //                            importResults.Updated++;
        //                            importResults.Details.Add(new
        //                            {
        //                                Action = "Updated",
        //                                Barcode = record.Barcode,
        //                                ItemName = record.ItemName,
        //                                PreviousQuantity = oldQuantity,
        //                                NewQuantity = record.Quantity
        //                            });
        //                        }
        //                        else
        //                        {
        //                            importResults.Skipped++;
        //                            importResults.Details.Add(new
        //                            {
        //                                Action = "Skipped (exists)",
        //                                Barcode = record.Barcode,
        //                                ItemName = record.ItemName,
        //                                Reason = "Item already exists and overwrite is false"
        //                            });
        //                        }
        //                    }
        //                    else
        //                    {
        //                        // Create new item
        //                        var newItem = new InventoryItem
        //                        {
        //                            ItemName = record.ItemName,
        //                            Description = record.Description,
        //                            Category = record.Category,
        //                            UnitPrice = record.UnitPrice,
        //                            Quantity = record.Quantity,
        //                            UnitOfMeasure = record.UnitOfMeasure ?? "Unit",
        //                            ExpiryDate = record.ExpiryDate,
        //                            ManufactureDate = record.ManufactureDate,
        //                            Supplier = record.Supplier,
        //                            Location = record.Location,
        //                            BatchNumber = record.BatchNumber,
        //                            Barcode = record.Barcode,
        //                            AddedDate = DateTime.UtcNow,
        //                            IsActive = true
        //                        };

        //                        _context.InventoryItems.Add(newItem);
        //                        await _context.SaveChangesAsync();

        //                        // Create initial stock movement
        //                        var movement = new StockMovement
        //                        {
        //                            ItemId = newItem.ItemId,
        //                            ItemName = newItem.ItemName,
        //                            BatchNumber = newItem.BatchNumber,
        //                            Barcode = newItem.Barcode,
        //                            MovementType = "IN",
        //                            Quantity = newItem.Quantity,
        //                            UnitOfMeasure = newItem.UnitOfMeasure,
        //                            MovementDate = DateTime.UtcNow,
        //                            Reference = "CSV_IMPORT_NEW",
        //                            Notes = "Created via CSV import",
        //                            PerformedByUserId = GetCurrentUserId(),
        //                            UnitPriceAtMovement = newItem.UnitPrice,
        //                            TotalValue = newItem.UnitPrice * newItem.Quantity
        //                        };
        //                        _context.StockMovements.Add(movement);

        //                        importResults.Created++;
        //                        importResults.Details.Add(new
        //                        {
        //                            Action = "Created",
        //                            Barcode = record.Barcode,
        //                            ItemName = record.ItemName,
        //                            Quantity = record.Quantity
        //                        });
        //                    }

        //                    await _context.SaveChangesAsync();
        //                }
        //                catch (Exception ex)
        //                {
        //                    _logger.LogError(ex, $"Error processing CSV record for barcode: {record.Barcode}");
        //                    importResults.Failed++;
        //                    importResults.Errors.Add($"Row {records.IndexOf(record) + 2}: {ex.Message}");
        //                }
        //            }

        //            // Save all changes
        //            await _context.SaveChangesAsync();

        //            return Ok(new
        //            {
        //                Message = $"CSV import completed. Processed {importResults.TotalRecords} records",
        //                Summary = new
        //                {
        //                    importResults.TotalRecords,
        //                    importResults.Created,
        //                    importResults.Updated,
        //                    importResults.Skipped,
        //                    importResults.Failed
        //                },
        //                Errors = importResults.Errors,
        //                Details = importResults.Details,
        //                Timestamp = DateTime.UtcNow,
        //                ImportedBy = GetCurrentUserId()
        //            });
        //        }
        //        catch (Exception ex)
        //        {
        //            _logger.LogError(ex, "Error importing inventory from CSV");
        //            return StatusCode(StatusCodes.Status500InternalServerError,
        //                new { message = "An error occurred while importing CSV file.", error = ex.Message });
        //        }
        //    }

        // <summary>
        /// Generate and download a CSV template for inventory import
        /// </summary>
        /// <param name="templateRequest">Template generation options</param>
        /// <returns>CSV template file with headers and optional examples</returns>
        /// <summary>
        /// Download CSV template OR import inventory from CSV file
        /// - If no file uploaded: Returns empty CSV template
        /// - If file uploaded: Imports inventory from CSV
        /// </summary>
        /// <param name="file">CSV file to import (optional)</param>
        /// <param name="overwriteExisting">Overwrite existing items when importing</param>
        /// <returns>CSV template file or import results</returns>



        /// <summary>
        /// Download CSV template OR import inventory from CSV file
        /// - If no file uploaded: Returns empty CSV template
        /// - If file uploaded: Imports inventory from CSV
        /// </summary>
        /// <param name="file">CSV file to import (optional)</param>
        /// <param name="overwriteExisting">Overwrite existing items when importing</param>
        /// <returns>CSV template file or import results</returns>

        [HttpPost("csv")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [RequestSizeLimit(10_485_760)] // 10MB limit
        [Produces("text/csv", "application/json")]
        public async Task<IActionResult> HandleCsvRequest(
    IFormFile file = null,
    [FromQuery] bool overwriteExisting = false)
        {
            _logger.LogInformation("CSV request received. File present: {HasFile}", file != null);

            try
            {
                // OPTION 1: No file provided - Generate and return CSV template
                if (file == null || file.Length == 0)
                {
                    _logger.LogInformation("No file provided, generating CSV template");
                    return GenerateEmptyCsvTemplate();
                }

                // OPTION 2: File provided - Process CSV import
                _logger.LogInformation("File provided, processing CSV import. Filename: {FileName}", file.FileName);
                return await ProcessCsvImport(file, overwriteExisting);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling CSV request");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while processing CSV request.",
                        error = ex.Message
                    });
            }
        }







        [HttpPost("Emptycsv")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        [Produces("text/csv")]
        public IActionResult GenerateEmptyInventoryCsv()
        {
            try
            {
                // Create CSV content with just the headers
                var csvContent = "ItemName,Description,Category,UnitPrice,Quantity,UnitOfMeasure,ExpiryDate,ManufactureDate,Supplier,Location,BatchNumber,Barcode";

                // Convert to bytes with UTF-8 encoding
                var bytes = Encoding.UTF8.GetBytes(csvContent);

                // Log the CSV generation
                _logger.LogInformation("Empty inventory CSV generated by user {UserId}", GetCurrentUserId());

                // Return the CSV file with appropriate headers
                var fileName = $"Inventory_Import_Template_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";

                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating empty inventory CSV");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while generating CSV file.",
                        error = ex.Message
                    });
            }
        }


        // Method to generate empty CSV template
        private IActionResult GenerateEmptyCsvTemplate()
        {
            try
            {
                var csvBuilder = new StringBuilder();

                // Add UTF-8 BOM for Excel compatibility
                csvBuilder.Append('\ufeff');

                // Add column headers
                csvBuilder.AppendLine("ItemName,Description,Category,UnitPrice,Quantity,UnitOfMeasure,ExpiryDate,ManufactureDate,Supplier,Location,BatchNumber,Barcode");

                // Add one empty row for data entry
                csvBuilder.AppendLine(",,,,,,,,,,");

                var csvContent = csvBuilder.ToString();
                var bytes = Encoding.UTF8.GetBytes(csvContent);

                _logger.LogInformation("Empty CSV template generated by user {UserId}", GetCurrentUserId());

                var fileName = $"Inventory_Template_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
                return File(bytes, "text/csv", fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating CSV template");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "An error occurred while generating CSV template.",
                        error = ex.Message
                    });
            }
        }

        // Method to process CSV import
        private async Task<IActionResult> ProcessCsvImport(IFormFile file, bool overwriteExisting)
        {
            _logger.LogInformation("Starting CSV import process. Overwrite: {Overwrite}", overwriteExisting);

            // Validate file
            if (file.Length > 5_242_880) // 5MB max
            {
                _logger.LogWarning("File size {FileSize} exceeds 5MB limit", file.Length);
                return BadRequest(new { message = "File size exceeds 5MB limit." });
            }

            if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Invalid file extension: {FileName}", file.FileName);
                return BadRequest(new { message = "Only CSV files are supported." });
            }

            var importResults = new ImportResults();
            List<InventoryCsvDto> records = null;

            try
            {
                _logger.LogInformation("Reading CSV file: {FileName}", file.FileName);

                using var stream = new StreamReader(file.OpenReadStream());

                // SIMPLIFIED CsvConfiguration - Remove problematic settings
                var csvConfig = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    TrimOptions = TrimOptions.Trim,
                    // Remove BadDataFound handler temporarily to isolate the issue
                    MissingFieldFound = null,
                    HeaderValidated = null
                };

                using var csv = new CsvReader(stream, csvConfig);

                // Try SIMPLE parsing without class map first
                try
                {
                    _logger.LogInformation("Attempting to parse CSV without class map...");

                    // Read the header to see what columns we have
                    csv.Read();
                    csv.ReadHeader();

                    _logger.LogInformation("CSV headers found: {Headers}", string.Join(", ", csv.HeaderRecord));

                    // Read all records
                    records = new List<InventoryCsvDto>();

                    while (csv.Read())
                    {
                        try
                        {
                            var record = new InventoryCsvDto
                            {
                                ItemName = csv.GetField("ItemName") ?? csv.GetField("Product Name") ?? csv.GetField("Name") ?? "",
                                Description = csv.GetField("Description") ?? csv.GetField("Desc") ?? "",
                                Category = csv.GetField("Category") ?? csv.GetField("Type") ?? csv.GetField("Product Type") ?? "",
                                UnitPrice = ParseDecimal(csv.GetField("UnitPrice") ?? csv.GetField("Price") ?? csv.GetField("Cost") ?? csv.GetField("Unit Cost") ?? "0"),
                                Quantity = ParseInt(csv.GetField("Quantity") ?? csv.GetField("Qty") ?? csv.GetField("Stock") ?? csv.GetField("Stock Level") ?? "0"),
                                UnitOfMeasure = csv.GetField("UnitOfMeasure") ?? csv.GetField("UOM") ?? csv.GetField("Unit") ?? csv.GetField("Measurement") ?? "Unit",
                                ExpiryDate = ParseDate(csv.GetField("ExpiryDate") ?? csv.GetField("Expiry") ?? csv.GetField("Expiration") ?? csv.GetField("Best Before") ?? ""),
                                ManufactureDate = ParseDate(csv.GetField("ManufactureDate") ?? csv.GetField("ProductionDate") ?? csv.GetField("Made On") ?? csv.GetField("Production Date") ?? ""),
                                Supplier = csv.GetField("Supplier") ?? csv.GetField("Vendor") ?? csv.GetField("Manufacturer") ?? "",
                                Location = csv.GetField("Location") ?? csv.GetField("Storage") ?? csv.GetField("Storage Location") ?? csv.GetField("Shelf") ?? "",
                                BatchNumber = csv.GetField("BatchNumber") ?? csv.GetField("Batch") ?? csv.GetField("Lot") ?? csv.GetField("Lot Number") ?? "",
                                Barcode = csv.GetField("Barcode") ?? csv.GetField("SKU") ?? csv.GetField("Product Code") ?? csv.GetField("UPC") ?? ""
                            };

                            records.Add(record);
                        }
                        catch (Exception rowEx)
                        {
                            _logger.LogWarning("Error parsing row {Row}: {Error}", csv.Context.Parser.Row, rowEx.Message);
                            importResults.Errors.Add($"Row {csv.Context.Parser.Row}: Error parsing data - {rowEx.Message}");
                            importResults.Failed++;
                        }
                    }

                    importResults.TotalRecords = records.Count;
                    _logger.LogInformation("Successfully parsed {RecordCount} records from CSV using manual parsing", records.Count);
                }
                catch (Exception parseEx)
                {
                    _logger.LogError(parseEx, "Manual CSV parsing failed. Trying with class map...");

                    // Reset stream and try with class map
                    stream.BaseStream.Position = 0;
                    stream.DiscardBufferedData();

                    using var csv2 = new CsvReader(stream, csvConfig);

                    try
                    {
                        csv2.Context.RegisterClassMap<InventoryCsvMap>();
                        records = csv2.GetRecords<InventoryCsvDto>().ToList();
                        importResults.TotalRecords = records.Count;
                        _logger.LogInformation("Successfully parsed {RecordCount} records from CSV using class map", records.Count);
                    }
                    catch (Exception mapEx)
                    {
                        _logger.LogError(mapEx, "Both parsing methods failed");
                        return BadRequest(new
                        {
                            message = "Error parsing CSV file. Please check the format and column names.",
                            error = mapEx.Message,
                            suggestion = "Make sure your CSV has headers matching: ItemName, Category, Barcode, etc."
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error reading or parsing CSV file");
                return BadRequest(new
                {
                    message = "Error reading CSV file.",
                    error = ex.Message,
                    innerError = ex.InnerException?.Message
                });
            }

            // If no records were parsed, return error
            if (records == null || records.Count == 0)
            {
                _logger.LogWarning("No valid records found in CSV file");
                return BadRequest(new
                {
                    message = "No valid records found in CSV file.",
                    suggestion = "Check that your CSV has data rows and correct column headers."
                });
            }

            // Process each record
            _logger.LogInformation("Processing {RecordCount} records", records.Count);

            for (int i = 0; i < records.Count; i++)
            {
                var record = records[i];

                try
                {
                    // Validate required fields
                    if (string.IsNullOrWhiteSpace(record.ItemName) ||
                        string.IsNullOrWhiteSpace(record.Category) ||
                        string.IsNullOrWhiteSpace(record.Barcode))
                    {
                        var errorMsg = $"Row {i + 2}: Missing required fields (ItemName, Category, or Barcode)";
                        importResults.Errors.Add(errorMsg);
                        importResults.Skipped++;
                        continue;
                    }

                    // Validate numeric fields
                    if (record.Quantity < 0 || record.UnitPrice < 0)
                    {
                        var errorMsg = $"Row {i + 2}: Quantity or UnitPrice cannot be negative";
                        importResults.Errors.Add(errorMsg);
                        importResults.Skipped++;
                        continue;
                    }

                    // Check if item already exists
                    var existingItem = await _context.InventoryItems
                        .FirstOrDefaultAsync(item => item.Barcode == record.Barcode && item.IsActive);

                    if (existingItem != null)
                    {
                        if (overwriteExisting)
                        {
                            // Update existing item
                            var oldQuantity = existingItem.Quantity;
                            var quantityDifference = record.Quantity - oldQuantity;

                            existingItem.ItemName = record.ItemName;
                            existingItem.Description = record.Description ?? existingItem.Description;
                            existingItem.Category = record.Category;
                            existingItem.UnitPrice = record.UnitPrice;
                            existingItem.Quantity = record.Quantity;
                            existingItem.UnitOfMeasure = record.UnitOfMeasure ?? "Unit";
                            existingItem.ExpiryDate = record.ExpiryDate;
                            existingItem.ManufactureDate = record.ManufactureDate;
                            existingItem.Supplier = record.Supplier ?? existingItem.Supplier;
                            existingItem.Location = record.Location ?? existingItem.Location;
                            existingItem.BatchNumber = record.BatchNumber ?? existingItem.BatchNumber;
                            existingItem.LastUpdated = DateTime.UtcNow;

                            // Create stock movement if quantity changed
                            if (quantityDifference != 0)
                            {
                                var movementType = quantityDifference > 0 ? "IN" : "OUT";
                                var movement = new StockMovement
                                {
                                    ItemId = existingItem.ItemId,
                                    ItemName = existingItem.ItemName,
                                    BatchNumber = existingItem.BatchNumber,
                                    Barcode = existingItem.Barcode,
                                    MovementType = movementType,
                                    Quantity = Math.Abs(quantityDifference),
                                    UnitOfMeasure = existingItem.UnitOfMeasure,
                                    MovementDate = DateTime.UtcNow,
                                    Reference = "CSV_IMPORT_UPDATE",
                                    Notes = $"Updated via CSV import. Changed from {oldQuantity} to {record.Quantity}",
                                    PerformedByUserId = GetCurrentUserId(),
                                    UnitPriceAtMovement = existingItem.UnitPrice,
                                    TotalValue = existingItem.UnitPrice * Math.Abs(quantityDifference)
                                };
                                _context.StockMovements.Add(movement);
                            }

                            importResults.Updated++;
                            importResults.Details.Add(new
                            {
                                Action = "Updated",
                                Barcode = record.Barcode,
                                ItemName = record.ItemName,
                                PreviousQuantity = oldQuantity,
                                NewQuantity = record.Quantity
                            });
                        }
                        else
                        {
                            importResults.Skipped++;
                            importResults.Details.Add(new
                            {
                                Action = "Skipped (exists)",
                                Barcode = record.Barcode,
                                ItemName = record.ItemName,
                                Reason = "Item already exists and overwrite is false"
                            });
                        }
                    }
                    else
                    {
                        // Create new item
                        var newItem = new InventoryItem
                        {
                            ItemName = record.ItemName,
                            Description = record.Description,
                            Category = record.Category,
                            UnitPrice = record.UnitPrice,
                            Quantity = record.Quantity,
                            UnitOfMeasure = record.UnitOfMeasure ?? "Unit",
                            ExpiryDate = record.ExpiryDate,
                            ManufactureDate = record.ManufactureDate,
                            Supplier = record.Supplier,
                            Location = record.Location,
                            BatchNumber = record.BatchNumber,
                            Barcode = record.Barcode,
                            AddedDate = DateTime.UtcNow,
                            IsActive = true
                        };

                        _context.InventoryItems.Add(newItem);
                        await _context.SaveChangesAsync();

                        // Create initial stock movement
                        var movement = new StockMovement
                        {
                            ItemId = newItem.ItemId,
                            ItemName = newItem.ItemName,
                            BatchNumber = newItem.BatchNumber,
                            Barcode = newItem.Barcode,
                            MovementType = "IN",
                            Quantity = newItem.Quantity,
                            UnitOfMeasure = newItem.UnitOfMeasure,
                            MovementDate = DateTime.UtcNow,
                            Reference = "CSV_IMPORT_NEW",
                            Notes = "Created via CSV import",
                            PerformedByUserId = GetCurrentUserId(),
                            UnitPriceAtMovement = newItem.UnitPrice,
                            TotalValue = newItem.UnitPrice * newItem.Quantity
                        };
                        _context.StockMovements.Add(movement);

                        importResults.Created++;
                        importResults.Details.Add(new
                        {
                            Action = "Created",
                            Barcode = record.Barcode,
                            ItemName = record.ItemName,
                            Quantity = record.Quantity
                        });
                    }

                    await _context.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Error processing CSV record {i + 1} for barcode: {record.Barcode}");
                    importResults.Failed++;
                    importResults.Errors.Add($"Row {i + 2}: {ex.Message}");
                }
            }

            // Final save
            await _context.SaveChangesAsync();

            _logger.LogInformation("CSV import completed. Summary: {Created} created, {Updated} updated, {Skipped} skipped, {Failed} failed",
                importResults.Created, importResults.Updated, importResults.Skipped, importResults.Failed);

            return Ok(new
            {
                Message = $"CSV import completed. Processed {importResults.TotalRecords} records",
                Summary = new
                {
                    importResults.TotalRecords,
                    importResults.Created,
                    importResults.Updated,
                    importResults.Skipped,
                    importResults.Failed
                },
                Errors = importResults.Errors,
                Details = importResults.Details,
                Timestamp = DateTime.UtcNow,
                ImportedBy = GetCurrentUserId()
            });
        }

        // Helper methods for parsing
        private decimal ParseDecimal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return 0;
            if (decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal result))
                return result;
            return 0;
        }

        private int ParseInt(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return 0;
            if (int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out int result))
                return result;
            return 0;
        }

        private DateTime ParseDate(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return DateTime.MinValue;

            // Try different date formats
            string[] formats = { "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy", "yyyy/MM/dd" };

            if (DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result))
                return result;

            // Try generic parse as fallback
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                return result;

            return DateTime.MinValue;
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
            return 0; // Return 0 or handle as needed for system/user actions
        }


        public class ImportResults
        {
            public int TotalRecords { get; set; } = 0;
            public int Created { get; set; } = 0;
            public int Updated { get; set; } = 0;
            public int Skipped { get; set; } = 0;
            public int Failed { get; set; } = 0;
            public List<string> Errors { get; set; } = new List<string>();
            public List<object> Details { get; set; } = new List<object>();
        }

        public class InventoryCsvDto
        {
            public string ItemName { get; set; }
            public string Description { get; set; }
            public string Category { get; set; }
            public decimal UnitPrice { get; set; }
            public int Quantity { get; set; }
            public string UnitOfMeasure { get; set; }
            public DateTime ExpiryDate { get; set; }
            public DateTime ManufactureDate { get; set; }
            public string Supplier { get; set; }
            public string Location { get; set; }
            public string BatchNumber { get; set; }
            public string Barcode { get; set; }
        }

        // Optional: Keep the class map but we're not using it in the manual parsing
        public class InventoryCsvMap : ClassMap<InventoryCsvDto>
        {
            public InventoryCsvMap()
            {
                Map(m => m.ItemName).Name("ItemName", "Product Name", "Name");
                Map(m => m.Description).Name("Description", "Desc");
                Map(m => m.Category).Name("Category", "Type", "Product Type");
                Map(m => m.UnitPrice).Name("UnitPrice", "Price", "Cost", "Unit Cost");
                Map(m => m.Quantity).Name("Quantity", "Qty", "Stock", "Stock Level");
                Map(m => m.UnitOfMeasure).Name("UnitOfMeasure", "UOM", "Unit", "Measurement");
                Map(m => m.ExpiryDate).Name("ExpiryDate", "Expiry", "Expiration", "Best Before");
                Map(m => m.ManufactureDate).Name("ManufactureDate", "ProductionDate", "Made On", "Production Date");
                Map(m => m.Supplier).Name("Supplier", "Vendor", "Manufacturer");
                Map(m => m.Location).Name("Location", "Storage", "Storage Location", "Shelf");
                Map(m => m.BatchNumber).Name("BatchNumber", "Batch", "Lot", "Lot Number");
                Map(m => m.Barcode).Name("Barcode", "SKU", "Product Code", "UPC");
            }
        }



    }
}