using EcoTrack.API.Data;
using EcoTrack.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EcoTrack.API.Controllers
{
    [Route("api/item-sales-forecast")]
    [ApiController]
    [Authorize]
    public class SalesForecastController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<SalesForecastController> _logger;

        public SalesForecastController(AppDbContext context, ILogger<SalesForecastController> logger)
        {
            _context = context;
            _logger = logger;
        }

        #region Core CRUD Operations

        /// <summary>
        /// Get all sales forecasts with optional filtering
        /// </summary>
        /// <param name="itemId">Filter by inventory item ID</param>
        /// <param name="itemName">Filter by item name</param>
        /// <param name="period">Filter by forecast period (Daily, Weekly, Monthly)</param>
        /// <param name="startDate">Filter by start date (inclusive)</param>
        /// <param name="endDate">Filter by end date (inclusive)</param>
        /// <param name="minConfidence">Minimum confidence level (0-100)</param>
        /// <param name="search">Search by item name or batch number</param>
        /// <param name="page">Page number (default: 1)</param>
        /// <param name="pageSize">Items per page (default: 20)</param>
        /// <returns>List of sales forecasts</returns>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetSalesForecasts(
            [FromQuery] int? itemId = null,
            [FromQuery] string? itemName = null,
            [FromQuery] string? period = null,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null,
            [FromQuery] decimal? minConfidence = null,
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

                if (minConfidence.HasValue && (minConfidence < 0 || minConfidence > 100))
                {
                    return BadRequest("Confidence level must be between 0 and 100.");
                }

                // Base query with includes
                var query = _context.SalesForecasts
                    .Include(sf => sf.InventoryItem)
                    .AsQueryable();

                // Apply filters
                if (itemId.HasValue)
                {
                    query = query.Where(sf => sf.ItemId == itemId.Value);
                }

                if (!string.IsNullOrEmpty(itemName))
                {
                    query = query.Where(sf => sf.ItemName.ToLower().Contains(itemName.ToLower()));
                }

                if (!string.IsNullOrEmpty(period))
                {
                    query = query.Where(sf => sf.Period == period);
                }

                if (startDate.HasValue)
                {
                    query = query.Where(sf => sf.ForecastDate >= startDate.Value.Date);
                }

                if (endDate.HasValue)
                {
                    query = query.Where(sf => sf.ForecastDate <= endDate.Value.Date.AddDays(1).AddTicks(-1));
                }

                if (minConfidence.HasValue)
                {
                    query = query.Where(sf => sf.ConfidenceLevel >= minConfidence.Value);
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower();
                    query = query.Where(sf =>
                        sf.ItemName.ToLower().Contains(search) ||
                        sf.BatchNumber.ToLower().Contains(search) ||
                        sf.Barcode.ToLower().Contains(search));
                }

                // Get total count for pagination
                var totalCount = await query.CountAsync();
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                // Apply pagination
                var forecasts = await query
                    .OrderByDescending(sf => sf.ForecastDate)
                    .ThenBy(sf => sf.ItemName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(sf => new SalesForecastDto
                    {
                        ForecastId = sf.ForecastId,
                        ItemId = sf.ItemId,
                        ItemName = sf.ItemName,
                        BatchNumber = sf.BatchNumber,
                        Barcode = sf.Barcode,
                        Quantity = sf.Quantity,
                        UnitOfMeasure = sf.UnitOfMeasure,
                        ForecastDate = sf.ForecastDate,
                        Period = sf.Period,
                        PredictedSales = sf.PredictedSales,
                        ConfidenceLevel = sf.ConfidenceLevel,
                        ActualSales = sf.ActualSales,
                        AccuracyPercentage = sf.AccuracyPercentage,
                        FactorsConsidered = sf.FactorsConsidered
                    })
                    .ToListAsync();

                // Calculate summary statistics
                var summary = await query
                    .GroupBy(_ => 1)
                    .Select(g => new
                    {
                        TotalForecasts = g.Count(),
                        TotalPredictedSales = g.Sum(sf => sf.PredictedSales),
                        TotalActualSales = g.Sum(sf => sf.ActualSales),
                        AverageConfidence = g.Average(sf => sf.ConfidenceLevel),
                        AverageAccuracy = g.Average(sf => sf.AccuracyPercentage),
                        TotalItems = g.Select(sf => sf.ItemId).Distinct().Count()
                    })
                    .FirstOrDefaultAsync();

                // Group by confidence level categories
                var confidenceGroups = await query
                    .GroupBy(sf => sf.ConfidenceLevel >= 80 ? "High" : sf.ConfidenceLevel >= 60 ? "Medium" : "Low")
                    .Select(g => new
                    {
                        ConfidenceCategory = g.Key,
                        Count = g.Count(),
                        AveragePredictedSales = g.Average(sf => sf.PredictedSales)
                    })
                    .ToListAsync();

                // Add pagination metadata to response headers
                Response.Headers.Append("X-Pagination-TotalCount", totalCount.ToString());
                Response.Headers.Append("X-Pagination-TotalPages", totalPages.ToString());
                Response.Headers.Append("X-Pagination-CurrentPage", page.ToString());
                Response.Headers.Append("X-Pagination-PageSize", pageSize.ToString());

                return Ok(new
                {
                    SalesForecasts = forecasts,
                    Summary = summary ?? new
                    {
                        TotalForecasts = 0,
                        TotalPredictedSales = 0,
                        TotalActualSales = 0,
                        AverageConfidence = 0m,
                        AverageAccuracy = 0m,
                        TotalItems = 0
                    },
                    ConfidenceAnalysis = confidenceGroups,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving sales forecasts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving sales forecasts." });
            }
        }

        /// <summary>
        /// Get a specific sales forecast by ID
        /// </summary>
        /// <param name="forecastId">Sales forecast ID</param>
        /// <returns>Sales forecast details</returns>
        [HttpGet("{forecastId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SalesForecastDto>> GetSalesForecast(int forecastId)
        {
            try
            {
                var forecast = await _context.SalesForecasts
                    .Include(sf => sf.InventoryItem)
                    .Where(sf => sf.ForecastId == forecastId)
                    .Select(sf => new SalesForecastDto
                    {
                        ForecastId = sf.ForecastId,
                        ItemId = sf.ItemId,
                        ItemName = sf.ItemName,
                        BatchNumber = sf.BatchNumber,
                        Barcode = sf.Barcode,
                        Quantity = sf.Quantity,
                        UnitOfMeasure = sf.UnitOfMeasure,
                        ForecastDate = sf.ForecastDate,
                        Period = sf.Period,
                        PredictedSales = sf.PredictedSales,
                        ConfidenceLevel = sf.ConfidenceLevel,
                        ActualSales = sf.ActualSales,
                        AccuracyPercentage = sf.AccuracyPercentage,
                        FactorsConsidered = sf.FactorsConsidered,
                        //ItemDetails = new
                        //{
                        //    sf.InventoryItem.Category,
                        //    sf.InventoryItem.Description,
                        //    sf.InventoryItem.UnitPrice,
                        //    sf.InventoryItem.Supplier,
                        //    CurrentStock = sf.InventoryItem.Quantity
                        //}
                    })
                    .FirstOrDefaultAsync();

                if (forecast == null)
                {
                    return NotFound(new { message = $"Sales forecast with ID {forecastId} not found." });
                }

                return Ok(forecast);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving sales forecast with ID {forecastId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving the sales forecast." });
            }
        }

        /// <summary>
        /// Create a new sales forecast
        /// </summary>
        /// <param name="forecastDto">Sales forecast data</param>
        /// <returns>Created sales forecast</returns>







        //[HttpPost]
        //[ProducesResponseType(StatusCodes.Status201Created)]
        //[ProducesResponseType(StatusCodes.Status400BadRequest)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //public async Task<ActionResult<SalesForecastDto>> CreateSalesForecast([FromBody] CreateSalesForecastDto forecastDto)
        //{
        //    try
        //    {
        //        if (!ModelState.IsValid)
        //        {
        //            return BadRequest(ModelState);
        //        }

        //        // Validate forecast data
        //        if (forecastDto.PredictedSales < 0)
        //        {
        //            return BadRequest(new { message = "Predicted sales cannot be negative." });
        //        }

        //        if (forecastDto.ConfidenceLevel < 0 || forecastDto.ConfidenceLevel > 100)
        //        {
        //            return BadRequest(new { message = "Confidence level must be between 0 and 100." });
        //        }

        //        // Find inventory item
        //        var inventoryItem = await _context.InventoryItems
        //            .FirstOrDefaultAsync(i => i.ItemId == forecastDto.ItemId && i.IsActive);

        //        if (inventoryItem == null)
        //        {
        //            return NotFound(new { message = $"Inventory item with ID {forecastDto.ItemId} not found or not active." });
        //        }

        //        // Validate actual sales don't exceed current stock
        //        if (forecastDto.ActualSales.HasValue)
        //        {
        //            if (forecastDto.ActualSales.Value < 0)
        //            {
        //                return BadRequest(new { message = "Actual sales cannot be negative." });
        //            }

        //            if (forecastDto.ActualSales.Value > inventoryItem.Quantity)
        //            {
        //                return BadRequest(new
        //                {
        //                    message = $"Actual sales ({forecastDto.ActualSales.Value}) exceed current stock ({inventoryItem.Quantity}).",
        //                    currentStock = inventoryItem.Quantity,
        //                    requestedSales = forecastDto.ActualSales.Value
        //                });
        //            }
        //        }

        //        // Calculate accuracy if actual sales provided
        //        decimal accuracyPercentage = 0;
        //        if (forecastDto.ActualSales.HasValue && forecastDto.PredictedSales > 0)
        //        {
        //            accuracyPercentage = CalculateAccuracy(forecastDto.PredictedSales, forecastDto.ActualSales.Value);
        //        }

        //        // Store old quantity for stock movement if we're going to reduce inventory
        //        var oldQuantity = inventoryItem.Quantity;
        //        var actualSales = forecastDto.ActualSales ?? 0;

        //        // Create sales forecast
        //        var salesForecast = new SalesForecast
        //        {
        //            ItemId = forecastDto.ItemId,
        //            ItemName = inventoryItem.ItemName,
        //            BatchNumber = inventoryItem.BatchNumber,
        //            Barcode = inventoryItem.Barcode,
        //            Quantity = inventoryItem.Quantity, // Current quantity before reduction
        //            UnitOfMeasure = forecastDto.UnitOfMeasure ?? inventoryItem.UnitOfMeasure,
        //            ForecastDate = forecastDto.ForecastDate,
        //            Period = forecastDto.Period,
        //            PredictedSales = forecastDto.PredictedSales,
        //            ConfidenceLevel = forecastDto.ConfidenceLevel,
        //            ActualSales = actualSales,
        //            AccuracyPercentage = accuracyPercentage,
        //            GeneratedDate = DateTime.UtcNow,
        //            FactorsConsidered = forecastDto.FactorsConsidered
        //        };

        //        _context.SalesForecasts.Add(salesForecast);

        //        // Update inventory quantity if actual sales provided
        //        if (actualSales > 0)
        //        {
        //            // Reduce inventory quantity
        //            inventoryItem.Quantity -= actualSales;
        //            inventoryItem.LastUpdated = DateTime.UtcNow;

        //            // Create stock movement record
        //            var stockMovement = new StockMovement
        //            {
        //                ItemId = inventoryItem.ItemId,
        //                ItemName = inventoryItem.ItemName,
        //                BatchNumber = inventoryItem.BatchNumber,
        //                Barcode = inventoryItem.Barcode,
        //                MovementType = "OUT",
        //                Quantity = actualSales,
        //                UnitOfMeasure = inventoryItem.UnitOfMeasure,
        //                MovementDate = DateTime.UtcNow,
        //                Reference = $"SALES_FORECAST_{salesForecast.ForecastId}",
        //                Notes = $"Sales recorded from forecast. Forecast ID: {salesForecast.ForecastId}",
        //                PerformedByUserId = GetCurrentUserId(),
        //                UnitPriceAtMovement = inventoryItem.UnitPrice,
        //                TotalValue = inventoryItem.UnitPrice * actualSales
        //            };

        //            _context.StockMovements.Add(stockMovement);

        //            // Also update the quantity in the sales forecast to reflect the new quantity
        //            salesForecast.Quantity = inventoryItem.Quantity;
        //        }

        //        await _context.SaveChangesAsync();

        //        _logger.LogInformation($"Created sales forecast for item: {inventoryItem.ItemName} (Forecast ID: {salesForecast.ForecastId})");

        //        // Return created forecast
        //        var createdDto = new SalesForecastDto
        //        {
        //            ForecastId = salesForecast.ForecastId,
        //            ItemId = salesForecast.ItemId,
        //            ItemName = salesForecast.ItemName,
        //            BatchNumber = salesForecast.BatchNumber,
        //            Barcode = salesForecast.Barcode,
        //            Quantity = salesForecast.Quantity, // This now has the updated quantity
        //            UnitOfMeasure = salesForecast.UnitOfMeasure,
        //            ForecastDate = salesForecast.ForecastDate,
        //            Period = salesForecast.Period,
        //            PredictedSales = salesForecast.PredictedSales,
        //            ConfidenceLevel = salesForecast.ConfidenceLevel,
        //            ActualSales = salesForecast.ActualSales,
        //            AccuracyPercentage = salesForecast.AccuracyPercentage,
        //            FactorsConsidered = salesForecast.FactorsConsidered
        //        };

        //        return CreatedAtAction(nameof(GetSalesForecast), new { forecastId = salesForecast.ForecastId }, new
        //        {
        //            message = $"Sales forecast created successfully for '{inventoryItem.ItemName}'.",
        //            salesForecast = createdDto,
        //            inventoryUpdate = actualSales > 0 ? new
        //            {
        //                message = $"Inventory reduced by {actualSales} units.",
        //                previousQuantity = oldQuantity,
        //                newQuantity = inventoryItem.Quantity,
        //                reduction = actualSales
        //            } : null,
        //            itemDetails = new
        //            {
        //                inventoryItem.ItemId,
        //                inventoryItem.ItemName,
        //                inventoryItem.Category,
        //                inventoryItem.Quantity,
        //                inventoryItem.UnitPrice,
        //                TotalStockValue = inventoryItem.Quantity * inventoryItem.UnitPrice
        //            }
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, "Error creating sales forecast");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new { message = "An error occurred while creating the sales forecast." });
        //    }
        //}


        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SalesForecastDto>> CreateSalesForecast([FromBody] CreateSalesForecastDto forecastDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Validate forecast data
                if (forecastDto.PredictedSales < 0)
                {
                    return BadRequest(new { message = "Predicted sales cannot be negative." });
                }

                if (forecastDto.ConfidenceLevel < 0 || forecastDto.ConfidenceLevel > 100)
                {
                    return BadRequest(new { message = "Confidence level must be between 0 and 100." });
                }

                // Find inventory item
                var inventoryItem = await _context.InventoryItems
                    .FirstOrDefaultAsync(i => i.ItemId == forecastDto.ItemId && i.IsActive);

                if (inventoryItem == null)
                {
                    return NotFound(new { message = $"Inventory item with ID {forecastDto.ItemId} not found or not active." });
                }

                // Validate actual sales don't exceed current stock
                if (forecastDto.ActualSales.HasValue)
                {
                    if (forecastDto.ActualSales.Value < 0)
                    {
                        return BadRequest(new { message = "Actual sales cannot be negative." });
                    }

                    if (forecastDto.ActualSales.Value > inventoryItem.Quantity)
                    {
                        return BadRequest(new
                        {
                            message = $"Actual sales ({forecastDto.ActualSales.Value}) exceed current stock ({inventoryItem.Quantity}).",
                            currentStock = inventoryItem.Quantity,
                            requestedSales = forecastDto.ActualSales.Value
                        });
                    }
                }

                // Calculate accuracy if actual sales provided
                decimal accuracyPercentage = 0;
                if (forecastDto.ActualSales.HasValue && forecastDto.PredictedSales > 0)
                {
                    accuracyPercentage = CalculateAccuracy(forecastDto.PredictedSales, forecastDto.ActualSales.Value);
                }

                // Store old quantity for stock movement if we're going to reduce inventory
                var oldQuantity = inventoryItem.Quantity;
                var actualSales = forecastDto.ActualSales ?? 0;

                // Create sales forecast
                var salesForecast = new SalesForecast
                {
                    ItemId = forecastDto.ItemId,
                    ItemName = forecastDto.ItemName ?? inventoryItem.ItemName, // ✅ Use ItemName from request if provided
                    BatchNumber = inventoryItem.BatchNumber,
                    Barcode = inventoryItem.Barcode,
                    Quantity = inventoryItem.Quantity, // Current quantity before reduction
                    UnitOfMeasure = forecastDto.UnitOfMeasure ?? inventoryItem.UnitOfMeasure,
                    ForecastDate = forecastDto.ForecastDate,
                    Period = forecastDto.Period,
                    PredictedSales = forecastDto.PredictedSales,
                    ConfidenceLevel = forecastDto.ConfidenceLevel,
                    ActualSales = actualSales,
                    AccuracyPercentage = accuracyPercentage,
                    GeneratedDate = DateTime.UtcNow,
                    FactorsConsidered = forecastDto.FactorsConsidered
                };

                _context.SalesForecasts.Add(salesForecast);

                // Update inventory quantity if actual sales provided
                if (actualSales > 0)
                {
                    inventoryItem.Quantity -= actualSales;
                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    var stockMovement = new StockMovement
                    {
                        ItemId = inventoryItem.ItemId,
                        ItemName = inventoryItem.ItemName,
                        BatchNumber = inventoryItem.BatchNumber,
                        Barcode = inventoryItem.Barcode,
                        MovementType = "OUT",
                        Quantity = actualSales,
                        UnitOfMeasure = inventoryItem.UnitOfMeasure,
                        MovementDate = DateTime.UtcNow,
                        Reference = $"SALES_FORECAST_{salesForecast.ForecastId}",
                        Notes = $"Sales recorded from forecast. Forecast ID: {salesForecast.ForecastId}",
                        PerformedByUserId = GetCurrentUserId(),
                        UnitPriceAtMovement = inventoryItem.UnitPrice,
                        TotalValue = inventoryItem.UnitPrice * actualSales
                    };

                    _context.StockMovements.Add(stockMovement);

                    // Update forecast quantity after reduction
                    salesForecast.Quantity = inventoryItem.Quantity;
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Created sales forecast for item: {inventoryItem.ItemName} (Forecast ID: {salesForecast.ForecastId})");

                var createdDto = new SalesForecastDto
                {
                    ForecastId = salesForecast.ForecastId,
                    ItemId = salesForecast.ItemId,
                    ItemName = salesForecast.ItemName,
                    BatchNumber = salesForecast.BatchNumber,
                    Barcode = salesForecast.Barcode,
                    Quantity = salesForecast.Quantity,
                    UnitOfMeasure = salesForecast.UnitOfMeasure,
                    ForecastDate = salesForecast.ForecastDate,
                    Period = salesForecast.Period,
                    PredictedSales = salesForecast.PredictedSales,
                    ConfidenceLevel = salesForecast.ConfidenceLevel,
                    ActualSales = salesForecast.ActualSales,
                    AccuracyPercentage = salesForecast.AccuracyPercentage,
                    FactorsConsidered = salesForecast.FactorsConsidered
                };

                return CreatedAtAction(nameof(GetSalesForecast), new { forecastId = salesForecast.ForecastId }, new
                {
                    message = $"Sales forecast created successfully for '{salesForecast.ItemName}'.",
                    salesForecast = createdDto,
                    inventoryUpdate = actualSales > 0 ? new
                    {
                        message = $"Inventory reduced by {actualSales} units.",
                        previousQuantity = oldQuantity,
                        newQuantity = inventoryItem.Quantity,
                        reduction = actualSales
                    } : null,
                    itemDetails = new
                    {
                        inventoryItem.ItemId,
                        inventoryItem.ItemName,
                        inventoryItem.Category,
                        inventoryItem.Quantity,
                        inventoryItem.UnitPrice,
                        TotalStockValue = inventoryItem.Quantity * inventoryItem.UnitPrice
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating sales forecast");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while creating the sales forecast." });
            }
        }






        // Helper method to get current user ID (you may already have this)
        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int userId))
            {
                return userId;
            }
            return 0; // Or handle as needed
        }

















     

        [HttpPut("{forecastId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<SalesForecastDto>> UpdateSalesForecast(int forecastId, [FromBody] UpdateSalesForecastDto forecastDto)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    return BadRequest(ModelState);
                }

                // Find existing forecast with inventory item
                var salesForecast = await _context.SalesForecasts
                    .Include(sf => sf.InventoryItem) // Include the inventory item
                    .FirstOrDefaultAsync(sf => sf.ForecastId == forecastId);

                if (salesForecast == null)
                {
                    return NotFound(new { message = $"Sales forecast with ID {forecastId} not found." });
                }

                // Store old values for comparison
                var oldActualSales = salesForecast.ActualSales;
                var oldInventoryQuantity = salesForecast.InventoryItem?.Quantity ?? 0;

                // Update forecast properties
                salesForecast.ForecastDate = forecastDto.ForecastDate;
                salesForecast.Period = forecastDto.Period;
                salesForecast.PredictedSales = forecastDto.PredictedSales;
                salesForecast.ConfidenceLevel = forecastDto.ConfidenceLevel;
                salesForecast.FactorsConsidered = forecastDto.FactorsConsidered;

                // If ItemName is updated in the DTO, update it in the forecast
                if (!string.IsNullOrWhiteSpace(forecastDto.ItemName) && forecastDto.ItemName != salesForecast.ItemName)
                {
                    salesForecast.ItemName = forecastDto.ItemName;
                }

                // Update actual sales if provided
                if (forecastDto.ActualSales.HasValue)
                {
                    var newActualSales = forecastDto.ActualSales.Value;

                    // Validate actual sales
                    if (newActualSales < 0)
                    {
                        return BadRequest(new { message = "Actual sales cannot be negative." });
                    }

                    // Check if inventory item exists
                    if (salesForecast.InventoryItem == null)
                    {
                        return BadRequest(new { message = "Associated inventory item not found." });
                    }

                    // Calculate the difference in actual sales
                    var salesDifference = newActualSales - oldActualSales;

                    // If actual sales increased, check if we have enough inventory
                    if (salesDifference > 0)
                    {
                        var availableStock = salesForecast.InventoryItem.Quantity;

                        if (salesDifference > availableStock)
                        {
                            return BadRequest(new
                            {
                                message = $"Insufficient stock. Cannot increase actual sales by {salesDifference}. " +
                                         $"Only {availableStock} units available.",
                                requestedIncrease = salesDifference,
                                availableStock = availableStock
                            });
                        }
                    }

                    // Update actual sales
                    salesForecast.ActualSales = newActualSales;

                    // Recalculate accuracy
                    salesForecast.AccuracyPercentage = CalculateAccuracy(salesForecast.PredictedSales, salesForecast.ActualSales);

                    // Update inventory quantity based on sales difference
                    if (salesDifference != 0 && salesForecast.InventoryItem != null)
                    {
                        var inventoryItem = salesForecast.InventoryItem;

                        // Update inventory quantity
                        inventoryItem.Quantity -= salesDifference; // Subtract the difference

                        // Ensure quantity doesn't go negative
                        if (inventoryItem.Quantity < 0)
                        {
                            inventoryItem.Quantity = 0;
                        }

                        inventoryItem.LastUpdated = DateTime.UtcNow;

                        // Update the forecast quantity to match the new inventory quantity
                        salesForecast.Quantity = inventoryItem.Quantity;

                        // Create stock movement record for the change
                        var movementType = salesDifference > 0 ? "OUT" : "IN";
                        var movement = new StockMovement
                        {
                            ItemId = inventoryItem.ItemId,
                            ItemName = inventoryItem.ItemName,
                            BatchNumber = inventoryItem.BatchNumber,
                            Barcode = inventoryItem.Barcode,
                            MovementType = movementType,
                            Quantity = Math.Abs(salesDifference),
                            UnitOfMeasure = inventoryItem.UnitOfMeasure,
                            MovementDate = DateTime.UtcNow,
                            Reference = $"FORECAST_UPDATE_{forecastId}",
                            Notes = $"Forecast {forecastId} updated. Actual sales changed from {oldActualSales} to {newActualSales}",
                            PerformedByUserId = GetCurrentUserId(),
                            UnitPriceAtMovement = inventoryItem.UnitPrice,
                            TotalValue = inventoryItem.UnitPrice * Math.Abs(salesDifference)
                        };

                        _context.StockMovements.Add(movement);
                    }
                }
                else if (forecastDto.ActualSales == null && oldActualSales > 0)
                {
                    // If actual sales is set to null but previously had a value
                    // You might want to handle this case - either keep old value or set to 0
                    // For safety, let's set it to 0 and adjust inventory back
                    if (salesForecast.InventoryItem != null)
                    {
                        // Return the previously recorded sales back to inventory
                        salesForecast.InventoryItem.Quantity += oldActualSales;
                        salesForecast.InventoryItem.LastUpdated = DateTime.UtcNow;

                        // Update forecast quantity
                        salesForecast.Quantity = salesForecast.InventoryItem.Quantity;

                        // Create reversal stock movement
                        var movement = new StockMovement
                        {
                            ItemId = salesForecast.InventoryItem.ItemId,
                            ItemName = salesForecast.InventoryItem.ItemName,
                            BatchNumber = salesForecast.InventoryItem.BatchNumber,
                            Barcode = salesForecast.InventoryItem.Barcode,
                            MovementType = "IN",
                            Quantity = oldActualSales,
                            UnitOfMeasure = salesForecast.InventoryItem.UnitOfMeasure,
                            MovementDate = DateTime.UtcNow,
                            Reference = $"FORECAST_REVERSAL_{forecastId}",
                            Notes = $"Forecast {forecastId} actual sales set to null. Reversing {oldActualSales} units.",
                            PerformedByUserId = GetCurrentUserId(),
                            UnitPriceAtMovement = salesForecast.InventoryItem.UnitPrice,
                            TotalValue = salesForecast.InventoryItem.UnitPrice * oldActualSales
                        };

                        _context.StockMovements.Add(movement);
                    }

                    salesForecast.ActualSales = 0;
                    salesForecast.AccuracyPercentage = CalculateAccuracy(salesForecast.PredictedSales, 0);
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation($"Updated sales forecast ID: {forecastId}");

                var updatedDto = new SalesForecastDto
                {
                    ForecastId = salesForecast.ForecastId,
                    ItemId = salesForecast.ItemId,
                    ItemName = salesForecast.ItemName,
                    BatchNumber = salesForecast.BatchNumber,
                    Barcode = salesForecast.Barcode,
                    Quantity = salesForecast.Quantity, // Now updated
                    UnitOfMeasure = salesForecast.UnitOfMeasure,
                    ForecastDate = salesForecast.ForecastDate,
                    Period = salesForecast.Period,
                    PredictedSales = salesForecast.PredictedSales,
                    ConfidenceLevel = salesForecast.ConfidenceLevel,
                    ActualSales = salesForecast.ActualSales,
                    AccuracyPercentage = salesForecast.AccuracyPercentage,
                    FactorsConsidered = salesForecast.FactorsConsidered
                };

                return Ok(new
                {
                    message = $"Sales forecast updated successfully.",
                    salesForecast = updatedDto,
                    inventoryUpdate = oldActualSales != salesForecast.ActualSales ? new
                    {
                        message = $"Inventory updated: {oldInventoryQuantity} → {salesForecast.InventoryItem?.Quantity}",
                        difference = oldActualSales - salesForecast.ActualSales
                    } : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error updating sales forecast with ID {forecastId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while updating the sales forecast." });
            }
        }

        




        [HttpDelete("{forecastId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> DeleteSalesForecast(int forecastId)
        {
            try
            {
                // Find the forecast with its associated inventory item
                var salesForecast = await _context.SalesForecasts
                    .Include(sf => sf.InventoryItem) // Include inventory item for updates
                    .FirstOrDefaultAsync(sf => sf.ForecastId == forecastId);

                if (salesForecast == null)
                {
                    return NotFound(new { message = $"Sales forecast with ID {forecastId} not found." });
                }

                var forecastName = salesForecast.ItemName;
                var forecastDate = salesForecast.ForecastDate;
                var actualSales = salesForecast.ActualSales;
                var itemId = salesForecast.ItemId;

                // Store inventory info before deletion
                var oldInventoryQuantity = salesForecast.InventoryItem?.Quantity ?? 0;
                var inventoryItem = salesForecast.InventoryItem;

                // Restore inventory if actual sales were recorded
                if (actualSales > 0 && inventoryItem != null)
                {
                    // Add the sold items back to inventory
                    inventoryItem.Quantity += actualSales;
                    inventoryItem.LastUpdated = DateTime.UtcNow;

                    // Create stock movement record for the reversal
                    var stockMovement = new StockMovement
                    {
                        ItemId = inventoryItem.ItemId,
                        ItemName = inventoryItem.ItemName,
                        BatchNumber = inventoryItem.BatchNumber,
                        Barcode = inventoryItem.Barcode,
                        MovementType = "IN", // Restoring inventory
                        Quantity = actualSales,
                        UnitOfMeasure = inventoryItem.UnitOfMeasure,
                        MovementDate = DateTime.UtcNow,
                        Reference = $"FORECAST_DELETION_{forecastId}",
                        Notes = $"Sales forecast {forecastId} deleted. Restoring {actualSales} units sold back to inventory.",
                        PerformedByUserId = GetCurrentUserId(),
                        UnitPriceAtMovement = inventoryItem.UnitPrice,
                        TotalValue = inventoryItem.UnitPrice * actualSales
                    };

                    _context.StockMovements.Add(stockMovement);

                    // Log the inventory restoration
                    _logger.LogInformation($"Restored {actualSales} units to inventory for item {inventoryItem.ItemName} after deleting forecast {forecastId}");
                }
                else if (actualSales > 0 && inventoryItem == null)
                {
                    // Inventory item not found - we can't restore stock
                    // You have options here:
                    // 1. Return an error and don't delete
                    // 2. Delete anyway and log warning
                    // 3. Create a separate record of missing inventory restoration

                    _logger.LogWarning($"Inventory item {itemId} not found when deleting forecast {forecastId}. " +
                                      $"{actualSales} units cannot be restored to inventory.");

                    // Option: Return error instead of deleting
                    return BadRequest(new
                    {
                        message = $"Cannot delete forecast {forecastId}. Associated inventory item not found. " +
                                 $"{actualSales} units would be lost from inventory.",
                        suggestion = "First restore the inventory item or contact administrator."
                    });
                }

                // Soft delete option (optional) - uncomment if you want to keep a record
                /*
                // Alternative: Soft delete instead of hard delete
                salesForecast.IsDeleted = true;
                salesForecast.DeletedDate = DateTime.UtcNow;
                salesForecast.DeletedByUserId = GetCurrentUserId();
                */

                // Remove the forecast (hard delete)
                _context.SalesForecasts.Remove(salesForecast);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Deleted sales forecast ID: {forecastId} for item: {forecastName}");

                return Ok(new
                {
                    message = $"Sales forecast for '{forecastName}' (Date: {forecastDate:yyyy-MM-dd}) has been deleted.",
                    forecastId = forecastId,
                    itemName = forecastName,
                    itemId = itemId,
                    actualSalesRestored = actualSales > 0 && inventoryItem != null ? actualSales : 0,
                    inventoryUpdate = actualSales > 0 && inventoryItem != null ? new
                    {
                        oldQuantity = oldInventoryQuantity,
                        newQuantity = inventoryItem.Quantity,
                        increase = actualSales,
                        message = $"{actualSales} units restored to inventory"
                    } : null,
                    deletedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error deleting sales forecast with ID {forecastId}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while deleting the sales forecast." });
            }
        }








        #endregion

        #region Time-based Forecast Endpoints

        /// <summary>
        /// Get daily sales forecasts
        /// </summary>
        /// <returns>Daily sales forecasts</returns>
        [HttpGet("daily")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetDailyForecasts()
        {
            return await GetForecastsByPeriod("Daily");
        }

        /// <summary>
        /// Get weekly sales forecasts
        /// </summary>
        /// <returns>Weekly sales forecasts</returns>
        [HttpGet("weekly")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetWeeklyForecasts()
        {
            return await GetForecastsByPeriod("Weekly");
        }

        /// <summary>
        /// Get monthly sales forecasts
        /// </summary>
        /// <returns>Monthly sales forecasts</returns>
        [HttpGet("monthly")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetMonthlyForecasts()
        {
            return await GetForecastsByPeriod("Monthly");
        }

        /// <summary>
        /// Get 3-month sales forecasts
        /// </summary>
        /// <returns>3-month sales forecasts</returns>
        [HttpGet("3-months")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetThreeMonthsForecasts()
        {
            return await GetForecastsByPeriod("3 Months");
        }

        /// <summary>
        /// Get 6-month sales forecasts
        /// </summary>
        /// <returns>6-month sales forecasts</returns>
        [HttpGet("6-months")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetSixMonthsForecasts()
        {
            return await GetForecastsByPeriod("6 Months");
        }

        /// <summary>
        /// Get yearly sales forecasts
        /// </summary>
        /// <returns>Yearly sales forecasts</returns>
        [HttpGet("year")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetYearlyForecasts()
        {
            return await GetForecastsByPeriod("Yearly");
        }

        /// <summary>
        /// Helper method to get forecasts by period
        /// </summary>
        private async Task<ActionResult<IEnumerable<SalesForecastDto>>> GetForecastsByPeriod(string period)
        {
            try
            {
                var forecasts = await _context.SalesForecasts
                    .Include(sf => sf.InventoryItem)
                    .Where(sf => sf.Period == period)
                    .OrderByDescending(sf => sf.ForecastDate)
                    .ThenBy(sf => sf.ItemName)
                    .Select(sf => new SalesForecastDto
                    {
                        ForecastId = sf.ForecastId,
                        ItemId = sf.ItemId,
                        ItemName = sf.ItemName,
                        BatchNumber = sf.BatchNumber,
                        Barcode = sf.Barcode,
                        Quantity = sf.Quantity,
                        UnitOfMeasure = sf.UnitOfMeasure,
                        ForecastDate = sf.ForecastDate,
                        Period = sf.Period,
                        PredictedSales = sf.PredictedSales,
                        ConfidenceLevel = sf.ConfidenceLevel,
                        ActualSales = sf.ActualSales,
                        AccuracyPercentage = sf.AccuracyPercentage,
                        FactorsConsidered = sf.FactorsConsidered
                    })
                    .ToListAsync();

                // Calculate period statistics
                var statistics = forecasts.GroupBy(_ => 1).Select(g => new
                {
                    TotalForecasts = g.Count(),
                    TotalPredictedSales = g.Sum(sf => sf.PredictedSales),
                    AverageConfidence = g.Average(sf => sf.ConfidenceLevel),
                    AverageAccuracy = g.Average(sf => sf.AccuracyPercentage),
                    HighConfidenceCount = g.Count(sf => sf.ConfidenceLevel >= 80),
                    MediumConfidenceCount = g.Count(sf => sf.ConfidenceLevel >= 60 && sf.ConfidenceLevel < 80),
                    LowConfidenceCount = g.Count(sf => sf.ConfidenceLevel < 60)
                }).FirstOrDefault();

                return Ok(new
                {
                    Period = period,
                    Forecasts = forecasts,
                    Statistics = statistics ?? new
                    {
                        TotalForecasts = 0,
                        TotalPredictedSales = 0,
                        AverageConfidence = 0m,
                        AverageAccuracy = 0m,
                        HighConfidenceCount = 0,
                        MediumConfidenceCount = 0,
                        LowConfidenceCount = 0
                    },
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error retrieving {period} forecasts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = $"An error occurred while retrieving {period} forecasts." });
            }
        }

        #endregion

        #region Additional Business Logic Methods

        /// <summary>
        /// Generate sales forecasts for all inventory items
        /// </summary>
        /// <param name="period">Forecast period (Daily, Weekly, Monthly)</param>
        /// <param name="forecastDate">Date for the forecast</param>
        /// <returns>Generated forecasts</returns>
        [HttpPost("generate-forecasts")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GenerateForecastsForAllItems(
            [FromQuery] string period = "Monthly",
            [FromQuery] DateTime? forecastDate = null)
        {
            try
            {
                var validPeriods = new[] { "Daily", "Weekly", "Monthly", "3 Months", "6 Months", "Yearly" };
                if (!validPeriods.Contains(period))
                {
                    return BadRequest(new { message = $"Invalid period. Must be one of: {string.Join(", ", validPeriods)}" });
                }

                var targetDate = forecastDate ?? DateTime.UtcNow;
                var activeItems = await _context.InventoryItems
                    .Where(i => i.IsActive)
                    .ToListAsync();

                var forecastsGenerated = 0;
                var forecastsUpdated = 0;

                foreach (var item in activeItems)
                {
                    // Check if forecast already exists for this item and period
                    var existingForecast = await _context.SalesForecasts
                        .FirstOrDefaultAsync(sf => sf.ItemId == item.ItemId &&
                                                  sf.Period == period &&
                                                  sf.ForecastDate.Date == targetDate.Date);

                    // Get historical sales data for this item (simplified - in reality would use ML model)
                    var historicalSales = await GetHistoricalSalesData(item.ItemId, period);

                    // Generate prediction (simplified logic - in reality would use ML model)
                    var predictedSales = GenerateSalesPrediction(item, historicalSales, period);
                    var confidenceLevel = CalculateConfidenceLevel(item, historicalSales);
                    var factors = DetermineFactors(item, historicalSales);

                    if (existingForecast != null)
                    {
                        // Update existing forecast
                        existingForecast.PredictedSales = predictedSales;
                        existingForecast.ConfidenceLevel = confidenceLevel;
                        existingForecast.FactorsConsidered = factors;
                        existingForecast.GeneratedDate = DateTime.UtcNow;
                        forecastsUpdated++;
                    }
                    else
                    {
                        // Create new forecast
                        var newForecast = new SalesForecast
                        {
                            ItemId = item.ItemId,
                            ItemName = item.ItemName,
                            BatchNumber = item.BatchNumber,
                            Barcode = item.Barcode,
                            Quantity = item.Quantity,
                            UnitOfMeasure = item.UnitOfMeasure,
                            ForecastDate = targetDate,
                            Period = period,
                            PredictedSales = predictedSales,
                            ConfidenceLevel = confidenceLevel,
                            ActualSales = 0, // Will be updated later
                            AccuracyPercentage = 0,
                            GeneratedDate = DateTime.UtcNow,
                            FactorsConsidered = factors
                        };

                        _context.SalesForecasts.Add(newForecast);
                        forecastsGenerated++;
                    }
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = $"Sales forecasts generated successfully for {period} period.",
                    period = period,
                    forecastDate = targetDate,
                    totalItems = activeItems.Count,
                    forecastsGenerated = forecastsGenerated,
                    forecastsUpdated = forecastsUpdated,
                    generatedAt = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating sales forecasts");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while generating sales forecasts." });
            }
        }

        /// <summary>
        /// Update actual sales for a forecast and calculate accuracy
        /// </summary>
        /// <param name="forecastId">Forecast ID</param>
        /// <param name="actualSales">Actual sales quantity</param>
        /// <returns>Updated forecast with accuracy</returns>
        //[HttpPost("{forecastId}/update-actual")]
        //[ProducesResponseType(StatusCodes.Status200OK)]
        //[ProducesResponseType(StatusCodes.Status400BadRequest)]
        //[ProducesResponseType(StatusCodes.Status404NotFound)]
        //public async Task<ActionResult<SalesForecastDto>> UpdateActualSales(int forecastId, [FromBody] UpdateActualSalesDto updateDto)
        //{
        //    try
        //    {
        //        if (updateDto.ActualSales < 0)
        //        {
        //            return BadRequest(new { message = "Actual sales cannot be negative." });
        //        }

        //        var forecast = await _context.SalesForecasts
        //            .FirstOrDefaultAsync(sf => sf.ForecastId == forecastId);

        //        if (forecast == null)
        //        {
        //            return NotFound(new { message = $"Sales forecast with ID {forecastId} not found." });
        //        }

        //        // Update actual sales
        //        forecast.ActualSales = updateDto.ActualSales;

        //        // Calculate accuracy percentage
        //        forecast.AccuracyPercentage = CalculateAccuracy(forecast.PredictedSales, forecast.ActualSales);

        //        await _context.SaveChangesAsync();

        //        _logger.LogInformation($"Updated actual sales for forecast ID: {forecastId}");

        //        var updatedDto = new SalesForecastDto
        //        {
        //            ForecastId = forecast.ForecastId,
        //            ItemId = forecast.ItemId,
        //            ItemName = forecast.ItemName,
        //            BatchNumber = forecast.BatchNumber,
        //            Barcode = forecast.Barcode,
        //            Quantity = forecast.Quantity,
        //            UnitOfMeasure = forecast.UnitOfMeasure,
        //            ForecastDate = forecast.ForecastDate,
        //            Period = forecast.Period,
        //            PredictedSales = forecast.PredictedSales,
        //            ConfidenceLevel = forecast.ConfidenceLevel,
        //            ActualSales = forecast.ActualSales,
        //            AccuracyPercentage = forecast.AccuracyPercentage,
        //            FactorsConsidered = forecast.FactorsConsidered
        //        };

        //        return Ok(new
        //        {
        //            message = $"Actual sales updated successfully for '{forecast.ItemName}'.",
        //            salesForecast = updatedDto,
        //            accuracy = new
        //            {
        //                predicted = forecast.PredictedSales,
        //                actual = forecast.ActualSales,
        //                accuracyPercentage = forecast.AccuracyPercentage,
        //                variance = forecast.PredictedSales - forecast.ActualSales,
        //                variancePercentage = Math.Abs(forecast.PredictedSales - forecast.ActualSales) / (forecast.PredictedSales > 0 ? forecast.PredictedSales : 1) * 100
        //            }
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        _logger.LogError(ex, $"Error updating actual sales for forecast ID {forecastId}");
        //        return StatusCode(StatusCodes.Status500InternalServerError,
        //            new { message = "An error occurred while updating actual sales." });
        //    }
        //}

        /// <summary>
        /// Get forecast accuracy statistics
        /// </summary>
        /// <returns>Accuracy analysis</returns>
        [HttpGet("accuracy-analysis")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAccuracyAnalysis()
        {
            try
            {
                var forecastsWithActuals = await _context.SalesForecasts
                    .Where(sf => sf.ActualSales > 0)
                    .ToListAsync();

                var accuracyGroups = forecastsWithActuals
                    .GroupBy(sf => sf.AccuracyPercentage >= 90 ? "Excellent (90-100%)" :
                                   sf.AccuracyPercentage >= 80 ? "Good (80-89%)" :
                                   sf.AccuracyPercentage >= 70 ? "Fair (70-79%)" :
                                   "Poor (<70%)")
                    .Select(g => new
                    {
                        AccuracyRange = g.Key,
                        Count = g.Count(),
                        AverageAccuracy = g.Average(sf => sf.AccuracyPercentage),
                        Items = g.Select(sf => new
                        {
                            sf.ItemName,
                            sf.PredictedSales,
                            sf.ActualSales,
                            sf.AccuracyPercentage
                        })
                    })
                    .ToList();

                var periodAccuracy = forecastsWithActuals
                    .GroupBy(sf => sf.Period)
                    .Select(g => new
                    {
                        Period = g.Key,
                        AverageAccuracy = g.Average(sf => sf.AccuracyPercentage),
                        ForecastCount = g.Count(),
                        MostAccurateItem = g.OrderByDescending(sf => sf.AccuracyPercentage)
                                           .Select(sf => new { sf.ItemName, sf.AccuracyPercentage })
                                           .FirstOrDefault()
                    })
                    .ToList();

                var overallStats = new
                {
                    TotalForecastsWithActuals = forecastsWithActuals.Count,
                    OverallAverageAccuracy = forecastsWithActuals.Any() ?
                        forecastsWithActuals.Average(sf => sf.AccuracyPercentage) : 0,
                    HighAccuracyCount = forecastsWithActuals.Count(sf => sf.AccuracyPercentage >= 80),
                    LowAccuracyCount = forecastsWithActuals.Count(sf => sf.AccuracyPercentage < 70),
                    BestForecast = forecastsWithActuals.Any() ?
                        forecastsWithActuals.OrderByDescending(sf => sf.AccuracyPercentage)
                                           .Select(sf => new
                                           {
                                               sf.ItemName,
                                               sf.Period,
                                               sf.AccuracyPercentage,
                                               Predicted = sf.PredictedSales,
                                               Actual = sf.ActualSales
                                           })
                                           .FirstOrDefault() : null
                };

                return Ok(new
                {
                    AccuracyAnalysis = accuracyGroups,
                    PeriodAccuracy = periodAccuracy,
                    OverallStatistics = overallStats,
                    Timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving accuracy analysis");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "An error occurred while retrieving accuracy analysis." });
            }
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Calculate accuracy percentage
        /// </summary>
        private decimal CalculateAccuracy(int predicted, int actual)
        {
            if (predicted == 0 && actual == 0) return 100;
            if (predicted == 0) return 0;

            var accuracy = 100 - (Math.Abs(predicted - actual) / (decimal)predicted * 100);
            return Math.Round(Math.Max(0, Math.Min(100, accuracy)), 2);
        }

        /// <summary>
        /// Get historical sales data (simplified - would connect to actual sales data)
        /// </summary>
        private async Task<List<HistoricalSalesData>> GetHistoricalSalesData(int itemId, string period)
        {
            // This is a simplified version. In production, you would:
            // 1. Query actual sales data from database
            // 2. Apply time series analysis
            // 3. Consider seasonality, trends, etc.

            var mockData = new List<HistoricalSalesData>();

            // For demo purposes, generate some mock data
            var random = new Random();
            for (int i = 1; i <= 12; i++) // Last 12 periods
            {
                mockData.Add(new HistoricalSalesData
                {
                    Date = DateTime.UtcNow.AddMonths(-i),
                    SalesQuantity = random.Next(50, 500),
                    Price = random.Next(1, 50)
                });
            }

            return mockData;
        }

        /// <summary>
        /// Generate sales prediction (simplified - would use ML model)
        /// </summary>
        private int GenerateSalesPrediction(InventoryItem item, List<HistoricalSalesData> historicalData, string period)
        {
            // Simplified prediction logic
            // In production, use ML.NET or external ML service

            if (!historicalData.Any())
                return item.Quantity / 4; // Default guess

            var averageSales = (int)historicalData.Average(h => h.SalesQuantity);

            // Apply some basic adjustments
            var prediction = averageSales;

            // Adjust based on current stock
            //if (item.Quantity < item.ReorderLevel * 2)
            //    prediction = (int)(averageSales * 0.7); // Reduce prediction if low stock

            // Adjust based on seasonality (simplified)
            var month = DateTime.UtcNow.Month;
            if (month == 12) // December - holiday season
                prediction = (int)(prediction * 1.3);
            else if (month == 1) // January - post-holiday
                prediction = (int)(prediction * 0.8);

            return Math.Max(0, prediction);
        }

        /// <summary>
        /// Calculate confidence level (simplified)
        /// </summary>
        private decimal CalculateConfidenceLevel(InventoryItem item, List<HistoricalSalesData> historicalData)
        {
            if (!historicalData.Any())
                return 50; // Medium confidence if no history

            var dataPoints = historicalData.Count;
            var variance = CalculateVariance(historicalData.Select(h => h.SalesQuantity).ToList());

            // More data points = higher confidence
            var dataConfidence = Math.Min(100, dataPoints * 5);

            // Lower variance = higher confidence
            var variancePenalty = Math.Min(30, variance / 10);

            var confidence = dataConfidence - variancePenalty;

            // Adjust based on item properties
            //if (item.Quantity < item.ReorderLevel)
            //    confidence *= 0.8m; // Lower confidence if low stock

            return Math.Round(Math.Max(10, Math.Min(100, confidence)), 2);
        }

        /// <summary>
        /// Calculate variance of sales data
        /// </summary>
        private decimal CalculateVariance(List<int> values)
        {
            if (values.Count < 2) return 0;

            var average = values.Average();
            var variance = values.Select(v => Math.Pow(v - average, 2)).Average();
            return (decimal)variance;
        }

        /// <summary>
        /// Determine factors considered for forecast
        /// </summary>
        private string DetermineFactors(InventoryItem item, List<HistoricalSalesData> historicalData)
        {
            var factors = new List<string>
            {
                "Historical sales data",
                "Current stock level",
                "Reorder level"
            };

            if (historicalData.Count >= 6)
                factors.Add("Seasonal trends");

            if (item.ExpiryDate < DateTime.UtcNow.AddDays(30))
                factors.Add("Approaching expiry");

            //if (item.Quantity <= item.ReorderLevel)
            //    factors.Add("Low stock alert");

            return string.Join(", ", factors);
        }

        #endregion

        #region DTOs

        /// <summary>
        /// DTO for creating sales forecasts
        /// </summary>
        public class CreateSalesForecastDto
        {
            [Required]
            public int ItemId { get; set; }
            [Required]
            [MaxLength(200)]
            public string ItemName { get; set; }

            [Required]
            public DateTime ForecastDate { get; set; }

            [Required]
            [MaxLength(20)]
            public string Period { get; set; } // Daily, Weekly, Monthly

            [Required]
            [Range(0, int.MaxValue, ErrorMessage = "Predicted sales cannot be negative")]
            public int PredictedSales { get; set; }

            [Required]
            [Range(0, 100, ErrorMessage = "Confidence level must be between 0 and 100")]
            public decimal ConfidenceLevel { get; set; }

            [Range(0, int.MaxValue)]
            public int? ActualSales { get; set; }

            public string? UnitOfMeasure { get; set; }

            [MaxLength(500)]
            public string? FactorsConsidered { get; set; }
        }

        /// <summary>
        /// DTO for updating sales forecasts
        /// </summary>
        public class UpdateSalesForecastDto
        {
            [Required]
            public DateTime ForecastDate { get; set; }
            [Required]
            [MaxLength(200)]
            public string ItemName { get; set; }


            [Required]
            [MaxLength(20)]
            public string Period { get; set; }

            [Required]
            [Range(0, int.MaxValue)]
            public int PredictedSales { get; set; }

            [Required]
            [Range(0, 100)]
            public decimal ConfidenceLevel { get; set; }

            [Range(0, int.MaxValue)]
            public int? ActualSales { get; set; }

            [MaxLength(500)]
            public string? FactorsConsidered { get; set; }
        }

        /// <summary>
        /// DTO for updating actual sales
        /// </summary>
        public class UpdateActualSalesDto
        {
            [Required]
            [Range(0, int.MaxValue)]
            public int ActualSales { get; set; }
        }

        /// <summary>
        /// Historical sales data structure
        /// </summary>
        private class HistoricalSalesData
        {
            public DateTime Date { get; set; }
            public int SalesQuantity { get; set; }
            public decimal Price { get; set; }
        }

        #endregion
    }
}